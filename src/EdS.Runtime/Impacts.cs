using System;
using System.Collections.Generic;
using EdS.Domain.Space;
using EdS.Simulation.Engine;

namespace EdS.Runtime
{
    /// <summary>V3.27.0 : ce que la cible a opposé au coup.</summary>
    public enum ImpactGuard
    {
        /// <summary>Rien : le coup passe.</summary>
        None = 0,
        Blocked = 1,
        Parried = 2,

        /// <summary>La garde a cédé sous ce coup.</summary>
        Broken = 3,
    }

    /// <summary>
    /// V3.27.0 (« les coups qui font mal ») : un coup porté, tel que l'affichage le montre : qui, sur qui, d'où il vient et ce qu'il a fait. Lu
    /// dans le moteur après chaque tick (<see cref="ImpactTracker"/>) ; rien n'y revient. Les dégâts qui durent (saignement, brûlure) n'en sont
    /// pas : personne ne frappe.
    /// </summary>
    public readonly struct Impact
    {
        public Impact(string source, string target, long amount, double part, double habit, ImpactGuard guard, bool critical, bool lethal, bool behind,
            double directionX, double directionZ)
        {
            Source = source;
            Target = target;
            Amount = amount;
            Part = part;
            Habit = habit;
            Guard = guard;
            Critical = critical;
            Lethal = lethal;
            Behind = behind;
            DirectionX = directionX;
            DirectionZ = directionZ;
        }

        public string Source { get; }
        public string Target { get; }

        /// <summary>Dégâts du coup, boucliers compris.</summary>
        public long Amount { get; }

        /// <summary>Part de la vie entière de la cible (0 à 1) ; 0 pour une cible sans vie comptée (mannequin).</summary>
        public double Part { get; }

        /// <summary>Le coup comparé à ceux que son auteur porte d'habitude (1 : comme d'habitude, ou premier coup).</summary>
        public double Habit { get; }
        public ImpactGuard Guard { get; }
        public bool Critical { get; }

        /// <summary>Le coup qui tue.</summary>
        public bool Lethal { get; }

        /// <summary>Venu de derrière l'arc de garde de la cible : la règle du moteur (« de dos », la garde n'y peut rien).</summary>
        public bool Behind { get; }

        /// <summary>Direction du coup au sol, de l'auteur vers la cible (longueur 1) ; (0, 0) quand les places ne sont pas connues.</summary>
        public double DirectionX { get; }
        public double DirectionZ { get; }

        internal Impact AsCritical() => new Impact(Source, Target, Amount, Part, Habit, Guard, true, Lethal, Behind, DirectionX, DirectionZ);

        internal Impact AsLethal() => new Impact(Source, Target, Amount, Part, Habit, Guard, Critical, true, Behind, DirectionX, DirectionZ);
    }

    /// <summary>
    /// V3.27.0 : les coups d'un tick, relevés dans le moteur sans rien y changer : <see cref="CombatEngine.DealtLastTick"/> dit qui a blessé qui,
    /// les compteurs disent ce qui a été gardé, paré ou critique. Les coups directs d'un tick sont comptés avant les dégâts qui durent (phases
    /// « Resolution » puis « Periodic ») : les <c>Hits</c> premiers relevés d'un auteur sont donc ses coups. Quand un même auteur touche plusieurs
    /// cibles au même tick, le critique est donné à ses plus gros coups : le moteur en garde le nombre, pas la cible.
    /// </summary>
    internal sealed class ImpactTracker
    {
        /// <summary>Coups gardés au plus jusqu'à la prochaine image ; au-delà, les plus anciens sont oubliés.</summary>
        public const int MaxPending = 64;

        private const int MaxAuthors = 256;

        private sealed class Change
        {
            public int Index;
            public long Hits, Criticals, Blocks, Parries, Breaks;
            public bool Died;
        }

        private readonly List<Impact> _pending = new List<Impact>();
        private readonly Dictionary<string, Change> _changes = new Dictionary<string, Change>(StringComparer.Ordinal);
        private readonly Stack<Change> _free = new Stack<Change>();
        private readonly Dictionary<string, double> _usual = new Dictionary<string, double>(StringComparer.Ordinal);
        private CombatEngine? _seen;
        private long _seenTick;
        private bool _seenFinished;

        /// <summary>Repart du tick courant du moteur : rien de ce qui a déjà eu lieu n'est rendu.</summary>
        public void Reset()
        {
            _seen = null;
            _usual.Clear();
            Release();
        }

        private void Release()
        {
            foreach (Change change in _changes.Values) _free.Push(change);
            _changes.Clear();
        }

        /// <summary>Ce qui a bougé pour le combattant de rang <paramref name="index"/> pendant ce tick.</summary>
        public void Note(int index, string id, CombatantCounters before, CombatantCounters after, bool died)
        {
            if (after.Hits == before.Hits && after.Blocks == before.Blocks && after.PerfectParries == before.PerfectParries
                && after.GuardBreaks == before.GuardBreaks && !died) return;
            Change change = _free.Count > 0 ? _free.Pop() : new Change();
            change.Index = index;
            change.Hits = after.Hits - before.Hits;
            change.Criticals = after.CriticalHits - before.CriticalHits;
            change.Blocks = after.Blocks - before.Blocks;
            change.Parries = after.PerfectParries - before.PerfectParries;
            change.Breaks = after.GuardBreaks - before.GuardBreaks;
            change.Died = died;
            _changes[id] = change;
        }

        /// <summary>Les coups du tick, une fois tous les combattants relevés ; un tick déjà lu ne l'est pas deux fois.</summary>
        public void Close(CombatEngine engine)
        {
            // Le dernier tick d'un combat n'avance pas CurrentTick (relecture indépendante de la PR #445) : c'est la fin du combat qui le distingue du
            // précédent, sinon le coup qui tue passerait pour déjà lu.
            bool again = ReferenceEquals(_seen, engine) && _seenTick == engine.CurrentTick && _seenFinished == engine.IsFinished;
            _seen = engine;
            _seenTick = engine.CurrentTick;
            _seenFinished = engine.IsFinished;
            if (_changes.Count == 0) return;
            if (!again) Read(engine);
            Release();
        }

        private void Read(CombatEngine engine)
        {
            int first = _pending.Count;
            foreach (DealtDamage dealt in engine.DealtLastTick)
            {
                if (!_changes.TryGetValue(dealt.Source, out Change? source) || source.Hits <= 0) continue;   // un dégât qui dure
                source.Hits--;
                Add(engine, dealt.Source, source, dealt.Target, dealt.Amount);
            }
            // Un coup gardé ou paré jusqu'à ne plus blesser n'est pas dans le relevé des dégâts.
            foreach (KeyValuePair<string, Change> held in _changes)
            {
                Change change = held.Value;
                while (change.Parries > 0 || change.Blocks > 0)
                {
                    string? striker = Striker(engine, held.Key, change);
                    if (striker is null) break;
                    Change by = _changes[striker];
                    by.Hits--;
                    if (!Add(engine, striker, by, held.Key, 0)) break;
                }
            }
            foreach (KeyValuePair<string, Change> pair in _changes)
            {
                for (long i = 0; i < pair.Value.Criticals && MarkCritical(first, pair.Key); i++) { }
                if (!pair.Value.Died) continue;
                for (int i = _pending.Count - 1; i >= first; i--)
                    if (_pending[i].Target == pair.Key)
                    {
                        _pending[i] = _pending[i].AsLethal();
                        break;
                    }
            }
            if (_pending.Count > MaxPending) _pending.RemoveRange(0, _pending.Count - MaxPending);
        }

        /// <summary>Ajoute un coup ; faux s'il n'a rien consommé de la défense de la cible (il vient de derrière).</summary>
        private bool Add(CombatEngine engine, string sourceId, Change source, string targetId, long amount)
        {
            if (!engine.HasCombatant(targetId)) return false;
            _changes.TryGetValue(targetId, out Change? struck);
            CombatantView view = engine.View(targetId);
            double x = 0, z = 0;
            bool behind = false;
            if (view.Position is GroundVector at)
            {
                CombatantPlace from = engine.PlaceAt(source.Index);
                if (from.HasBody)
                {
                    long dx = at.X.Raw - from.X, dz = at.Z.Raw - from.Z;
                    double length = Math.Sqrt((double)dx * dx + (double)dz * dz);
                    if (length > 0)
                    {
                        x = dx / length;
                        z = dz / length;
                    }
                    if (view.Facing is GroundVector f && (f.X.Raw != 0 || f.Z.Raw != 0))
                        behind = !Angles.WithinArc(f.X.Raw, f.Z.Raw, -dx, -dz, engine.Setup.Combat.GuardArcDegrees);
                }
            }
            ImpactGuard guard = ImpactGuard.None;
            if (struck != null && !behind)
            {
                if (struck.Parries > 0)
                {
                    struck.Parries--;
                    guard = ImpactGuard.Parried;
                }
                else if (struck.Blocks > 0)
                {
                    struck.Blocks--;
                    guard = ImpactGuard.Blocked;
                }
                else if (struck.Breaks > 0)
                {
                    struck.Breaks--;
                    guard = ImpactGuard.Broken;
                }
            }
            double part = view.MaxHealth is long max && max > 0 ? Math.Min(1, amount / (double)max) : 0;
            _pending.Add(new Impact(sourceId, targetId, amount, part, Habit(sourceId, amount, guard, source.Criticals > 0), guard, false, false, behind, x, z));
            return guard != ImpactGuard.None;
        }

        /// <summary>
        /// Rapport du coup à la moyenne de ceux de son auteur, puis moyenne mise à jour (un cinquième du nouveau) ; un coup amoindri par une
        /// garde ou grossi par un critique ne la change pas.
        /// </summary>
        private double Habit(string source, long amount, ImpactGuard guard, bool critical)
        {
            if (amount <= 0) return 1;
            bool known = _usual.TryGetValue(source, out double usual);
            double ratio = known && usual > 0 ? amount / usual : 1;
            if (guard == ImpactGuard.Blocked || guard == ImpactGuard.Parried || critical) return ratio;
            if (!known && _usual.Count >= MaxAuthors) _usual.Clear();
            _usual[source] = known ? usual * 0.8 + amount * 0.2 : amount;
            return ratio;
        }

        /// <summary>L'auteur le plus proche d'un coup encore sans cible relevée, d'une autre équipe ; null s'il n'y en a pas.</summary>
        private string? Striker(CombatEngine engine, string target, Change struck)
        {
            CombatantPlace to = engine.PlaceAt(struck.Index);
            string? best = null;
            double nearest = double.MaxValue;
            foreach (KeyValuePair<string, Change> pair in _changes)
            {
                if (pair.Value.Hits <= 0 || pair.Key == target) continue;
                CombatantPlace from = engine.PlaceAt(pair.Value.Index);
                if (from.Team == to.Team) continue;
                double dx = from.X - to.X, dz = from.Z - to.Z, d = dx * dx + dz * dz;
                if (d >= nearest) continue;
                nearest = d;
                best = pair.Key;
            }
            return best;
        }

        private bool MarkCritical(int first, string source)
        {
            int best = -1;
            for (int i = first; i < _pending.Count; i++)
                if (_pending[i].Source == source && !_pending[i].Critical && (best < 0 || _pending[i].Amount > _pending[best].Amount)) best = i;
            if (best < 0) return false;
            _pending[best] = _pending[best].AsCritical();
            return true;
        }

        /// <summary>Verse les coups relevés depuis le dernier appel dans <paramref name="into"/> (vidée d'abord), dans l'ordre.</summary>
        public void Drain(List<Impact> into)
        {
            into.Clear();
            if (_pending.Count == 0) return;
            into.AddRange(_pending);
            _pending.Clear();
        }
    }
}
