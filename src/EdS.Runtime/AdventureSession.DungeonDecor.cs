using System;
using System.Collections.Generic;
using EdS.Data.Exploration;
using EdS.Domain.Space;
using EdS.World;

namespace EdS.Runtime
{
    public sealed partial class AdventureSession
    {
        private AdventureMap? _decorMap;
        private DungeonPlan? _decorPlan;

        /// <summary>V3.28.1 : le plan du dessous où l'on est (gardé tant que la carte ne change pas), ou null ailleurs. Affichage seulement.</summary>
        public DungeonPlan? DungeonDecor
        {
            get
            {
                AdventureMap map = Map;
                if (ReferenceEquals(map, _decorMap)) return _decorPlan;
                _decorMap = map;
                CombatSpace? space = World.AreaSpace ?? World.Zone.Setup.Space;
                _decorPlan = map.Underground && space != null ? EdS.Runtime.DungeonPlan.Of(space, map) : null;
                return _decorPlan;
            }
        }

        /// <summary>
        /// V3.28.1 : les places de ce dessous où aucun petit détail ne se pose : personnages, points sûrs et nœuds de la carte, pièges et leur mécanisme, sceau,
        /// pierre de l'Héroïque, trésors, pierres gravées et éléments d'énigme (trouvés ou non).
        /// </summary>
        public IReadOnlyList<(double X, double Z)> DungeonKeepClear()
        {
            var keep = new List<(double X, double Z)>(Map.Clearings);
            void Add(GroundVector p) => keep.Add((p.X.Raw / 10000.0, p.Z.Raw / 10000.0));
            foreach (TrapState t in World.Traps)
            {
                Add(t.Trap.Position);
                Add(t.Trap.Disarm.Position);
            }
            if (Seal is SealView seal) keep.Add((seal.X, seal.Z));
            if (HeroicStone is HeroicStoneView stone) keep.Add((stone.X, stone.Z));
            foreach (Treasure t in World.TreasuresShown) Add(t.Position);
            foreach (EngravedStone s in World.StonesHere) Add(s.Position);
            foreach (Puzzle p in World.PuzzlesHere(true))
                foreach (PuzzleElement e in p.Elements) Add(e.Position);
            return keep;
        }
    }
}
