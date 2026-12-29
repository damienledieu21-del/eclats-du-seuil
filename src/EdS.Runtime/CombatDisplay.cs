using EdS.Data.Dungeons;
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
    /// Sous-lot 10.3 : état à afficher calculé depuis un moteur (joueur, autres combattants), partagé par le pont temps réel (solo) et par
    /// le client réseau, qui affichent ainsi exactement la même chose. Lecture seule : rien n'est modifié dans le moteur.
    /// </summary>
    public static class CombatDisplay
    {
        /// <summary>État du joueur au début du prochain tick ; <paramref name="targetId"/> sert à l'indisponibilité « aucune cible ».</summary>
        public static PlayerState Player(CombatEngine engine, CombatRules rules, string playerId, string? targetId)
        {
            if (engine is null) throw new ArgumentNullException(nameof(engine));
            if (rules is null) throw new ArgumentNullException(nameof(rules));
            CombatantView me = engine.View(playerId);
            long tick = engine.CurrentTick;
            double tickSeconds = engine.TickMilliseconds / 1000.0;
            CombatantRules effective = me.Rules!;
            var slots = new List<SkillSlot>();
            CharacterBuild build = me.Character!.Build;
            for (int slot = 0; slot <= RealtimeCombat.UltimateSlot; slot++)
            {
                if (slot < RealtimeCombat.UltimateSlot && slot >= build.ActiveSkills.Count) continue;
                SkillDefinition? skill = IntentionPlanner.SkillAt(me, slot);
                if (skill is null) continue;
                SkillCombatDefinition combat = skill.Combat!;
                long readyTick = Math.Max(me.CooldownReadyTick(skill.Id), me.GlobalCooldownReadyTick);
                double remaining = Math.Max(0, readyTick - tick) * tickSeconds;
                bool ultimate = slot == RealtimeCombat.UltimateSlot;
                // Le seul contrôle de disponibilité, partagé avec le serveur (revue Codex de la PR #19).
                string? unavailable = IntentionPlanner.Unavailable(me, skill, ultimate, tick, tickSeconds, rules, targetId != null);
                slots.Add(new SkillSlot(slot, skill.Id, skill.Name, ultimate, combat.EnduranceCost, effective.CooldownMs(skill, combat) / 1000.0,
                    remaining, unavailable));
            }
            return new PlayerState(me, rules.ResonanceMax, effective.RampartChargesMax, slots, targetId,
                Math.Max(0, me.ParryRecoveryUntilTick - tick) * tickSeconds);
        }

        /// <summary>
        /// Les autres combattants (ennemis et alliés), dans l'ordre du scénario. Le temps avant la prochaine attaque (télégraphie, jamais
        /// négatif) est diminué de <paramref name="telegraphLeadSeconds"/> (0 en solo ; en réseau, le temps aller-retour lissé : sous-lot
        /// 10.6, option B de la parade) et de <paramref name="elapsedSeconds"/>, le temps déjà écoulé dans le tick en cours (revue Codex de
        /// la PR #23, tour 3 : le compte à rebours et la barre s'écoulent en continu entre deux ticks au lieu d'avancer par sauts de 50 ms).
        /// Seul l'affichage change : le moteur n'est pas touché. Sous-lot 11.4d (revue Codex de la PR #32, 16e tour) : la liste comprend aussi
        /// les absents (attendus, refusés, partis), pour que l'affichage prépare leur corps avant une arrivée ; chaque affichage les saute
        /// (<c>View.IsPresent</c> faux) : corps cachés, ni barre ni fiche, jamais ciblés (<see cref="LivingEnemies"/>). Sous-lot 11.6 : avec
        /// le décor (<paramref name="obstacles"/>, combat positionné), chacun dit s'il est en vue du joueur (<see cref="OtherState.InSight"/>).
        /// </summary>
        public static IReadOnlyList<OtherState> Others(CombatEngine engine, string playerId, double telegraphLeadSeconds = 0, double elapsedSeconds = 0,
            IReadOnlyList<ConvexPolygon>? obstacles = null)
        {
            if (engine is null) throw new ArgumentNullException(nameof(engine));
            if (double.IsNaN(telegraphLeadSeconds) || double.IsInfinity(telegraphLeadSeconds) || telegraphLeadSeconds < 0)
                throw new ArgumentOutOfRangeException(nameof(telegraphLeadSeconds), $"Avance de la télégraphie de {telegraphLeadSeconds} s : positive ou nulle et finie.");
            if (double.IsNaN(elapsedSeconds) || double.IsInfinity(elapsedSeconds) || elapsedSeconds < 0)
                throw new ArgumentOutOfRangeException(nameof(elapsedSeconds), $"Temps écoulé dans le tick de {elapsedSeconds} s : positif ou nul et fini.");
            double shift = telegraphLeadSeconds + elapsedSeconds;
            CombatantView me = engine.View(playerId);
            long tick = engine.CurrentTick;
            double tickSeconds = engine.TickMilliseconds / 1000.0;
            // V3.21 : un piège (équipe des pièges) n'est ni montré, ni ciblé comme une créature : seules ses annonces au sol se voient.
            return engine.CombatantIds.Where(id => id != playerId && !DungeonValidator.IsTrapTeam(engine.PresenceOf(id).Team)).Select(id =>
            {
                CombatantView v = engine.View(id);
                double? next = v.NextAttackTick is long n && Announces(engine, v, me) ? Math.Max(0, Math.Max(0, n - tick) * tickSeconds - shift) : (double?)null;
                return new OtherState(v, v.Team != me.Team, next, InSight(me, v, obstacles));
            }).ToList();
        }

        /// <summary>V2.99 : marge (m) ajoutée à la portée d'un coup pour qu'il s'annonce (la créature s'approche pendant le compte à rebours).</summary>
        public const double AnnounceMargin = 1.5;

        /// <summary>
        /// V2.99 (défaut 21 de l'essai du 3 décembre 2026 : un sanglier lointain gardait sur la fiche de la cible un « Charge · 3,7 s » qui ne
        /// descendait pas ou recommençait) : le prochain coup programmé d'une créature ne s'annonce (fiche de la cible, étiquette, retour de parade)
        /// que si elle est engagée (<see cref="CombatantView.Engaged"/>) et sa cible à portée de ce coup (portée du coup, ou longueur de sa forme,
        /// entre les emprises, plus <see cref="AnnounceMargin"/>) : une bête qui erre, ou qui ne peut pas atteindre sa cible (de l'autre côté de
        /// la rivière), ne fait plus tourner un compte à rebours qui recommence. Un coup sans portée connue s'annonce comme avant. Affichage seulement.
        /// </summary>
        public static bool Announces(CombatEngine engine, CombatantView v, CombatantView me)
        {
            if (engine is null) throw new ArgumentNullException(nameof(engine));
            if (v is null) throw new ArgumentNullException(nameof(v));
            if (me is null) throw new ArgumentNullException(nameof(me));
            if (!(v.NextAttack is AssailantAttack attack) || v.IsDead || !v.Engaged) return false;
            if (!(attack.Range is Fixed range) || !(v.Position is GroundVector at)) return true;
            CombatantView? target = v.CurrentTarget is null ? null
                : v.CurrentTarget == me.Id ? me
                : engine.CombatantIds.Contains(v.CurrentTarget) ? engine.View(v.CurrentTarget) : null;
            if (target is null || !(target.Position is GroundVector t)) return true;
            return Reaches(at.X.Raw / 10000.0, at.Z.Raw / 10000.0, (v.Radius?.Raw ?? 0) / 10000.0, t.X.Raw / 10000.0, t.Z.Raw / 10000.0,
                (target.Radius?.Raw ?? 0) / 10000.0, range.Raw / 10000.0);
        }

        /// <summary>
        /// V2.99 (défaut 21 ; relecture indépendante de la PR #316 : la règle de portée se teste seule) : un coup de portée <paramref name="range"/>
        /// donné depuis (<paramref name="x"/>, <paramref name="z"/>), emprise <paramref name="radius"/>, atteint-il la cible en
        /// (<paramref name="targetX"/>, <paramref name="targetZ"/>), emprise <paramref name="targetRadius"/>, à <see cref="AnnounceMargin"/> près ? (m)
        /// </summary>
        public static bool Reaches(double x, double z, double radius, double targetX, double targetZ, double targetRadius, double range)
        {
            double dx = targetX - x, dz = targetZ - z;
            return Math.Sqrt(dx * dx + dz * dz) - radius - targetRadius <= range + AnnounceMargin;
        }

        /// <summary>
        /// Sous-lot 11.6 : <paramref name="other"/> est-il en vue de <paramref name="me"/> ? Oui sans décor ou sans position ; sinon, aucun
        /// obstacle ne touche le segment entre leurs centres (la règle de ligne de vue du moteur, sous-lot 11.4b).
        /// </summary>
        public static bool InSight(CombatantView me, CombatantView other, IReadOnlyList<ConvexPolygon>? obstacles)
        {
            if (me is null) throw new ArgumentNullException(nameof(me));
            if (other is null) throw new ArgumentNullException(nameof(other));
            if (obstacles is null || me.Position is not { } a || other.Position is not { } b) return true;
            return InSightAt(a.X.Raw, a.Z.Raw, b.X.Raw, b.Z.Raw, obstacles);
        }

        /// <summary>
        /// Revue Codex de la PR #34 : ligne de vue entre deux places quelconques (en dix-millièmes de mètre), par exemple les places
        /// affichées entre deux ticks ; oui sans décor. Même règle que <see cref="InSight(CombatantView, CombatantView, IReadOnlyList{ConvexPolygon}?)"/>.
        /// </summary>
        public static bool InSightAt(long ax, long az, long bx, long bz, IReadOnlyList<ConvexPolygon>? obstacles)
        {
            if (obstacles is null) return true;
            foreach (ConvexPolygon obstacle in obstacles)
                if (obstacle.IntersectsSegment(ax, az, bx, bz)) return false;
            return true;
        }

        /// <summary>Décor d'un espace en polygones (null sans espace) : tout ce qui arrête la marche (place, prédiction du mouvement).</summary>
        public static IReadOnlyList<ConvexPolygon>? Obstacles(CombatSpace? space) =>
            space?.Obstacles.Select(o => new ConvexPolygon(o.Points)).ToList();

        /// <summary>
        /// Sous-lot 11.9 : décor qui arrête la vue (null sans espace), à garder pour <see cref="Others"/> et <see cref="InSightAt"/> : les
        /// obstacles bas (rivière) arrêtent la marche mais pas la vue, comme dans le moteur.
        /// </summary>
        /// <summary>
        /// Relecture indépendante de la PR #158 : deux espaces identiques (mêmes bornes, mêmes obstacles, dans le même ordre ; un secteur
        /// renouvelé reprend les obstacles de l'aire tels quels) ; sert à ne pas refaire la vue, la carte ou les trajets pour rien.
        /// </summary>
        public static bool SameSpace(CombatSpace? a, CombatSpace? b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a is null || b is null || !a.Min.Equals(b.Min) || !a.Max.Equals(b.Max) || a.Obstacles.Count != b.Obstacles.Count) return false;
            for (int i = 0; i < a.Obstacles.Count; i++)
                if (!ReferenceEquals(a.Obstacles[i], b.Obstacles[i])) return false;
            return true;
        }

        public static IReadOnlyList<ConvexPolygon>? SightObstacles(CombatSpace? space) =>
            space?.Obstacles.Where(o => !o.Low).Select(o => new ConvexPolygon(o.Points)).ToList();

        /// <summary>
        /// Ennemis vivants, dans l'ordre du scénario ; avec le décor (<paramref name="obstacles"/>), seulement ceux en vue du joueur
        /// (revue Codex de la PR #34 : un ennemi caché ne s'affiche pas, il ne se cible donc pas non plus).
        /// </summary>
        public static IEnumerable<OtherState> LivingEnemies(CombatEngine engine, string playerId, IReadOnlyList<ConvexPolygon>? obstacles = null) =>
            Others(engine, playerId, 0, 0, obstacles).Where(o => o.IsEnemy && !o.View.IsDead && o.View.IsPresent && o.InSight);   // 11.4d : un absent ne s'affiche pas

        /// <summary>
        /// Sous-lot 12.8 : ennemis vivants en vue, à <paramref name="range"/> mètres au plus du joueur (écart entre les centres), du plus
        /// proche au plus loin (à égalité, ordre du scénario) ; sans portée, <see cref="LivingEnemies"/>. Une zone du monde compte des
        /// dizaines de créatures : la cible se choisit parmi les proches. Calcul entier sur les places du moteur.
        /// </summary>
        public static IEnumerable<OtherState> NearbyEnemies(CombatEngine engine, string playerId, IReadOnlyList<ConvexPolygon>? obstacles, Fixed? range)
        {
            if (range is not Fixed r) return LivingEnemies(engine, playerId, obstacles);
            CombatantView me = engine.View(playerId);
            if (me.Position is not GroundVector at) return LivingEnemies(engine, playerId, obstacles);
            long limit = checked(r.Raw * r.Raw);
            // V2.97 (village à 15 images/s : chaque question « un ennemi près de moi ? » fabriquait la vue entière, et la cible, de chaque
            // combattant de la zone) : la présence et la distance d'abord (PresenceOf), la vue entière et la ligne de vue seulement à portée.
            // Mêmes ennemis, dans le même ordre (distance, puis ordre du scénario), mêmes états que LivingEnemies.
            var near = new List<(OtherState Other, long Distance)>();
            long tick = engine.CurrentTick;
            double tickSeconds = engine.TickMilliseconds / 1000.0;
            foreach (string id in engine.CombatantIds)
            {
                if (id == playerId) continue;
                CombatantPresence p = engine.PresenceOf(id);
                if (p.Team == me.Team || p.IsDead || !p.IsPresent || DungeonValidator.IsTrapTeam(p.Team) || Distance2(at, p.Position) is not long d || d > limit) continue;
                CombatantView v = engine.View(id);
                if (!InSight(me, v, obstacles)) continue;
                double? next = v.NextAttackTick is long n && Announces(engine, v, me) ? Math.Max(0, Math.Max(0, n - tick) * tickSeconds) : (double?)null;
                near.Add((new OtherState(v, true, next, true), d));
            }
            return near.OrderBy(x => x.Distance).Select(x => x.Other);
        }

        /// <summary>
        /// V2.97 : <paramref name="id"/> est-il un ennemi vivant et présent du joueur (comme <see cref="LivingEnemies"/> sans décor), sans
        /// fabriquer la vue de chaque combattant ?
        /// </summary>
        public static bool IsLivingEnemy(CombatEngine engine, string playerId, string id)
        {
            if (engine is null) throw new ArgumentNullException(nameof(engine));
            if (id == playerId || !engine.HasCombatant(id)) return false;
            CombatantPresence p = engine.PresenceOf(id);
            return p.Team != engine.PresenceOf(playerId).Team && !p.IsDead && p.IsPresent && !DungeonValidator.IsTrapTeam(p.Team);   // V3.21 : jamais un piège
        }

        /// <summary>Carré de l'écart entre deux places (dix-millièmes de mètre au carré) ; null sans place.</summary>
        private static long? Distance2(GroundVector a, GroundVector? b)
        {
            if (b is not GroundVector p) return null;
            long dx = checked(p.X.Raw - a.X.Raw), dz = checked(p.Z.Raw - a.Z.Raw);
            return checked(dx * dx + dz * dz);
        }

        /// <summary>Personnages alliés vivants autres que le joueur, dans l'ordre du scénario (coopération, lot 10).</summary>
        public static IEnumerable<OtherState> LivingAllies(CombatEngine engine, string playerId) =>
            Others(engine, playerId).Where(o => !o.IsEnemy && !o.View.IsDead && o.View.IsPresent && o.View.Kind == CombatantKind.Character);
    }

    /// <summary>
    /// Sous-lot 10.3 (extrait du pont du 9.2) : retours à afficher (dégâts, blocage, parade…) déduits de la différence des compteurs du
    /// moteur d'un tick à l'autre. File bornée : au-delà de <see cref="MaxPending"/>, les plus anciens sont abandonnés.
    /// </summary>
    public sealed class FeedbackTracker
    {
        /// <summary>Retours conservés au plus.</summary>
        public const int MaxPending = 256;

        private readonly List<CombatFeedback> _pending = new List<CombatFeedback>();
        private readonly Dictionary<string, CombatantCounters> _counters = new Dictionary<string, CombatantCounters>(StringComparer.Ordinal);
        private readonly Dictionary<string, bool> _dead = new Dictionary<string, bool>(StringComparer.Ordinal);
        private readonly ImpactTracker _impacts = new ImpactTracker();

        public FeedbackTracker(CombatEngine engine) => Reset(engine);

        /// <summary>Repart de l'état actuel du moteur sans produire de retour (moteur reconstruit après une resynchronisation).</summary>
        public void Reset(CombatEngine engine)
        {
            if (engine is null) throw new ArgumentNullException(nameof(engine));
            _counters.Clear();
            _dead.Clear();
            _impacts.Reset();   // V3.27.0
            foreach (string id in engine.CombatantIds)
            {
                CombatantView view = engine.View(id);
                _counters[id] = view.Counters;
                _dead[id] = view.IsDead;
            }
        }

        /// <summary>
        /// Relecture indépendante de la PR #158 : oublie la référence des compteurs de <paramref name="id"/> ; ils comptent de nouveau depuis
        /// zéro au prochain <see cref="Collect"/> (combattant d'arrivée, toujours nouveau : son premier tick n'est pas perdu).
        /// </summary>
        public void Forget(string id)
        {
            if (id is null) throw new ArgumentNullException(nameof(id));
            _counters.Remove(id);
            _dead.Remove(id);
        }

        public void Add(CombatFeedback feedback)
        {
            if (feedback is null) throw new ArgumentNullException(nameof(feedback));
            if (_pending.Count >= MaxPending) _pending.RemoveAt(0);
            _pending.Add(feedback);
        }

        /// <summary>Retours apparus depuis le dernier appel, dans l'ordre ; la file est vidée.</summary>
        public IReadOnlyList<CombatFeedback> Drain()
        {
            CombatFeedback[] drained = _pending.ToArray();
            _pending.Clear();
            return drained;
        }

        /// <summary>V3.27.0 : verse les coups portés depuis le dernier appel dans <paramref name="into"/> (vidée d'abord), dans l'ordre.</summary>
        public void DrainImpacts(List<Impact> into) => _impacts.Drain(into ?? throw new ArgumentNullException(nameof(into)));

        /// <summary>
        /// Retours du tick qui vient d'être simulé (à appeler après chaque <see cref="CombatEngine.Step"/>). Revue Codex de la PR #32 (29e
        /// tour) : un combattant entré par <see cref="CombatEngine.Join"/> depuis la création du suivi est découvert ici ; il part de
        /// compteurs nuls et vivant (son état à l'entrée), donc seuls ses vrais retours depuis son arrivée sont produits.
        /// </summary>
        /// <param name="engine">Moteur dont le tick vient d'être simulé.</param>
        /// <param name="rejectedDetail">V2.95 (revue Codex de la PR #311) : explication affichable d'un refus d'un combattant, figée dans le
        /// retour au moment de sa collecte (null : aucune) ; affichage seulement.</param>
        public void Collect(CombatEngine engine, Func<string, string?>? rejectedDetail = null)
        {
            if (engine is null) throw new ArgumentNullException(nameof(engine));
            int index = 0;
            foreach (string id in engine.CombatantIds)
            {
                // V2.97 (village à 15 images/s) : les compteurs et la mort seuls (CountersOf, PresenceOf), plus la vue entière de chaque
                // combattant à chaque tick.
                bool dead = engine.PresenceOf(id).IsDead;
                if (!_counters.TryGetValue(id, out CombatantCounters? before))
                {
                    before = new CombatantCounters();
                    _dead[id] = false;
                }
                CombatantCounters after = engine.CountersOf(id);
                Count(id, before.DamageTaken, after.DamageTaken, FeedbackKind.DamageTaken, rejectedDetail);
                Count(id, before.DamageAbsorbed, after.DamageAbsorbed, FeedbackKind.Absorbed, rejectedDetail);
                Count(id, before.Blocks, after.Blocks, FeedbackKind.Blocked, rejectedDetail);
                Count(id, before.PerfectParries, after.PerfectParries, FeedbackKind.PerfectParry, rejectedDetail);
                Count(id, before.FailedParries, after.FailedParries, FeedbackKind.FailedParry, rejectedDetail);
                Count(id, before.GuardBreaks, after.GuardBreaks, FeedbackKind.GuardBroken, rejectedDetail);
                Count(id, before.CriticalHits, after.CriticalHits, FeedbackKind.CriticalHit, rejectedDetail);
                Count(id, before.UltimatesCast, after.UltimatesCast, FeedbackKind.Ultimate, rejectedDetail);
                Count(id, before.CommandsRejected, after.CommandsRejected, FeedbackKind.Rejected, rejectedDetail);
                bool died = dead && !_dead[id];
                if (died) Add(new CombatFeedback(FeedbackKind.Died, id, 0, null));
                _impacts.Note(index++, id, before, after, died);   // V3.27.0 : CombatantIds et PlaceAt ont le même ordre
                _counters[id] = after;
                _dead[id] = dead;
            }
            _impacts.Close(engine);
        }

        private void Count(string id, long before, long after, FeedbackKind kind, Func<string, string?>? rejectedDetail)
        {
            if (after > before) Add(new CombatFeedback(kind, id, after - before, kind == FeedbackKind.Rejected ? rejectedDetail?.Invoke(id) : null));
        }
    }
}
