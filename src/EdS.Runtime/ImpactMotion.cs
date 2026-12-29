using System;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.27.0 : la micro-pause d'un corps. Figée, son animation prend du retard ; elle le rattrape ensuite un peu plus vite, sans saut, et finit
    /// à l'heure. Deux coups qui se suivent ne s'additionnent pas (la pause la plus longue l'emporte) et une réserve qui se remplit lentement borne
    /// le tout : au plus 240 ms figées dans une seconde, quel que soit le nombre de coups.
    /// </summary>
    public sealed class AnimationHold
    {
        /// <summary>Réserve pleine (s) : la plus longue pause possible.</summary>
        public const double Room = 0.12;

        private double _left, _debt, _room = Room, _at = double.NegativeInfinity;

        /// <summary>Encore une pause ou un retard à rendre.</summary>
        public bool Active => _left > 0 || _debt > 0;

        /// <summary>
        /// Un coup à l'instant <paramref name="now"/> demande <paramref name="seconds"/> de pause ; rend ce qui est ajouté.
        /// <paramref name="refill"/> : secondes de réserve rendues par seconde.
        /// </summary>
        public double Strike(double seconds, double refill, double now)
        {
            if (now > _at) _room = double.IsNegativeInfinity(_at) ? Room : Math.Min(Room, _room + (now - _at) * Math.Max(0, Math.Min(Room, refill)));
            _at = Math.Max(_at, now);
            double added = Math.Min(_room, seconds - _left);
            if (!(added > 0)) return 0;
            _left += added;
            _room -= added;
            return added;
        }

        /// <summary>
        /// Avance de <paramref name="deltaTime"/> et rend l'allure de l'animation pour cette image : 0 figée, 1 normale, au plus
        /// 1 + <paramref name="catchUp"/> quand elle rattrape. Exact quelle que soit la cadence d'images.
        /// </summary>
        public double Advance(double deltaTime, double catchUp)
        {
            if (!(deltaTime > 0) || !Active) return 1;
            double held = Math.Min(_left, deltaTime), run = deltaTime - held;
            _left = held >= _left ? 0 : _left - held;
            _debt += held;
            double extra = Math.Min(_debt, run * Math.Max(0.05, catchUp));
            _debt = extra >= _debt ? 0 : _debt - extra;
            return (run + extra) / deltaTime;
        }

        /// <summary>Le corps a changé (autre combat, corps refait) : plus rien à rendre.</summary>
        public void Clear()
        {
            _left = _debt = 0;
            _room = Room;
            _at = double.NegativeInfinity;
        }
    }

    /// <summary>
    /// V3.27.0 : pas plus de trois éclairs par seconde à l'écran, tous coups confondus. Des éclairs du même instant (une onde qui touche trois
    /// bêtes) n'en font qu'un.
    /// </summary>
    public sealed class FlashGate
    {
        public const int PerSecond = 3;

        /// <summary>Corps éclairés au plus au même instant, et durée de cet instant (s).</summary>
        public const int Together = 3;
        public const double Instant = 0.04;

        private readonly double[] _last = { double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity };
        private int _next, _together;

        /// <summary>
        /// Un éclair peut-il partir ? <paramref name="vital"/> faux (un coup ordinaire) : seulement s'il en reste un pour ce qui doit se voir
        /// (parade parfaite, garde brisée, critique, coup de grâce).
        /// </summary>
        public bool Ask(double now, bool vital = true)
        {
            double latest = _last[(_next + PerSecond - 1) % PerSecond];
            if (now >= latest && now - latest <= Instant) return ++_together <= Together;
            if (now - _last[_next] < 1 || (!vital && now - _last[(_next + 1) % PerSecond] < 1)) return false;
            _last[_next] = now;
            _next = (_next + 1) % PerSecond;
            _together = 1;
            return true;
        }
    }

    /// <summary>
    /// V3.27.0 : la caméra poussée dans le sens du coup, puis ramenée avec un seul petit rebond (jamais un tremblement au hasard), et le champ qui
    /// se resserre un instant. Un coup plus faible que ce qui reste du précédent ne le coupe pas.
    /// </summary>
    public sealed class CameraKick
    {
        /// <summary>Écart le plus grand (m) et resserrement le plus fort (degrés).</summary>
        public const double MaxMetres = 0.2, MaxDegrees = 6;

        private const double Rise = 0.035, FovSeconds = 0.3;
        private double _x, _z, _size, _age = double.MaxValue, _seconds, _fov, _fovAge = double.MaxValue;

        /// <summary>Pousse de <paramref name="metres"/> dans la direction du sol (<paramref name="x"/>, <paramref name="z"/>) pendant <paramref name="seconds"/>.</summary>
        public void Push(double x, double z, double metres, double seconds)
        {
            double length = Math.Sqrt(x * x + z * z);
            metres = Math.Min(MaxMetres, metres);
            if (!(metres > 0) || !(length > 0) || !(seconds > 0) || metres < _size * Math.Abs(Shape(_age, _seconds))) return;
            _x = x / length;
            _z = z / length;
            _size = metres;
            _seconds = seconds;
            _age = 0;
        }

        public void Tighten(double degrees)
        {
            degrees = Math.Min(MaxDegrees, degrees);
            if (!(degrees > 0) || degrees < _fov * Squeeze(_fovAge)) return;
            _fov = degrees;
            _fovAge = 0;
        }

        public void Advance(double deltaTime)
        {
            if (!(deltaTime > 0)) return;
            if (_age < _seconds) _age += deltaTime;
            if (_fovAge < FovSeconds) _fovAge += deltaTime;
        }

        /// <summary>Écart de la caméra dans le monde (m), au sol.</summary>
        public (double X, double Z) Offset()
        {
            double k = _size * Shape(_age, _seconds);
            return (_x * k, _z * k);
        }

        /// <summary>Degrés à retirer au champ de la caméra.</summary>
        public double Fov() => _fov * Squeeze(_fovAge);

        private static double Shape(double age, double seconds)
        {
            if (!(age < seconds)) return 0;
            if (age < Rise) return ImpactRules.Smooth(age / Rise);
            double x = (age - Rise) / Math.Max(1e-6, seconds - Rise);
            return (1 - x) * (1 - x) * Math.Cos(x * Math.PI * 1.5);
        }

        private static double Squeeze(double age) =>
            !(age < FovSeconds) ? 0 : age < 0.04 ? ImpactRules.Smooth(age / 0.04) : 1 - ImpactRules.Smooth((age - 0.04) / (FovSeconds - 0.04));
    }

    /// <summary>
    /// V3.27.0 : les quatre bords de l'écran (<see cref="ImpactRules.Edges"/>). Un bord ne se rallume pas plus de trois fois par seconde : touché de
    /// nouveau plus tôt, il reste où il en est au lieu de clignoter. Les quatre ensemble non plus : des bêtes tout autour du héros ne font pas tourner
    /// un clignotant (relecture indépendante de la PR #445).
    /// </summary>
    public sealed class HurtEdges
    {
        public const int Count = 4;
        private readonly FlashGate _gate = new FlashGate();
        private readonly double[] _peak = new double[Count], _age = { 9, 9, 9, 9 }, _raised = { double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity };
        private double _seconds = 0.45, _asked = double.NegativeInfinity;
        private bool _granted;

        /// <summary>Un coup vu par le héros : force de chaque bord (devant, droite, derrière, gauche) fois <paramref name="power"/>.</summary>
        public void Hit((double Front, double Right, double Back, double Left) sides, double power, double seconds, double now)
        {
            if (!(power > 0) || !(seconds > 0)) return;
            _seconds = seconds;
            Raise(0, sides.Front * power, now);
            Raise(1, sides.Right * power, now);
            Raise(2, sides.Back * power, now);
            Raise(3, sides.Left * power, now);
        }

        private void Raise(int side, double level, double now)
        {
            double shown = this[side];
            if (level <= shown) return;
            if (now - _raised[side] < 1.0 / FlashGate.PerSecond)
            {
                _peak[side] = shown;
                _age[side] = 0;
                return;
            }
            if (_asked != now)
            {
                _asked = now;
                _granted = _gate.Ask(now);   // un coup qui allume deux bords ne compte qu'une fois
            }
            if (!_granted) return;
            _raised[side] = now;
            _peak[side] = Math.Min(1, level);
            _age[side] = 0;
        }

        public void Advance(double deltaTime)
        {
            if (!(deltaTime > 0)) return;
            for (int i = 0; i < Count; i++) _age[i] += deltaTime;
        }

        public void Clear()
        {
            for (int i = 0; i < Count; i++) _peak[i] = 0;
        }

        /// <summary>Opacité du bord <paramref name="side"/> à cette image.</summary>
        public double this[int side] => _age[side] >= _seconds ? 0 : _peak[side] * (1 - ImpactRules.Smooth(_age[side] / _seconds));
    }

    /// <summary>
    /// V3.27.0 : variante et hauteur d'un bruitage, jamais les mêmes deux fois de suite, même quand il n'a qu'un seul enregistrement. Suite propre à
    /// l'affichage, sans lien avec le tirage du moteur.
    /// </summary>
    public sealed class SoundPicker
    {
        /// <summary>Hauteurs possibles : neuf pas de 1,5 % autour de la sienne.</summary>
        public const int Steps = 9;
        public const double Step = 0.015;

        private readonly int[] _variant, _pitch;
        private uint _state;

        public SoundPicker(int sounds, uint seed)
        {
            _variant = new int[sounds];
            _pitch = new int[sounds];
            _state = seed | 1;
            for (int i = 0; i < sounds; i++)
            {
                _variant[i] = i;
                _pitch[i] = (int)(Next() % Steps);
            }
        }

        public (int Variant, double Pitch) Pick(int sound, int variants)
        {
            int last = variants > 0 ? ((_variant[sound] % variants) + variants) % variants : 0;
            int variant = variants > 1 ? (last + 1 + (int)(Next() % (uint)(variants - 1))) % variants : 0;
            _variant[sound] = variant;
            _pitch[sound] = (_pitch[sound] + 1 + (int)(Next() % (Steps - 1))) % Steps;
            return (variant, 1 + (_pitch[sound] - Steps / 2) * Step);
        }

        private uint Next()
        {
            _state ^= _state << 13;
            _state ^= _state >> 17;
            _state ^= _state << 5;
            return _state;
        }
    }

    /// <summary>
    /// V3.27.0 : la traînée d'une arme : les dernières places de sa garde et de sa pointe, reliées par une courbe (à 25 images par seconde, un coup
    /// n'en compte que cinq ou six : sans elle, on verrait des facettes). Tout est écrit dans des tableaux faits une fois.
    /// </summary>
    public sealed class TrailRibbon
    {
        public const int Samples = 12, Cuts = 4;

        /// <summary>Points au plus : deux par section.</summary>
        public const int MaxVertices = ((Samples - 1) * Cuts + 1) * 2;

        private readonly double[] _points = new double[Samples * 6], _times = new double[Samples];
        private int _count, _head;

        public void Clear() => _count = 0;

        /// <summary>Une place de la garde (<paramref name="ax"/>…) et de la pointe (<paramref name="bx"/>…) à l'instant <paramref name="time"/>.</summary>
        public void Add(double time, double ax, double ay, double az, double bx, double by, double bz)
        {
            _head = (_head + 1) % Samples;
            int o = _head * 6;
            _points[o] = ax;
            _points[o + 1] = ay;
            _points[o + 2] = az;
            _points[o + 3] = bx;
            _points[o + 4] = by;
            _points[o + 5] = bz;
            _times[_head] = time;
            if (_count < Samples) _count++;
        }

        /// <summary>
        /// Écrit le ruban de l'instant <paramref name="now"/> : trois nombres par point dans <paramref name="positions"/>, une opacité par point dans
        /// <paramref name="alpha"/> (pleine à la lame, nulle à l'âge <paramref name="life"/>) ; rend le nombre de points (0 : rien à montrer).
        /// </summary>
        public int Build(double now, double life, float[] positions, float[] alpha)
        {
            int live = 0;
            while (live < _count && now - _times[Slot(live)] < life) live++;
            if (live < 2) return 0;
            int v = 0;
            for (int s = 0; s < live - 1; s++)
                for (int c = 0; c < Cuts || (s == live - 2 && c == Cuts); c++)
                {
                    double t = c / (double)Cuts;
                    int p0 = Slot(Math.Max(0, s - 1)), p1 = Slot(s), p2 = Slot(s + 1), p3 = Slot(Math.Min(live - 1, s + 2));
                    double age = now - (_times[p1] + (_times[p2] - _times[p1]) * t);
                    float a = (float)Math.Max(0, Math.Min(1, 1 - age / life));
                    for (int end = 0; end < 2; end++, v++)
                    {
                        for (int axis = 0; axis < 3; axis++)
                        {
                            int k = end * 3 + axis;
                            positions[v * 3 + axis] = (float)Curve(_points[p0 * 6 + k], _points[p1 * 6 + k], _points[p2 * 6 + k], _points[p3 * 6 + k], t);
                        }
                        alpha[v] = a;
                    }
                }
            return v;
        }

        /// <summary>Case de la place de rang <paramref name="back"/> en remontant le temps (0 : la dernière).</summary>
        private int Slot(int back) => ((_head - back) % Samples + Samples) % Samples;

        private static double Curve(double a, double b, double c, double d, double t) =>
            0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t);
    }
}
