using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Stalls;

namespace EdS.Runtime
{
    /// <summary>
    /// Essai du 28 décembre 2026 (« une fougère plantée dans l'étal de la forge ») : l'emprise au sol des étals d'artisan, bâche et décor posé à côté
    /// compris. Les étals ne sont pas des obstacles (le joueur passe) : le semis des plantes ne les connaissait pas. Immuable, affichage seulement.
    /// </summary>
    public sealed class StallGround
    {
        /// <summary>Marge (m) des plantes semées : une fougère s'étale jusqu'à 1,4 m autour de son pied.</summary>
        public const double PlantMargin = 1.6;

        public static readonly StallGround None = new StallGround(Array.Empty<ArtisanStall>());

        private readonly List<Foot> _feet;

        public StallGround(IEnumerable<ArtisanStall> stalls)
        {
            if (stalls is null) throw new ArgumentNullException(nameof(stalls));
            _feet = stalls.Select(s => new Foot(s)).ToList();
        }

        public int Count => _feet.Count;

        /// <summary>Le point est-il dans l'emprise d'un étal, à <paramref name="margin"/> m près ?</summary>
        public bool Covers(double x, double z, double margin)
        {
            foreach (Foot f in _feet)
                if (f.Covers(x, z, margin)) return true;
            return false;
        }

        /// <summary>Un étal : son milieu, son avant, et sa boîte dans son repère (à droite, vers les clients).</summary>
        private readonly struct Foot
        {
            private readonly double _x, _z, _fx, _fz, _left, _right, _back, _front;

            public Foot(ArtisanStall s)
            {
                _x = s.At.X.Raw / 10000.0;
                _z = s.At.Z.Raw / 10000.0;
                double fx = s.Facing.X.Raw / 10000.0, fz = s.Facing.Z.Raw / 10000.0, length = Math.Max(1e-6, Math.Sqrt(fx * fx + fz * fz));
                _fx = fx / length;
                _fz = fz / length;
                _left = -StallBuild.HalfLength;
                _right = StallBuild.HalfLength;
                _back = -StallBuild.EaveZ;
                _front = StallBuild.EaveZ;
                foreach (StallPiece p in StallLooks.Props(s.Profession, false).Concat(StallLooks.Props(s.Profession, true)))
                {
                    _left = Math.Min(_left, p.X - p.Width / 2);
                    _right = Math.Max(_right, p.X + p.Width / 2);
                    _back = Math.Min(_back, p.Z - p.Width / 2);
                    _front = Math.Max(_front, p.Z + p.Width / 2);
                }
            }

            public bool Covers(double x, double z, double margin)
            {
                double dx = x - _x, dz = z - _z, right = dx * _fz - dz * _fx, front = dx * _fx + dz * _fz;   // même repère que StallClients.World
                return right >= _left - margin && right <= _right + margin && front >= _back - margin && front <= _front + margin;
            }
        }
    }
}
