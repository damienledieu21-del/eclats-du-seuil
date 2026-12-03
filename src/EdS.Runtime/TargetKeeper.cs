using System.Collections.Generic;
using System.Linq;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Simulation.Engine;

namespace EdS.Runtime
{
    /// <summary>
    /// Sous-lot 11.9 (essai de Damien du 22 octobre 2026 : cible perdue de vue remplacée « après un court délai ») : garde de la cible du
    /// joueur. Une cible vivante qui passe derrière le décor reste la cible pendant <see cref="LostDelayMs"/> (un loup qui passe derrière
    /// un tronc ne fait plus changer de cible) ; au-delà, ou si elle meurt ou part, elle est remplacée par le premier ennemi vivant en vue
    /// (ou par aucune). Partagé par le pont solo et le client réseau ; compté en ticks du moteur, sans horloge réelle. Pendant le délai,
    /// l'ennemi caché ne s'affiche pas (sa fiche non plus) et une compétence lancée sur lui est refusée par le moteur (hors de vue).
    /// </summary>
    public sealed class TargetKeeper
    {
        /// <summary>Délai avant de remplacer une cible vivante perdue de vue.</summary>
        public const long LostDelayMs = 1000;

        /// <summary>
        /// V3.00 (défaut 21 de l'essai du 3 décembre 2026 : « un sanglier hors de vue reste ciblé, la cible ne se lâche pas ») : avec une portée
        /// de choix (zone du monde), une créature calme (pas engagée) n'est choisie d'elle-même qu'à <see cref="QuietRangeMeters"/> m au plus,
        /// et lâchée au-delà ; une créature engagée l'est dans toute la portée. Celle que le joueur a choisie (Tab, clic) reste la sienne.
        /// </summary>
        public const double QuietRangeMeters = 10.0;

        /// <summary><see cref="QuietRangeMeters"/> en virgule fixe du moteur.</summary>
        public static readonly Fixed QuietRange = Fixed.FromInt(10);

        private string? _lost;
        private long _lostSinceTick;
        private string? _chosen;

        /// <summary>Oublie la cible perdue (nouveau combat, choix du joueur).</summary>
        public void Reset()
        {
            _lost = null;
            _chosen = null;
        }

        /// <summary>V3.00 : le joueur a choisi <paramref name="id"/> (Tab, clic) : gardée même calme et loin, tant qu'elle est en vue et à portée.</summary>
        public void Chose(string? id) => _chosen = id;

        /// <summary>
        /// V3.00 : une créature que le jeu choisit de lui-même : engagée dans le combat, ou à <see cref="QuietRangeMeters"/> m au plus du joueur
        /// (emprises comprises).
        /// </summary>
        public static bool Wanted(CombatEngine engine, string playerId, OtherState enemy)
        {
            if (engine is null) throw new System.ArgumentNullException(nameof(engine));
            if (enemy is null) throw new System.ArgumentNullException(nameof(enemy));
            if (enemy.View.Engaged) return true;
            CombatantView me = engine.View(playerId);
            if (!(me.Position is GroundVector a) || !(enemy.View.Position is GroundVector b)) return true;
            return QuietReach(a, me.Radius, b, enemy.View.Radius);
        }

        /// <summary>
        /// V3.00 : deux emprises (centres <paramref name="a"/>, <paramref name="b"/>, rayons) à <see cref="QuietRange"/> au plus l'une de
        /// l'autre, bords compris. Revue Codex de la PR #317 : en unités brutes du moteur (entiers vérifiés), comme
        /// <see cref="CombatDisplay.NearbyEnemies"/> : distance au carré comparée au carré de la portée augmentée des deux rayons, sans arrondi
        /// de flottant à la limite.
        /// </summary>
        public static bool QuietReach(GroundVector a, Fixed? radiusA, GroundVector b, Fixed? radiusB)
        {
            long reach = checked(QuietRange.Raw + (radiusA?.Raw ?? 0) + (radiusB?.Raw ?? 0));
            long dx = checked(b.X.Raw - a.X.Raw), dz = checked(b.Z.Raw - a.Z.Raw);
            return checked(dx * dx + dz * dz) <= checked(reach * reach);
        }

        /// <summary>
        /// Cible à garder au tick <paramref name="tick"/> : <paramref name="current"/> si elle est en vue, ou vivante et perdue de vue depuis
        /// moins de <see cref="LostDelayMs"/> ; sinon le premier ennemi vivant en vue (ou null).
        /// </summary>
        /// <param name="range">Sous-lot 12.8 : portée de choix (zone du monde) : la remplaçante est l'ennemi en vue le plus proche dans cette
        /// portée, et une cible qui en sort compte comme perdue ; null : sans portée, ordre du scénario.</param>
        public string? Keep(CombatEngine engine, string playerId, IReadOnlyList<ConvexPolygon>? sight, string? current, Fixed? range = null)
        {
            List<OtherState> seen = CombatDisplay.NearbyEnemies(engine, playerId, sight, range).ToList();
            if (current != null && seen.FirstOrDefault(e => e.Id == current) is OtherState kept)
            {
                // V3.00 (défaut 21) : une cible choisie par le jeu, calme et au-delà de la portée de calme, est lâchée (pas celle du joueur).
                if (range == null || current == _chosen || Wanted(engine, playerId, kept))
                {
                    _lost = null;
                    return current;
                }
                _lost = null;
                return seen.FirstOrDefault(e => e.Id != current && Wanted(engine, playerId, e))?.Id;
            }
            long tick = engine.CurrentTick;
            // V2.97 : la cible seule (IsLivingEnemy), plus la vue entière de chaque combattant ; même réponse que LivingEnemies sans décor.
            if (current != null && (sight != null || range != null) && CombatDisplay.IsLivingEnemy(engine, playerId, current))
            {
                if (_lost != current)
                {
                    _lost = current;
                    _lostSinceTick = tick;
                }
                if (checked((tick - _lostSinceTick) * engine.TickMilliseconds) < LostDelayMs) return current;
            }
            _lost = null;
            if (current != null && current == _chosen) _chosen = null;
            return range == null ? seen.FirstOrDefault()?.Id : seen.FirstOrDefault(e => Wanted(engine, playerId, e))?.Id;
        }
    }
}
