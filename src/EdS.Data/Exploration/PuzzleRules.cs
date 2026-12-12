using System;
using System.Collections.Generic;
using System.Linq;

namespace EdS.Data.Exploration
{
    /// <summary>V3.19 : issue d'un coup joué sur une énigme (<see cref="PuzzleRules.Apply"/>).</summary>
    public enum PuzzleMove
    {
        /// <summary>Refusé, rien n'a changé : élément inconnu, énigme déjà résolue, symbole déjà associé.</summary>
        Refused = 0,

        /// <summary>Ordre : le bon élément, l'ordre avance.</summary>
        Advanced,

        /// <summary>Ordre : le mauvais élément, l'ordre repart du début (ou de ce premier élément, s'il ouvre l'ordre).</summary>
        Wrong,

        /// <summary>Pierres : la pierre (et ses liées) a tourné d'une face.</summary>
        Turned,

        /// <summary>Plaques : la plaque (et ses liées) s'est allumée ou éteinte.</summary>
        Toggled,

        /// <summary>Symboles : premier symbole d'une paire choisi.</summary>
        Selected,

        /// <summary>Symboles : le symbole choisi est lâché (le même, une deuxième fois).</summary>
        Deselected,

        /// <summary>Symboles : la paire est juste, elle reste.</summary>
        Matched,

        /// <summary>Symboles : la paire est fausse, toutes les paires sont défaites.</summary>
        Mismatched,

        /// <summary>Le coup résout l'énigme.</summary>
        Solved,
    }

    /// <summary>
    /// V3.19 : état d'une énigme, immuable : une valeur par élément (ordre : appuis comptés dans l'ordre en cours ; pierres : face ; plaques :
    /// allumée ou non ; symboles : associé ou non), un curseur (ordre : avancée ; symboles : symbole choisi, -1 sans) et le nombre de coups.
    /// </summary>
    public sealed class PuzzleState : IEquatable<PuzzleState>
    {
        private readonly int[] _values;

        public int Cursor { get; }

        /// <summary>Coups joués depuis le départ (borné à <see cref="int.MaxValue"/>), pour l'affichage.</summary>
        public int Moves { get; }

        public int Count => _values.Length;

        public int this[int index] => _values[index];

        public IReadOnlyList<int> Values => Array.AsReadOnly((int[])_values.Clone());

        internal PuzzleState(int[] values, int cursor, int moves)
        {
            _values = values;
            Cursor = cursor;
            Moves = moves;
        }

        internal int[] Copy() => (int[])_values.Clone();

        internal int Next => Moves == int.MaxValue ? Moves : Moves + 1;

        public bool Equals(PuzzleState? other) => other != null && Cursor == other.Cursor && _values.SequenceEqual(other._values);

        public override bool Equals(object? obj) => obj is PuzzleState s && Equals(s);

        public override int GetHashCode()
        {
            unchecked
            {
                int h = Cursor * 397;
                foreach (int v in _values) h = h * 31 + v;
                return h;
            }
        }

        public override string ToString() => $"[{string.Join(",", _values)}] curseur {Cursor}, {Moves} coups";
    }

    /// <summary>
    /// V3.19 : moteur d'énigmes déterministe, pur (aucun état, aucun hasard, aucune horloge) et réutilisable (énigmes des Vallons, de l'Envers,
    /// puis des donjons au V3.21). Quatre genres (<see cref="PuzzleKind"/>) couvrent les leviers à abaisser dans l'ordre, les plaques à
    /// presser, les pierres à aligner, la phrase à reconstituer (un ordre de fragments) et les symboles à associer. Un coup refusé ne change
    /// rien (<see cref="PuzzleMove.Refused"/>, état rendu tel quel). Le validateur prouve que chaque énigme a une solution d'au moins
    /// <see cref="MinMoves"/> coups (<see cref="Shortest"/>, parcours en largeur borné à <see cref="MaxStates"/> états).
    /// </summary>
    public static class PuzzleRules
    {
        /// <summary>Éléments d'une énigme, au plus ; fragments d'un ordre, au plus ; faces d'une pierre ; liées d'un élément.</summary>
        public const int MaxElements = 12, MaxSolution = 16, MaxFaces = 8, MaxLinks = 4;

        /// <summary>États d'une énigme de pierres ou de plaques, au plus (produit des faces).</summary>
        public const int MaxStates = 4096;

        /// <summary>Une énigme se résout en deux coups au moins.</summary>
        public const int MinMoves = 2;

        /// <summary>État de départ.</summary>
        public static PuzzleState Initial(Puzzle p)
        {
            if (p is null) throw new ArgumentNullException(nameof(p));
            var values = new int[p.Elements.Count];
            if (p.PuzzleKind == PuzzleKind.Rotate || p.PuzzleKind == PuzzleKind.Toggle)
                for (int i = 0; i < values.Length; i++) values[i] = p.Elements[i].Initial;
            return new PuzzleState(values, p.PuzzleKind == PuzzleKind.Pairs ? -1 : 0, 0);
        }

        /// <summary>L'énigme est résolue dans l'état <paramref name="s"/>.</summary>
        public static bool IsSolved(Puzzle p, PuzzleState s)
        {
            if (p is null) throw new ArgumentNullException(nameof(p));
            if (s is null) throw new ArgumentNullException(nameof(s));
            if (s.Count != p.Elements.Count) return false;
            switch (p.PuzzleKind)
            {
                case PuzzleKind.Sequence: return s.Cursor == p.Solution.Count;
                case PuzzleKind.Pairs:
                    for (int i = 0; i < s.Count; i++) if (s[i] != 1) return false;
                    return true;
                default:
                    for (int i = 0; i < s.Count; i++) if (s[i] != p.Elements[i].Target) return false;
                    return true;
            }
        }

        /// <summary>
        /// Joue l'élément de rang <paramref name="element"/> dans l'état <paramref name="s"/> : l'issue, et l'état suivant dans
        /// <paramref name="next"/> (le même objet si le coup est refusé). <paramref name="s"/> n'est jamais modifié.
        /// </summary>
        public static PuzzleMove Apply(Puzzle p, PuzzleState s, int element, out PuzzleState next)
        {
            if (p is null) throw new ArgumentNullException(nameof(p));
            next = s ?? throw new ArgumentNullException(nameof(s));
            if (element < 0 || element >= p.Elements.Count || s.Count != p.Elements.Count || IsSolved(p, s)) return PuzzleMove.Refused;
            int[] v = s.Copy();
            switch (p.PuzzleKind)
            {
                case PuzzleKind.Sequence:
                {
                    int progress = s.Cursor;
                    if (p.Solution[progress] == element)
                    {
                        v[element]++;
                        next = new PuzzleState(v, progress + 1, s.Next);
                        return progress + 1 == p.Solution.Count ? PuzzleMove.Solved : PuzzleMove.Advanced;
                    }
                    // Erreur : tout repart ; l'élément joué compte s'il ouvre l'ordre (on ne punit pas deux fois le même geste).
                    Array.Clear(v, 0, v.Length);
                    int restart = p.Solution[0] == element ? 1 : 0;
                    if (restart == 1) v[element] = 1;
                    next = new PuzzleState(v, restart, s.Next);
                    return PuzzleMove.Wrong;
                }
                case PuzzleKind.Rotate:
                case PuzzleKind.Toggle:
                {
                    Turn(p, v, element);
                    foreach (int l in p.Elements[element].Links) Turn(p, v, l);
                    next = new PuzzleState(v, 0, s.Next);
                    if (IsSolved(p, next)) return PuzzleMove.Solved;
                    return p.PuzzleKind == PuzzleKind.Rotate ? PuzzleMove.Turned : PuzzleMove.Toggled;
                }
                default:   // Pairs
                {
                    if (v[element] == 1) return PuzzleMove.Refused;
                    int pending = s.Cursor;
                    if (pending < 0)
                    {
                        next = new PuzzleState(v, element, s.Next);
                        return PuzzleMove.Selected;
                    }
                    if (pending == element)
                    {
                        next = new PuzzleState(v, -1, s.Next);
                        return PuzzleMove.Deselected;
                    }
                    if (p.Elements[pending].Pair == p.Elements[element].Pair)
                    {
                        v[pending] = 1;
                        v[element] = 1;
                        next = new PuzzleState(v, -1, s.Next);
                        return IsSolved(p, next) ? PuzzleMove.Solved : PuzzleMove.Matched;
                    }
                    Array.Clear(v, 0, v.Length);
                    next = new PuzzleState(v, -1, s.Next);
                    return PuzzleMove.Mismatched;
                }
            }
        }

        private static void Turn(Puzzle p, int[] v, int i)
        {
            int faces = p.PuzzleKind == PuzzleKind.Toggle ? 2 : p.Elements[i].Faces;
            v[i] = (v[i] + 1) % faces;
        }

        /// <summary>Nombre d'états d'une énigme de pierres ou de plaques (produit des faces), ou null au-delà de <see cref="MaxStates"/>.</summary>
        public static int? StateCount(Puzzle p)
        {
            if (p is null) throw new ArgumentNullException(nameof(p));
            long count = 1;
            foreach (PuzzleElement e in p.Elements)
            {
                int faces = p.PuzzleKind == PuzzleKind.Toggle ? 2 : e.Faces;
                if (faces < 2) return null;
                count *= faces;
                if (count > MaxStates) return null;
            }
            return (int)count;
        }

        /// <summary>
        /// Coups de la plus courte solution depuis l'état de départ, ou null sans solution (ou énigme mal formée). Ordre : la longueur de
        /// l'ordre ; symboles : deux coups par paire ; pierres et plaques : parcours en largeur des états (au plus <see cref="MaxStates"/>).
        /// </summary>
        public static int? Shortest(Puzzle p)
        {
            if (p is null) throw new ArgumentNullException(nameof(p));
            int n = p.Elements.Count;
            if (n == 0) return null;
            switch (p.PuzzleKind)
            {
                case PuzzleKind.Sequence:
                    return p.Solution.Count > 0 && p.Solution.All(i => i >= 0 && i < n) ? p.Solution.Count : (int?)null;
                case PuzzleKind.Pairs:
                {
                    var groups = p.Elements.GroupBy(e => e.Pair).ToList();
                    return groups.All(g => g.Key >= 0 && g.Count() == 2) ? 2 * groups.Count : (int?)null;
                }
            }
            if (!(StateCount(p) is int states)) return null;
            if (p.Elements.Any(e => e.Links.Any(l => l < 0 || l >= n))) return null;
            int Encode(Func<int, int> value)
            {
                int code = 0;
                for (int i = n - 1; i >= 0; i--)
                {
                    int faces = p.PuzzleKind == PuzzleKind.Toggle ? 2 : p.Elements[i].Faces;
                    int x = value(i);
                    if (x < 0 || x >= faces) return -1;
                    code = code * faces + x;
                }
                return code;
            }
            PuzzleState start = Initial(p);
            int target = Encode(i => p.Elements[i].Target);
            int first = Encode(i => start[i]);
            if (target < 0 || first < 0) return null;
            var distance = new int[states];
            for (int i = 0; i < states; i++) distance[i] = -1;
            distance[first] = 0;
            var queue = new Queue<PuzzleState>();
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                PuzzleState s = queue.Dequeue();
                int here = Encode(i => s[i]);
                int at = distance[here];
                if (here == target) return at;
                for (int e = 0; e < n; e++)
                {
                    int[] v = s.Copy();
                    Turn(p, v, e);
                    foreach (int l in p.Elements[e].Links) Turn(p, v, l);
                    int code = Encode(i => v[i]);
                    if (distance[code] >= 0) continue;
                    distance[code] = at + 1;
                    queue.Enqueue(new PuzzleState(v, 0, 0));
                }
            }
            return null;
        }
    }
}
