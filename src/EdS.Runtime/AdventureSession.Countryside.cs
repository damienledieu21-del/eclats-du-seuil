using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Corruption;
using EdS.Data.Dungeons;
using EdS.Data.Exploration;
using EdS.Data.Story;
using EdS.Data.Zones;
using EdS.Domain.Combat;
using EdS.Domain.Space;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.29.2 : ce dont la rase campagne (<see cref="Countryside"/>) s'écarte : tout ce que le joueur cherche, combat, cueille ou croise dans la zone, d'après les
    /// catalogues du jeu, à toute heure, en toute saison et à toute étape de l'histoire (rien ne dépend du moment : la campagne est la même à chaque visite).
    /// </summary>
    public sealed partial class AdventureSession
    {
        /// <summary>Rayons (m) dégagés : une créature (et ce qu'elle parcourt), une découverte, un PNJ ou une récolte, le trajet d'un PNJ, un grand combat.</summary>
        internal const double CreatureClear = 13, FindClear = 10, PersonClear = 9, WalkClear = 4.5, BossClear = 34;

        private IReadOnlyList<(double X, double Z, double Radius)> CountrysideClear()
        {
            var clear = new List<(double X, double Z, double Radius)>();
            void Add(GroundVector p, double radius) => clear.Add((Meters(p.X), Meters(p.Z), radius));
            // Créatures à leur place, avec ce qu'elles parcourent.
            foreach (CombatantSetup c in _zone.Setup.Combatants)
                if (c.Placement is CombatantPlacement at)
                    Add(at.Position, CreatureClear + ((c as AssailantSetup)?.Behavior?.Wander is WanderBehavior w ? Math.Min(8, Meters(w.Radius)) : 0));
            void Event(WorldEventDefinition e)
            {
                foreach (WorldEventGroup g in e.Groups)
                {
                    if (g.Position is GroundVector rift) Add(rift, CreatureClear);
                    foreach (WorldEventCreature c in g.Creatures) Add(c.Position, FindClear);
                    foreach (WorldEventCreature c in g.Haunts) Add(c.Position, FindClear);
                }
                if (e.Refuge is GroundVector refuge) Add(refuge, FindClear);
                if (e.Fire is WorldEventFire fire)
                {
                    double cell = Meters(fire.Cell), x = Meters(fire.Origin.X), z = Meters(fire.Origin.Z);
                    clear.Add((x + fire.Columns * cell / 2, z + fire.Rows * cell / 2, Math.Max(fire.Columns, fire.Rows) * cell * 0.75 + 4));
                    foreach (GroundVector well in fire.Wells) Add(well, PersonClear);
                }
            }
            foreach (WorldEventDefinition e in _zone.Events) Event(e);
            // Points sûrs, portes, secrets, ateliers, récoltes, habitants à toute heure et leurs trajets.
            foreach (SafePoint p in _zone.SafePoints) Add(p.Position, PersonClear);
            foreach (Door d in _zone.Doors) Add(d.Position, PersonClear);
            foreach (ZoneSecret s in _zone.Secrets) Add(s.Position, FindClear);
            foreach (WorldMarker m in Workshops().Concat(Nodes()).Concat(NpcsByDay())) clear.Add((m.X, m.Z, PersonClear));
            foreach (Npc npc in _story.VisitorsOf(HereKey))
            {
                GroundVector? last = null;
                foreach (ScheduleSlot slot in npc.AllSlots)
                {
                    if (slot.Zone != HereKey && !(slot.Zone is null && npc.Zone == HereKey))
                    {
                        last = null;
                        continue;
                    }
                    Add(slot.Position, PersonClear);
                    if (last is GroundVector from) Walk(from, slot.Position);
                    last = slot.Position;
                }
            }
            void Walk(GroundVector a, GroundVector b)
            {
                double ax = Meters(a.X), az = Meters(a.Z), dx = Meters(b.X) - ax, dz = Meters(b.Z) - az, length = Math.Sqrt(dx * dx + dz * dz);
                if (length > 600) return;   // un voyage : par la route
                for (double t = 0; t < length; t += 6) clear.Add((ax + dx * t / length, az + dz * t / length, WalkClear));
            }
            // Découvertes.
            if (_exploration is ExplorationBook book)
            {
                foreach (EdS.Data.Exploration.Discovery d in book.All)
                {
                    if (d.Zone != _zone.Id) continue;
                    Add(d.Position, FindClear);
                    if (d is Puzzle puzzle)
                        foreach (PuzzleElement e in puzzle.Elements) Add(e.Position, FindClear);
                    if (d is Hunt hunt)
                    {
                        foreach (HuntStep step in hunt.Steps) Add(step.Position, 7);
                        Add(hunt.Den.Position, FindClear);
                    }
                }
                if (book.Crowns is CrownsHall crowns && crowns.Hall.Zone == _zone.Id) Add(crowns.Stag, FindClear);
            }
            if (_corruption != null && _corruption.ZoneId == _zone.Id)
                foreach (CorruptionArea area in _corruption.Areas.Concat(new[] { _corruption.Source }))
                {
                    Add(area.Position, CreatureClear);
                    Add(area.Altar, FindClear);
                }
            if (_fishingBook != null)
                foreach (var spot in _fishingBook.Spots) Add(spot.Position, FindClear);
            if (_worldBosses != null)
                foreach (var boss in _worldBosses.Bosses)
                {
                    foreach (var site in boss.Sites) Add(site.Position, BossClear);
                    Add(boss.Fallback, BossClear);
                    foreach (var target in boss.Targets)
                    {
                        foreach (var objective in target.Objectives) Add(objective.Position, FindClear);
                        foreach (GroundVector p in target.Route) Add(p, CreatureClear);
                    }
                }
            if (_caravans != null && _caravans.ZoneId == _zone.Id)
                foreach (var caravan in _caravans.Caravans)
                {
                    Event(caravan.Attack);
                    if (caravan.Recovery is { } recovery)
                        foreach (GroundVector chest in recovery.Chests) Add(chest, FindClear);
                }
            if (_moonBook != null && _moonBook.ZoneId == _zone.Id)
            {
                foreach (WorldEventDefinition rift in _moonBook.Rifts) Event(rift);
                foreach (var home in _moonBook.Homes) Add(home.Position, PersonClear);
            }
            if (_seasons != null)
            {
                foreach (var gate in _seasons.Locks)
                    if (gate.Anchor is GroundVector anchor) Add(anchor, FindClear);
                if (_seasons.Flood is { } flood)
                    foreach (var wreck in flood.Wrecks) Add(wreck.At, FindClear);
            }
            if (_chronicleBook != null)
                foreach (var mark in _chronicleBook.Marks)
                    if (mark.Zone == _zone.Id) Add(mark.At, PersonClear);
            if (_rebuilds != null)
                foreach (var site in _rebuilds.Sites)
                    foreach (var stage in site.Stages)
                        foreach (var need in stage.Needs)
                            if (need.Point is GroundVector point) Add(point, FindClear);
            if (_stallsBook != null)
                foreach (var stall in _stallsBook.Stalls)
                    if (stall.Zone == _zone.Id) Add(stall.At, FindClear);
            return clear;
        }
    }
}
