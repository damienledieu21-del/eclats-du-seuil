using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Saves;
using EdS.Data.WorldBosses;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Simulation.Engine;

namespace EdS.World
{
    /// <summary>V3.23 : motif d'un refus de réparation (rien ne change alors).</summary>
    public enum WorldBossRepairRefusal
    {
        None = 0,

        /// <summary>Aucun dégât de cette clé (déjà réparé, ou inconnu du livre des boss).</summary>
        Unknown = 1,

        /// <summary>Le personnage n'est pas devant l'objectif brisé (à plus de <see cref="WorldSession.RepairRange"/>).</summary>
        NotNear = 2,

        /// <summary>Le boss assiège encore cette cible : on répare après.</summary>
        UnderAssault = 3,

        /// <summary>Il manque des matériaux ou de l'argent (voir <see cref="WorldBossDamageSite.Missing"/>).</summary>
        Missing = 4,

        /// <summary>Hors de la zone du boss, ou partie sans boss du monde.</summary>
        NotHere = 5,
    }

    /// <summary>V3.23 : un objectif brisé par un boss du monde, tel que le joueur le voit (place, nom, matériaux de la réparation).</summary>
    public sealed class WorldBossDamageSite
    {
        public string Key { get; }
        public string Boss { get; }
        public string Target { get; }
        public string Objective { get; }
        public GroundVector Position { get; }

        /// <summary>Texte du nom de l'objectif (« la palissade ») ; null : l'identifiant.</summary>
        public string? Name { get; }

        /// <summary>Réparation demandée (null : rien à fournir, un geste suffit).</summary>
        public WorldBossRepair? Repair { get; }

        /// <summary>Ce qui manque encore au personnage (objet, quantité) ; l'argent sous la clé « money ».</summary>
        public IReadOnlyList<KeyValuePair<string, long>> Missing { get; }

        internal WorldBossDamageSite(SavedWorldBossDamage d, WorldBossObjective o, IReadOnlyList<KeyValuePair<string, long>> missing)
        {
            Key = d.Key;
            Boss = d.Boss;
            Target = d.Target;
            Objective = d.Objective;
            Position = o.Position;
            Name = o.Name;
            Repair = o.Repair;
            Missing = missing;
        }
    }

    public sealed partial class WorldSession
    {
        /// <summary>V3.23 : distance à l'objectif brisé pour le réparer (4 m).</summary>
        public static readonly Fixed RepairRange = Fixed.FromInt(4);

        /// <summary>
        /// V3.23 : dégâts laissés au village par les boss du monde de cette zone, encore à réparer (ordre de la sauvegarde). Un dégât dont le
        /// livre ne connaît plus la cible ou l'objectif n'est pas montré (il reste gardé, sans effet).
        /// </summary>
        public IReadOnlyList<WorldBossDamageSite> WorldBossDamages()
        {
            var sites = new List<WorldBossDamageSite>();
            if (_worldBosses is null) return sites;
            foreach (SavedWorldBossDamage d in _character.WorldBosses.Damages)
            {
                WorldBossDefinition? boss = _worldBosses.Bosses.FirstOrDefault(b => b.Id == d.Boss);
                WorldBossTarget? target = boss?.Targets.FirstOrDefault(t => t.Id == d.Target);
                WorldBossObjective? objective = target?.Objectives.FirstOrDefault(o => o.Id == d.Objective);
                if (objective is null) continue;
                sites.Add(new WorldBossDamageSite(d, objective, MissingFor(objective.Repair)));
            }
            return sites;
        }

        /// <summary>V3.23 : le dégât à réparer le plus proche du personnage, à <see cref="RepairRange"/> au plus ; null : aucun.</summary>
        public WorldBossDamageSite? WorldBossDamageNear()
        {
            CombatantView me = Zone.Engine.View(CombatantId);
            if (!me.IsPresent || !(me.Position is GroundVector at)) return null;
            return WorldBossDamages().Where(d => Near(at, d.Position, RepairRange))
                .OrderBy(d => Planar.LengthSquared(checked(d.Position.X.Raw - at.X.Raw), checked(d.Position.Z.Raw - at.Z.Raw))).ThenBy(d => d.Key, StringComparer.Ordinal)
                .FirstOrDefault();
        }

        /// <summary>
        /// V3.23 : répare l'objectif brisé <paramref name="key"/> (« boss.cible.objectif ») : devant lui, hors de l'assaut de cette cible, avec
        /// tous les matériaux et l'argent demandés (retirés ensemble) ; tout ou rien. Rend le motif d'un refus (rien ne change alors).
        /// </summary>
        public WorldBossRepairRefusal RepairWorldBossDamage(string key)
        {
            if (key is null) throw new ArgumentNullException(nameof(key));
            if (_worldBosses is null) return WorldBossRepairRefusal.NotHere;
            WorldBossDamageSite? site = WorldBossDamages().FirstOrDefault(d => d.Key == key);
            if (site is null) return WorldBossRepairRefusal.Unknown;
            CombatantView me = Zone.Engine.View(CombatantId);
            if (!me.IsPresent || !(me.Position is GroundVector at) || !Near(at, site.Position, RepairRange)) return WorldBossRepairRefusal.NotNear;
            int i = WorldBossIndex(site.Boss);
            if (_worldBossEvents[i] is WorldBossEvent e && e.Stage == WorldBossStage.Assault && e.Target?.Id == site.Target) return WorldBossRepairRefusal.UnderAssault;
            if (site.Missing.Count > 0) return WorldBossRepairRefusal.Missing;
            if (site.Repair is WorldBossRepair repair)
            {
                // Tout est là (vérifié ci-dessus) : chaque retrait réussit ; un retrait refusé (jamais) remet ce qui a été pris.
                var taken = new List<KeyValuePair<string, int>>();
                foreach (KeyValuePair<string, int> need in repair.Items)
                {
                    if (Inventory.Remove(need.Key, need.Value) == InventoryRefusal.None) { taken.Add(need); continue; }
                    foreach (KeyValuePair<string, int> back in taken) Inventory.Add(back.Key, back.Value);
                    return WorldBossRepairRefusal.Missing;
                }
                if (repair.Money > 0) _character = _character.WithMoney(checked(_character.Money - repair.Money));
            }
            _character = _character.WithWorldBosses(_character.WorldBosses.WithoutDamage(key));
            return WorldBossRepairRefusal.None;
        }

        internal void GiveMoneyForTest(long money) => _character = _character.WithMoney(checked(_character.Money + money));

        private IReadOnlyList<KeyValuePair<string, long>> MissingFor(WorldBossRepair? repair)
        {
            var missing = new List<KeyValuePair<string, long>>();
            if (repair is null) return missing;
            foreach (KeyValuePair<string, int> need in repair.Items)
            {
                long have = Inventory.Available(need.Key);
                if (have < need.Value) missing.Add(new KeyValuePair<string, long>(need.Key, need.Value - have));
            }
            if (_character.Money < repair.Money) missing.Add(new KeyValuePair<string, long>("money", repair.Money - _character.Money));
            return missing;
        }
    }
}
