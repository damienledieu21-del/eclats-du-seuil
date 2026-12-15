using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Domain.Builds;
using EdS.Domain.Combat;
using EdS.Domain.Numerics;
using EdS.Domain.Space;

namespace EdS.Simulation.Engine
{
    /// <summary>
    /// Sous-lot 11.5 : comportements des ennemis dans un combat positionné (PLAN_LOT_11.md, 11.5), en données (<see cref="AssailantBehavior"/>).
    /// <list type="bullet">
    /// <item><b>Cible</b> : provocation, sinon sa cible de scénario présente et vivante, sinon l'ennemi présent vivant le plus proche
    /// (distance entre les bords, puis identifiant).</item>
    /// <item><b>Engagement</b> (phase des commandes, avant les tours) : avec <c>aggroRange</c>, l'ennemi attend qu'un ennemi vivant entre à
    /// cette distance, qu'on le frappe, qu'on le provoque, ou qu'un allié de sa meute s'engage à cette distance (<c>engaged</c>) ; jusque-là,
    /// il ne bouge pas et saute ses attaques (<c>notEngaged</c>).</item>
    /// <item><b>Placement</b> (phase de déplacement, positions du début de la phase) : il approche si sa cible est au-delà de <c>maxRange</c>,
    /// recule en deçà de <c>minRange</c>, s'arrête entre les deux et se tourne vers elle ; avec <c>encircle</c>, la meute qui vise la même
    /// cible se répartit autour d'elle, à parts égales, dans l'ordre où elle l'entoure déjà. Il s'arrête pendant l'annonce d'une de ses
    /// attaques. Les autres emprises le font glisser comme une marche ordinaire ; sous-lot V2.8, le décor qui barre la ligne droite est contourné
    /// (recherche de chemin, <c>CombatEngine.Paths.cs</c>).</item>
    /// <item><b>Charge</b> (<see cref="AssailantAttack.Charge"/>) : à l'impact de la bande, après ses coups, l'ennemi fonce depuis sa place
    /// vers le bout de la bande verrouillée, ou jusqu'au premier obstacle ou à la première emprise solide (<c>charged</c>), sans laisser un
    /// joueur sans issue (règle A).</item>
    /// <item><b>Fuite</b> (sous-lot V2.4, <c>flee</c>) : une bête paisible engagée ne s'approche jamais ; elle s'éloigne de sa cible tant
    /// qu'elle est en deçà de <c>minRange</c>, puis s'arrête et la surveille.</item>
    /// </list>
    /// </summary>
    public sealed partial class CombatEngine
    {
        /// <summary>Un combattant du combat (présent ou attendu) a-t-il un comportement ? (une arrivée pilotée peut en ajouter un)</summary>
        private bool HasBehaviors => _fighters.Any(f => f.Behavior != null);

        // --- Cible ---------------------------------------------------------------------------------------------------------------

        /// <summary>Distance entre les bords de deux emprises (unités brutes, par défaut), négative si elles se chevauchent.</summary>
        private static long EdgeDistance(Body a, Body b) =>
            checked(Domain.Numerics.IntMath.Sqrt(Planar.LengthSquared(checked(b.X - a.X), checked(b.Z - a.Z))) - a.Radius - b.Radius);

        /// <summary>
        /// Ennemi présent et vivant le plus proche (bords), puis par identifiant ; null s'il n'y en a pas. Sous-lot V2.4 (bêtes qui se battent) :
        /// une créature ennemie ne compte que si elle est à distance d'engagement (une bête ne court pas après une bête qu'elle ne voit pas, à
        /// l'autre bout de la carte) ; un personnage, à toute distance, comme avant (la laisse du monde décide).
        /// </summary>
        /// <param name="noticed">Revue Codex de la PR #104 (tour 2) : à l'engagement, ce qu'il a remarqué, calculé sans être encore affecté.</param>
        private Fighter? Nearest(Fighter assailant, bool engaging = false, bool? noticed = null)
        {
            Fighter? best = null;
            long bestDistance = 0;
            long? sight = assailant.Behavior?.AggroRange?.Raw;
            // Pas encore engagé : comme avant (sa cible n'est qu'indicative, pour l'affichage et le pilote).
            bool hasNoticed = (noticed ?? assailant.Noticed) || assailant.Behavior is null || (!assailant.Engaged && !engaging);
            foreach (Fighter f in _fightersById)
            {
                if (f.Out || !Enemies(f, assailant) || f.Body is null) continue;
                long d = EdgeDistance(assailant.Body!, f.Body);
                if (f.Character is null && f.Assailant != null && sight is long range && d > range) continue;   // sous-lot V2.4
                // Relecture de la PR #104 : un joueur au loin, seulement s'il l'a remarqué.
                if (f.Character != null && !hasNoticed && sight is long seen && d > seen) continue;
                // Relecture de la PR #104 : une bête à bout (1 PV) n'est plus visée par les bêtes (elles ne peuvent pas l'achever) : le combat cesse.
                if (f.Character is null && f.Assailant != null && f.Companion is null && assailant.Assailant != null && f.Health is long h && h <= 1) continue;
                if (best is null || d < bestDistance)
                {
                    best = f;
                    bestDistance = d;
                }
            }
            return best;
        }

        /// <summary>
        /// Motif de saut d'une attaque d'un ennemi qui a un comportement : pas encore engagé (<c>notEngaged</c>), ou aucune cible pour une
        /// attaque qui en a besoin (<c>noTarget</c>) ; null sinon (et pour un ennemi sans comportement).
        /// </summary>
        private static string? IdleReason(Fighter assailant, AssailantAttack attack, Fighter? target)
        {
            if (assailant.Behavior is null) return null;
            if (!assailant.Engaged) return "notEngaged";
            if (target is null && attack.Targeting == SkillTargeting.Enemy && UsesTarget(attack)) return "noTarget";
            return null;
        }

        // --- Engagement ----------------------------------------------------------------------------------------------------------

        private void RunEngagements(long tick)
        {
            if (!HasBehaviors) return;
            foreach (Fighter f in _fightersById)
            {
                if (f.Behavior is not { } behavior || f.Out) continue;
                if (f.Engaged)
                {
                    // Sous-lot V2.4.1 : une bête qui erre se calme quand plus rien ne la retient, puis rentre chez elle ; une seule réserve pour
                    // le calme et « remarqué » (relecture de la PR #111).
                    if (behavior.Wander != null)
                    {
                        RunCalm(tick, f, behavior);
                        continue;
                    }
                    // Relecture de la PR #104 : une bête engagée contre des bêtes seulement remarque un joueur qui entre à sa distance
                    // d'engagement (ou qui la frappe, ou qu'un allié de sa meute a remarqué) ; avant, elle ne court pas après lui au loin.
                    if (f.Noticed) continue;
                    bool noticed = Notices(f, behavior);
                    Reserve(Cost.Op);
                    Charge(1);
                    f.Noticed = noticed;
                    continue;
                }
                string? reason = EngageReason(f, behavior);
                // Revue Codex de la PR #104 (tour 2) : calculé sans rien modifier (la cible en dépend), affecté seulement après la réservation :
                // un budget épuisé n'engage rien et ne laisse aucune bête « qui a remarqué » sans être engagée (refus atomique).
                bool noticedNow = reason != null && Notices(f, behavior);
                Fighter? target = reason is null ? null : SingleTarget(f, engaging: true, noticed: noticedNow);
                Reserve(Cost.Op + Cost.Line.If(reason != null));
                Charge(1);
                if (reason is null) continue;
                f.Noticed = noticedNow;
                f.Engaged = true;
                f.EngagedTick = tick;
                EmitDiagnostic(tick, CombatPhase.Commands, "engaged", w => w.Field("actor", f.Id).Field("target", target?.Id).Field("reason", reason));
            }
        }

        /// <summary>
        /// Relecture de la PR #104 : <paramref name="f"/> a-t-il remarqué un joueur ? Frappé par un personnage, provoqué, un personnage ennemi
        /// vivant à sa distance d'engagement, ou un allié de sa meute engagé à cette distance qui l'a remarqué. Seul un ennemi qui a remarqué un
        /// joueur le vise au-delà de sa distance d'engagement (<see cref="Nearest"/>) : une bête engagée contre une autre bête ne part pas à
        /// travers la carte vers un joueur qu'elle n'a pas vu (elle userait les vies de la session, laisse après laisse).
        /// </summary>
        private bool Notices(Fighter f, AssailantBehavior behavior)
        {
            // Relecture de la PR #111 : frappée par un personnage depuis son dernier calme (pas avant : le crédit du joueur reste, pas l'éveil).
            if (f.CharacterHitSinceCalm || f.Taunted || behavior.AggroRange is null) return true;
            long aggro = behavior.AggroRange.Value.Raw;
            foreach (Fighter other in _fightersById)
                if (!other.Out && other.Character != null && Enemies(other, f) && other.Body != null && EdgeDistance(f.Body!, other.Body) <= aggro) return true;
            if (!behavior.Pack) return false;
            foreach (Fighter ally in _fightersById)
                // V3.23.5 (revue Codex de la PR #377) : relation symétrique : ni une créature n'entraîne un assaillant à l'écart des bêtes de son
                // équipe, ni l'inverse.
                if (ally != f && !ally.Out && Allied(ally, f) && ally.Behavior != null && ally.Engaged && ally.Noticed
                    && EdgeDistance(f.Body!, ally.Body!) <= aggro)
                    return true;
            return false;
        }

        /// <summary>
        /// Frappé (<c>hit</c>), provoqué (<c>taunt</c>), un ennemi vivant à distance d'engagement (<c>aggro</c>), ou un allié à comportement
        /// engagé à cette distance (<c>pack</c>) ; null sinon.
        /// </summary>
        private string? EngageReason(Fighter f, AssailantBehavior behavior)
        {
            // Sous-lot V2.4.1 : après un calme, seul un nouveau coup compte (Struck est remis à faux, pas les dégâts déjà subis).
            if (f.Struck || (f.Calms == 0 && f.Result.DamageTaken > 0)) return "hit";
            // Revue Codex de la PR #33 (tour 6) : la provocation reçue est mémorisée, même expirée ou retirée avant cette phase.
            if (f.Taunted) return "taunt";
            long aggro = behavior.AggroRange!.Value.Raw;
            // Sous-lot V2.4.1 : une bête qui erre ne s'engage pas pour une bête à bout (1 PV), qu'elle ne peut plus viser.
            bool wanders = behavior.Wander != null;
            foreach (Fighter other in _fightersById)
                if (!other.Out && Enemies(other, f) && other.Body != null && !(wanders && SpentBeast(other)) && EdgeDistance(f.Body!, other.Body) <= aggro) return "aggro";
            // La meute : un allié à comportement déjà engagé, à distance d'engagement, l'entraîne (ordre des identifiants, de proche en proche).
            // Sous-lot 11.9 : seulement un ennemi de meute (pack, vrai par défaut) ; un solitaire ne s'engage que pour lui-même.
            if (!behavior.Pack) return null;
            foreach (Fighter ally in _fightersById)
                if (ally != f && !ally.Out && Allied(ally, f) && ally.Behavior != null && ally.Engaged
                    && !(wanders && ally.QuietSince != null)
                    && EdgeDistance(f.Body!, ally.Body!) <= aggro) return "pack";
            return null;
        }

        // --- Placement -----------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Intention de marche d'un ennemi à comportement pour ce tick : marche (direction unitaire) ou arrêt, cible vers laquelle se tourner
        /// et, revue Codex de la PR #33, longueur de pas au plus (la frontière de sa bande de distance : pas de dépassement).
        /// </summary>
        private readonly struct Intention
        {
            public readonly bool Moving;
            public readonly long DirectionX, DirectionZ;
            public readonly int Face;   // indice de la cible vers laquelle se tourner à l'arrêt ; −1 sinon
            public readonly long MaxStep;   // unités brutes ; long.MaxValue : pas de borne

            /// <summary>Sous-lot V2.4.1 : allure, fraction du pas (une bête qui erre marche lentement) ; null : pas entier.</summary>
            public readonly Fixed? Pace;

            public Intention(bool moving, long directionX, long directionZ, int face, long maxStep = long.MaxValue, Fixed? pace = null)
            {
                Moving = moving;
                DirectionX = directionX;
                DirectionZ = directionZ;
                Face = face;
                MaxStep = maxStep;
                Pace = pace;
            }

            public static readonly Intention Hold = new Intention(false, 0, 0, -1);
        }

        /// <summary>
        /// Intentions des ennemis à comportement (indices de <see cref="_fightersById"/>), calculées sans rien modifier d'après les positions
        /// du début de la phase ; null pour un combattant sans comportement (il garde la sienne).
        /// </summary>
        /// <summary>Tolérance autour de la bande de distance d'un ennemi (2 mm, en unités brutes) : les arrondis d'un pas borné y restent.</summary>
        private const long BandTolerance = 20;

        private Intention?[] Intentions(long tick, long[] x, long[] z, string?[]? wanderStates = null)
        {
            int n = _fightersById.Count;
            var intentions = new Intention?[n];
            if (!HasBehaviors) return intentions;
            var targets = new int[n];
            // Revue Codex de la PR #33 (13e tour) : une annonce dont l'impact tombe après la fin arrête aussi l'ennemi, jusqu'à la fin.
            // Sous-lot 11.9 : seulement pour une attaque qui arrête l'ennemi (holdPosition, vrai par défaut).
            var announcing = new HashSet<Fighter>(_announced.Where(a => a.Pulse == 0 && a.Attack.HoldPosition).Select(a => a.Assailant)
                .Concat(_fightersById.Where(f => f.AnnouncedToEnd)));
            for (int i = 0; i < n; i++)
            {
                Fighter f = _fightersById[i];
                targets[i] = -1;
                if (f.Behavior is null || f.Out) continue;
                if (f.Engaged && SingleTarget(f) is { Out: false } t) targets[i] = _fightersById.IndexOf(t);
            }
            // Sous-lot V2.8 : budget de recherches de chemin du tick, servi dans un ordre qui tourne avec le tick.
            ResetPathBudget();
            int rotation = n == 0 ? 0 : (int)(tick % n);
            for (int k = 0; k < n; k++)
            {
                int i = (k + rotation) % n;
                Fighter f = _fightersById[i];
                if (f.Behavior is not { } behavior || f.Out) continue;
                // Sous-lot V2.4.1 : une bête au calme qui erre se promène (sans état propre ; voir CombatEngine.Wander.cs).
                if (behavior.Wander != null && !f.Engaged)
                {
                    WanderPlan plan = PlanWander(i, tick, x, z);
                    intentions[i] = plan.Intention;
                    if (wanderStates != null) wanderStates[i] = plan.State;   // relecture de la PR #113 : l'affichage refait la même passe
                    continue;
                }
                int j = targets[i];
                // V3.23 (moteur 0.38.0) : un ennemi qui suit une route ne la quitte jamais pour poursuivre : il marche vers son point,
                // attend, puis reste au dernier ; il s'arrête pendant l'annonce d'une attaque qui arrête ; à l'arrêt, il se tourne vers sa cible.
                if (behavior.Route.Count > 0)
                {
                    intentions[i] = RouteIntention(i, x, z, j, behavior, announcing.Contains(f));
                    continue;
                }
                // Compagnons : suivre, attendre, revenir, attaque à deux ; null : approche ordinaire de sa cible.
                if (f.Companion != null && !announcing.Contains(f) && CompanionIntention(i, tick, x, z, j) is { } companionIntention)
                {
                    intentions[i] = companionIntention;
                    continue;
                }
                if (j < 0 || announcing.Contains(f))
                {
                    intentions[i] = j < 0 ? Intention.Hold : new Intention(false, 0, 0, j);
                    continue;
                }
                long rr = checked(f.Body!.Radius + _fightersById[j].Body!.Radius);
                long vx = checked(x[j] - x[i]), vz = checked(z[j] - z[i]);
                long gx, gz;   // point visé
                long maxStep = long.MaxValue;
                if (behavior.Encircle)
                {
                    var (px, pz) = RingSlot(i, j, targets, x, z, behavior);
                    gx = checked(px - x[i]);
                    gz = checked(pz - z[i]);
                    long tolerance = Math.Max(1, Domain.Numerics.IntMath.MulDiv(f.Body.Speed, _tickMs, 1000, Domain.Numerics.RoundingMode.Floor));
                    if (Planar.LengthSquared(gx, gz) <= checked(tolerance * tolerance))
                    {
                        intentions[i] = new Intention(false, 0, 0, j);
                        continue;
                    }
                    // Revue Codex de la PR #33 (tour 11) : le pas s'arrête à sa place d'anneau. Accéléré (altérations de vitesse), un pas
                    // plus long que la tolérance la dépasserait, puis repartirait en sens inverse au tick suivant.
                    maxStep = Domain.Numerics.IntMath.Sqrt(Planar.LengthSquared(gx, gz));
                    // Sous-lot V2.8 : place d'anneau derrière un obstacle : il la contourne ; sans chemin, il attend tourné vers sa cible.
                    if (!SteerToward(i, x, z, px, pz, out long sx, out long sz))
                    {
                        intentions[i] = new Intention(false, 0, 0, j);
                        continue;
                    }
                    gx = checked(sx - x[i]);
                    gz = checked(sz - z[i]);
                }
                else
                {
                    // Revue Codex de la PR #33 : le pas s'arrête à la frontière de la bande [minRange, maxRange] (distance entre les centres
                    // arrondie par défaut), avec une tolérance de BandTolerance de part et d'autre : une bande plus étroite qu'un pas ne fait
                    // plus osciller l'ennemi d'un côté à l'autre.
                    long d = Domain.Numerics.IntMath.Sqrt(Planar.LengthSquared(vx, vz));
                    long far = checked(rr + behavior.MaxRange.Raw), near = checked(rr + behavior.MinRange.Raw);
                    // Sous-lot V2.4 (animaux paisibles) : une bête qui fuit ne s'approche jamais ; elle s'éloigne en deçà de minRange (même recul
                    // que celui d'un tireur), puis s'arrête et surveille sa cible.
                    if (behavior.Flee && d > checked(near - BandTolerance))
                    {
                        intentions[i] = new Intention(false, 0, 0, j);
                        continue;
                    }
                    if (d > checked(far + BandTolerance))
                    {
                        (gx, gz) = (vx, vz);
                        maxStep = checked(d - far);
                        // Sous-lot V2.8 : la ligne jusqu'où il s'arrêtera est barrée : il contourne (chemin vers la cible) ; aucun chemin : il
                        // attend, tourné vers elle.
                        long stopX = checked(x[i] + Domain.Numerics.IntMath.MulDiv(vx, maxStep, d, Domain.Numerics.RoundingMode.Floor));
                        long stopZ = checked(z[i] + Domain.Numerics.IntMath.MulDiv(vz, maxStep, d, Domain.Numerics.RoundingMode.Floor));
                        if (!SteerToward(i, x, z, x[j], z[j], stopX, stopZ, out long sx, out long sz))
                        {
                            intentions[i] = new Intention(false, 0, 0, j);
                            continue;
                        }
                        (gx, gz) = (checked(sx - x[i]), checked(sz - z[i]));
                    }
                    else if (d < checked(near - BandTolerance))
                    {
                        // Revue Codex de la PR #33 (tour 5) : centres confondus (règle B, traversée permise) : recul à l'opposé de son
                        // orientation, direction déterministe.
                        (gx, gz) = vx == 0 && vz == 0 ? (checked(-f.Body.FacingX), checked(-f.Body.FacingZ)) : (checked(-vx), checked(-vz));
                        maxStep = checked(near - d);
                        // Sous-lot V2.8 : fuite d'une bête barrée (mur, bord de l'aire) : de biais si c'est libre. Le recul d'un tireur ne change
                        // pas (il reste coincé contre un mur : l'équilibrage des combats en dépend, V18EquilibreTests).
                        if (behavior.Flee && Planar.TryNormalize(gx, gz, out long rx, out long rz) && RetreatDirection(i, x, z, rx, rz, maxStep, out long bx, out long bz)) (gx, gz) = (bx, bz);
                    }
                    else
                    {
                        intentions[i] = new Intention(false, 0, 0, j);
                        continue;
                    }
                }
                intentions[i] = Planar.TryNormalize(gx, gz, out long ux, out long uz) ? new Intention(true, ux, uz, j, maxStep) : new Intention(false, 0, 0, j);
            }
            return intentions;
        }

        /// <summary>V3.23 : distance (unités brutes) sous laquelle un point de route est atteint : un pas de l'ennemi, au moins 0,3 m.</summary>
        private long RouteTolerance(Fighter f) =>
            Math.Max(3_000, Domain.Numerics.IntMath.MulDiv(f.Body!.Speed, _tickMs, 1000, Domain.Numerics.RoundingMode.Ceiling));

        /// <summary>
        /// V3.23 (moteur 0.38.0) : au début de la phase de déplacement, chaque ennemi vivant qui suit une route et se tient à son point visé y
        /// commence son attente, ou, l'attente finie (ou nulle), passe au point suivant. Déterministe (positions du début de la phase). Revue
        /// Codex de la PR #370 (P1) : rien n'est modifié ici ; le plan (rang et début d'attente de chaque combattant) est lu par les intentions
        /// de la phase, puis appliqué après la réservation du coût (<see cref="ApplyRoutes"/>) : un budget épuisé ne fait pas progresser une route.
        /// </summary>
        internal (int[] Index, long?[] Arrived)? PlanRoutes(long tick)
        {
            int n = _fightersById.Count;
            int[]? index = null;
            long?[]? arrived = null;
            for (int k = 0; k < n; k++)
            {
                Fighter f = _fightersById[k];
                if (f.Out || f.Behavior is not { } behavior || behavior.Route.Count == 0 || f.Body is null) continue;
                if (index is null)
                {
                    index = new int[n];
                    arrived = new long?[n];
                    for (int m = 0; m < n; m++)
                    {
                        index[m] = _fightersById[m].RouteIndex;
                        arrived[m] = _fightersById[m].RouteArrivedTick;
                    }
                }
                IReadOnlyList<RoutePoint> route = behavior.Route;
                long tolerance = RouteTolerance(f);
                while (index[k] < route.Count)
                {
                    RoutePoint p = route[index[k]];
                    long wait = p.WaitMs / _tickMs;
                    // Relecture indépendante de la PR #370 : une attente commencée continue même si l'ennemi est poussé hors de son point
                    // (poussée, recul) ; à sa fin, il repart vers le point suivant d'où il est (sinon il restait arrêté pour toujours).
                    if (arrived![k] is null)
                    {
                        if (!Planar.WithinDistance(f.Body.X, f.Body.Z, p.Position.X.Raw, p.Position.Z.Raw, tolerance)) break;
                        if (wait > 0) { arrived[k] = tick; break; }
                    }
                    else if (checked(tick - arrived[k]!.Value) < wait) break;
                    index[k]++;
                    arrived[k] = null;
                }
            }
            return index is null ? ((int[], long?[])?)null : (index, arrived!);
        }

        /// <summary>V3.23 : le plan des routes de la phase en cours (lu par <see cref="RouteIntention"/>), null hors de la phase de déplacement.</summary>
        private (int[] Index, long?[] Arrived)? _routePlan;

        /// <summary>V3.23 (revue Codex de la PR #370) : applique le plan des routes, une fois le coût de la phase réservé.</summary>
        private void ApplyRoutes((int[] Index, long?[] Arrived)? plan)
        {
            if (!(plan is { } p)) return;
            for (int k = 0; k < _fightersById.Count; k++)
            {
                _fightersById[k].RouteIndex = p.Index[k];
                _fightersById[k].RouteArrivedTick = p.Arrived[k];
            }
        }

        /// <summary>V3.23 : intention d'un ennemi qui suit une route (marche vers son point, ou arrêt tourné vers sa cible <paramref name="j"/>).</summary>
        private Intention RouteIntention(int i, long[] x, long[] z, int j, AssailantBehavior behavior, bool announcing)
        {
            Fighter f = _fightersById[i];
            Intention stop = j < 0 ? Intention.Hold : new Intention(false, 0, 0, j);
            int routeIndex = _routePlan is { } plan ? plan.Index[i] : f.RouteIndex;
            long? routeArrived = _routePlan is { } plan2 ? plan2.Arrived[i] : f.RouteArrivedTick;
            if (announcing || routeIndex >= behavior.Route.Count || routeArrived != null || BlockReason(f, StatusBlocks.Movement) != null) return stop;
            RoutePoint p = behavior.Route[routeIndex];
            long px = p.Position.X.Raw, pz = p.Position.Z.Raw;
            long gx = checked(px - x[i]), gz = checked(pz - z[i]);
            long d = Domain.Numerics.IntMath.Sqrt(Planar.LengthSquared(gx, gz));
            if (d <= RouteTolerance(f)) return stop;
            // Sous-lot V2.8 : un point derrière un obstacle se contourne ; sans chemin, il attend tourné vers sa cible.
            if (!SteerToward(i, x, z, px, pz, out long sx, out long sz)) return stop;
            (gx, gz) = (checked(sx - x[i]), checked(sz - z[i]));
            return Planar.TryNormalize(gx, gz, out long ux, out long uz) ? new Intention(true, ux, uz, j, d) : stop;
        }

        /// <summary>
        /// Place de <paramref name="i"/> dans l'anneau de sa meute autour de la cible <paramref name="j"/> : les ennemis de son équipe qui
        /// encerclent la même cible, rangés dans le sens trigonométrique à partir du premier (ordre angulaire, puis identifiant ; un ennemi au centre de la cible
        /// d'abord), se partagent le tour à angles égaux ; le rayon de l'anneau met chacun au milieu de ses distances (bords).
        /// </summary>
        private (long X, long Z) RingSlot(int i, int j, int[] targets, long[] x, long[] z, AssailantBehavior behavior)
        {
            // Revue Codex de la PR #33 (tour 7) : la meute est celle de son équipe ; deux équipes qui encerclent la même cible ont chacune
            // leur anneau.
            var pack = new List<int>();
            for (int k = 0; k < targets.Length; k++)
                if (targets[k] == j && _fightersById[k].Behavior is { Encircle: true } && Allied(_fightersById[k], _fightersById[i])) pack.Add(k);
            long tx = x[j], tz = z[j];
            pack.Sort((a, b) =>
            {
                long ax = checked(x[a] - tx), az = checked(z[a] - tz), bx = checked(x[b] - tx), bz = checked(z[b] - tz);
                // Revue Codex de la PR #33 (tour 6) : un ennemi au centre de la cible (vecteur nul, règle B) n'a pas d'angle ; il passe avant
                // tous les autres (entre eux, par identifiant), ce qui garde l'ordre total et transitif.
                bool za = ax == 0 && az == 0, zb = bx == 0 && bz == 0;
                if (za || zb) return za && zb ? string.CompareOrdinal(_fightersById[a].Id, _fightersById[b].Id) : za ? -1 : 1;
                int ha = az > 0 || (az == 0 && ax >= 0) ? 0 : 1, hb = bz > 0 || (bz == 0 && bx >= 0) ? 0 : 1;
                if (ha != hb) return ha.CompareTo(hb);
                long cross = Planar.Cross(ax, az, bx, bz);
                if (cross != 0) return cross > 0 ? -1 : 1;
                return string.CompareOrdinal(_fightersById[a].Id, _fightersById[b].Id);
            });
            int first = pack[0];
            if (!Planar.TryNormalize(checked(x[first] - tx), checked(z[first] - tz), out long rx, out long rz))
            {
                rx = Planar.Unit;
                rz = 0;
            }
            int rank = pack.IndexOf(i);
            // Revue Codex de la PR #33 : l'angle de chaque rang est pris sur le tour entier (720 demi-degrés), le reste de la division réparti.
            Angles.Rotate(rx, rz, checked(rank * 720 / pack.Count), out long sx, out long sz);
            Body self = _fightersById[i].Body!;
            long gap = (behavior.MinRange.Raw + behavior.MaxRange.Raw) / 2;
            long radius = checked(_fightersById[j].Body!.Radius + self.Radius + gap);
            return (checked(tx + sx * radius / Planar.Unit), checked(tz + sz * radius / Planar.Unit));
        }

        // --- Charge --------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Bout de la charge de <paramref name="f"/> le long de l'axe de <paramref name="zone"/> : sous-pas d'au plus la moitié de son rayon,
        /// arrêt au dernier point libre (aire, décor, emprises solides présentes et vivantes) ; puis, règle A, recul sous-pas par sous-pas tant
        /// que la place laisserait un joueur sans issue. Calculé sans rien modifier.
        /// </summary>
        private (long X, long Z) ChargeEnd(Fighter f, AttackZone zone)
        {
            var (endX, endZ) = ChargeTarget(zone);
            return SlideEnd(f, endX, endZ, ChargeSteps(f, zone));
        }

        /// <summary>
        /// Sous-lot 11.9 (« la charge te repousse ») : bout de la poussée de <paramref name="f"/> par une bande, de <paramref name="push"/>
        /// le long de son axe, depuis sa place : mêmes règles que la charge (sous-pas, aire, décor, emprises solides, règle A pour un
        /// non-personnage). Calculé sans rien modifier.
        /// </summary>
        private (long X, long Z) PushEnd(Fighter f, AttackZone zone, Fixed push)
        {
            Body b = f.Body!;
            long endX = checked(b.X + Domain.Numerics.IntMath.MulDiv(zone.AxisX, push.Raw, Planar.Unit, Domain.Numerics.RoundingMode.HalfAwayFromZero));
            long endZ = checked(b.Z + Domain.Numerics.IntMath.MulDiv(zone.AxisZ, push.Raw, Planar.Unit, Domain.Numerics.RoundingMode.HalfAwayFromZero));
            return SlideEnd(f, endX, endZ, PushSteps(f, push));
        }

        /// <summary>
        /// Sous-lot 11.9 : nombre de sous-pas d'une poussée (au plus la moitié du rayon chacun) ; ne dépend que du rayon et de la distance,
        /// pas de la place : il se réserve avec l'impact, deux unités de travail par sous-pas comme la charge.
        /// </summary>
        private static long PushSteps(Fighter f, Fixed push)
        {
            long half = Math.Max(1, f.Body!.Radius / 2);
            return Math.Max(1, (push.Raw + half - 1) / half);
        }

        /// <summary>
        /// Glissement de <paramref name="f"/> vers (endX, endZ) en <paramref name="count"/> sous-pas : arrêt au dernier point libre, puis,
        /// règle A, recul sous-pas par sous-pas tant que la place laisserait un joueur sans issue (pas pour un personnage).
        /// </summary>
        private (long X, long Z) SlideEnd(Fighter f, long endX, long endZ, long count)
        {
            int index = _fightersById.IndexOf(f);
            Body b = f.Body!;
            int n = _fightersById.Count;
            var x = new long[n];
            var z = new long[n];
            for (int k = 0; k < n; k++)
            {
                x[k] = _fightersById[k].Body!.X;
                z[k] = _fightersById[k].Body!.Z;
            }
            long dx = checked(endX - b.X), dz = checked(endZ - b.Z);
            var path = new List<(long X, long Z)> { (b.X, b.Z) };
            if (count > 0)
            {
                for (long k = 1; k <= count; k++)
                {
                    long cx = checked(b.X + Domain.Numerics.IntMath.MulDiv(dx, k, count, Domain.Numerics.RoundingMode.HalfAwayFromZero));
                    long cz = checked(b.Z + Domain.Numerics.IntMath.MulDiv(dz, k, count, Domain.Numerics.RoundingMode.HalfAwayFromZero));
                    var (px, pz) = path[path.Count - 1];
                    if (!FreeFor(index, cx, cz, x, z) || !SweepFree(index, px, pz, cx, cz, x, z)) break;
                    path.Add((cx, cz));
                }
            }
            for (int k = path.Count - 1; k > 0; k--)
                if (f.Character != null || TrapPrevented(index, x, z, path[k].X, path[k].Z) is null) return path[k];
            return path[0];
        }

        /// <summary>
        /// Revue Codex de la PR #33 : la charge va vers le bout de la bande verrouillée (origine + axe × longueur), depuis la place actuelle :
        /// une charge précédente qui a déjà porté l'ennemi plus loin ne le pousse pas au-delà de sa zone.
        /// </summary>
        private static (long X, long Z) ChargeTarget(AttackZone zone) =>
            (checked(zone.OriginX + Domain.Numerics.IntMath.MulDiv(zone.AxisX, zone.Reach, Planar.Unit, Domain.Numerics.RoundingMode.HalfAwayFromZero)),
             checked(zone.OriginZ + Domain.Numerics.IntMath.MulDiv(zone.AxisZ, zone.Reach, Planar.Unit, Domain.Numerics.RoundingMode.HalfAwayFromZero)));

        /// <summary>
        /// Revue Codex de la PR #33 (tour 10) : nombre de sous-pas de la recherche du bout de la charge (au plus la moitié du rayon chacun,
        /// jusqu'au bout de la bande ; 0 si l'ennemi y est déjà ou au-delà). Chaque sous-pas et le contrôle de piège qui peut le suivre
        /// coûtent chacun une unité de travail, réservées avec l'impact (<see cref="ProcessImpact"/>), même si la charge est bloquée.
        /// </summary>
        private static long ChargeSteps(Fighter f, AttackZone zone)
        {
            Body b = f.Body!;
            var (endX, endZ) = ChargeTarget(zone);
            long dx = checked(endX - b.X), dz = checked(endZ - b.Z);
            if (Planar.Dot(dx, dz, zone.AxisX, zone.AxisZ) <= 0) return 0;
            long length = Domain.Numerics.IntMath.Sqrt(Planar.LengthSquared(dx, dz));
            long half = Math.Max(1, b.Radius / 2);
            return Math.Max(1, (length + half - 1) / half);
        }

        /// <summary>
        /// Revue Codex de la PR #33 : le trajet de (px, pz) à (cx, cz) est-il libre pour l'emprise de <paramref name="index"/> ? Le disque
        /// balayé ne chevauche ni le décor ni une emprise solide (entre deux points libres, un coin mince ne se traverse pas) ; l'aire est
        /// convexe, ses deux extrémités suffisent.
        /// </summary>
        private bool SweepFree(int index, long px, long pz, long cx, long cz, long[] x, long[] z)
        {
            long r = _fightersById[index].Body!.Radius;
            if (_obstacleIndex.AnyOverlapsCapsule(px, pz, cx, cz, r)) return false;   // sous-lot V2.26 : décor rangé par cases
            for (int j = 0; j < _fightersById.Count; j++)
                if (j != index && Solid(index, j) && !_fightersById[j].Out
                    && Planar.SegmentOverlapsCircle(px, pz, cx, cz, x[j], z[j], checked(r + _fightersById[j].Body!.Radius)))
                    return false;
            return true;
        }

        /// <summary>La place (cx, cz) est-elle libre pour l'emprise de <paramref name="index"/> : dans l'aire, hors du décor, sans chevaucher une emprise solide ?</summary>
        private bool FreeFor(int index, long cx, long cz, long[] x, long[] z)
        {
            long r = _fightersById[index].Body!.Radius;
            if (cx - r < _minX || cx + r > _maxX || cz - r < _minZ || cz + r > _maxZ) return false;
            if (_obstacleIndex.AnyOverlapsCircle(cx, cz, r)) return false;   // sous-lot V2.26 : décor rangé par cases
            for (int j = 0; j < _fightersById.Count; j++)
                if (j != index && Solid(index, j) && !_fightersById[j].Out && Planar.CirclesOverlap(cx, cz, r, x[j], z[j], _fightersById[j].Body!.Radius))
                    return false;
            return true;
        }
    }
}
