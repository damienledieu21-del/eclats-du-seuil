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

        internal Impact AsLethal() => new Impact(Source, Target, Amount, Part, Habit, Guard, Critical, true, Behind, DirectionX, DirectionZ);
    }

    /// <summary>
    /// V3.27.0 : les coups d'un tick, tels que le moteur les relève (<see cref="CombatEngine.ImpactsLastTick"/> : auteur, cible, défense et critique de
    /// chacun), avec leur direction et leur poids pour l'affichage. Rien n'y revient.
    /// </summary>
    internal sealed class ImpactTracker
    {
        /// <summary>Coups gardés au plus jusqu'à la prochaine image ; au-delà, les plus anciens sont oubliés.</summary>
        public const int MaxPending = 64;

        private const int MaxAuthors = 256;

        private readonly List<Impact> _pending = new List<Impact>();
        private readonly List<string> _died = new List<string>();
        private readonly Dictionary<string, double> _usual = new Dictionary<string, double>(StringComparer.Ordinal);
        private CombatEngine? _seen;
        private long _seenTick;
        private bool _seenFinished;

        /// <summary>Repart de l'état courant du moteur : rien de ce qui a déjà eu lieu n'est rendu.</summary>
        public void Reset(CombatEngine engine)
        {
            Seen(engine);
            _usual.Clear();
            _died.Clear();
        }

        private void Seen(CombatEngine engine)
        {
            _seen = engine;
            _seenTick = engine.CurrentTick;
            _seenFinished = engine.IsFinished;
        }

        /// <summary><paramref name="id"/> est mort pendant ce tick.</summary>
        public void Died(string id) => _died.Add(id);

        /// <summary>Les coups du tick, une fois tous les combattants relevés ; un tick déjà lu ne l'est pas deux fois.</summary>
        public void Close(CombatEngine engine)
        {
            // Le dernier tick d'un combat n'avance pas CurrentTick (relecture indépendante de la PR #445) : c'est la fin du combat qui le distingue du
            // précédent, sinon le coup qui tue passerait pour déjà lu.
            bool again = ReferenceEquals(_seen, engine) && _seenTick == engine.CurrentTick && _seenFinished == engine.IsFinished;
            Seen(engine);
            if (!again && engine.ImpactsLastTick.Count > 0) Read(engine);
            _died.Clear();
        }

        private void Read(CombatEngine engine)
        {
            int first = _pending.Count;
            IReadOnlyList<ImpactNote> notes = engine.ImpactsLastTick;
            for (int i = 0; i < notes.Count; i++) Add(engine, notes[i]);
            foreach (string dead in _died)
                for (int i = _pending.Count - 1; i >= first; i--)
                    if (_pending[i].Target == dead)
                    {
                        _pending[i] = _pending[i].AsLethal();
                        break;
                    }
            if (_pending.Count > MaxPending) _pending.RemoveRange(0, _pending.Count - MaxPending);
        }

        private void Add(CombatEngine engine, in ImpactNote note)
        {
            if (!engine.HasCombatant(note.Target)) return;
            CombatantView view = engine.View(note.Target);
            double x = 0, z = 0;
            bool behind = false;
            if (view.Position is GroundVector at && engine.HasCombatant(note.Source) && engine.View(note.Source).Position is GroundVector from)
            {
                long dx = at.X.Raw - from.X.Raw, dz = at.Z.Raw - from.Z.Raw;
                double length = Math.Sqrt((double)dx * dx + (double)dz * dz);
                if (length > 0)
                {
                    x = dx / length;
                    z = dz / length;
                }
                if (note.Defense == ImpactDefense.None && view.Facing is GroundVector f && (f.X.Raw != 0 || f.Z.Raw != 0))
                    behind = !Angles.WithinArc(f.X.Raw, f.Z.Raw, -dx, -dz, engine.Setup.Combat.GuardArcDegrees);
            }
            ImpactGuard guard = note.Defense == ImpactDefense.Parry ? ImpactGuard.Parried : note.Defense == ImpactDefense.Guard ? ImpactGuard.Blocked
                : note.Defense == ImpactDefense.GuardBroken ? ImpactGuard.Broken : ImpactGuard.None;
            double part = view.MaxHealth is long max && max > 0 ? Math.Min(1, note.Amount / (double)max) : 0;
            _pending.Add(new Impact(note.Source, note.Target, note.Amount, part, Habit(note.Source, note.Amount, guard, note.Critical), guard, note.Critical, false, behind, x, z));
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
