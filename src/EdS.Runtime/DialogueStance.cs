using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Domain.Space;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.27.1 (essai joué du 29 décembre 2026 : le héros et le prévôt l'un dans l'autre, à qui parle de tout près) : pendant un dialogue, le corps
    /// <b>montré</b> du héros recule d'un pas pour se tenir à <see cref="Apart"/> m de la personne, tourné vers elle, puis revient en douceur à sa vraie place.
    /// Le moteur ne sait rien de ce pas : ni les distances, ni la sauvegarde, ni la marche ne changent. Il recule d'abord droit derrière lui, sinon de côté ;
    /// jamais dans un obstacle, un étal ni quelqu'un ; sans place, il reste où il est. Sans Unity.
    /// </summary>
    public sealed class DialogueStance
    {
        /// <summary>Écart voulu (m) entre les deux corps, et le plus petit écart qui vaut encore le pas quand la place manque.</summary>
        public const double Apart = 1.2, Least = 0.8;

        /// <summary>Allure (m/s) du pas en arrière, et du retour.</summary>
        public const double Pace = 1.5, ReturnPace = 3.0;

        /// <summary>Marge (m) gardée devant un obstacle ou un étal, et entre deux personnes.</summary>
        public const double Clearance = 0.4, Elbow = 0.7;

        /// <summary>Directions essayées (degrés, autour de « droit derrière lui »), de la plus naturelle à la moins naturelle.</summary>
        private static readonly double[] Turns = { 0, 25, -25, 50, -50, 75, -75, 100, -100, 130, -130 };

        private string? _with;
        private double _goalX, _goalZ, _dx, _dz;

        /// <summary>Le héros est montré ailleurs qu'à sa vraie place, ou y revient.</summary>
        public bool Shifted => _dx != 0 || _dz != 0;

        /// <summary>Un dialogue tient la pose : le héros regarde la personne.</summary>
        public bool Talking => _with != null;

        /// <summary>Décalage (m) du corps montré.</summary>
        public double X => _dx;

        public double Z => _dz;

        /// <summary>
        /// Une image : <paramref name="with"/> : à qui il parle (null : personne) ; il est en (<paramref name="x"/>, <paramref name="z"/>), tourné vers
        /// <paramref name="yaw"/> ; elle est en (<paramref name="px"/>, <paramref name="pz"/>). <paramref name="free"/> : peut-on se tenir là ? Demandé une seule
        /// fois par dialogue. <paramref name="settle"/> : tout de suite, sans marche (porte passée, mise en scène).
        /// </summary>
        public void Update(string? with, double x, double z, double yaw, double px, double pz, Func<double, double, bool> free, double seconds, bool settle = false)
        {
            if (with != _with)
            {
                _with = with;
                _goalX = _goalZ = 0;
                if (with != null)
                {
                    (double sx, double sz) = Spot(x, z, yaw, px, pz, free);
                    _goalX = sx - x;
                    _goalZ = sz - z;
                }
            }
            double gx = _goalX - _dx, gz = _goalZ - _dz, left = Math.Sqrt(gx * gx + gz * gz);
            double step = Math.Max(0, seconds) * (_with != null ? Pace : ReturnPace);
            if (settle || left <= step || double.IsNaN(left))
            {
                _dx = _goalX;
                _dz = _goalZ;
                return;
            }
            _dx += gx / left * step;
            _dz += gz / left * step;
        }

        /// <summary>Autre zone, autre partie, mise en scène : le corps est à sa vraie place, sans marche.</summary>
        public void Reset()
        {
            _with = null;
            _goalX = _goalZ = _dx = _dz = 0;
        }

        /// <summary>Où se tenir pour parler à qui est en (<paramref name="px"/>, <paramref name="pz"/>) : sa propre place s'il en est assez loin, ou si rien n'est libre.</summary>
        public static (double X, double Z) Spot(double x, double z, double yaw, double px, double pz, Func<double, double, bool> free)
        {
            if (free is null) throw new ArgumentNullException(nameof(free));
            double dx = x - px, dz = z - pz, d = Math.Sqrt(dx * dx + dz * dz);
            if (!(d < Apart - 0.02)) return (x, z);   // assez loin (ou place inconnue)
            // Tout à fait l'un sur l'autre : il recule à l'opposé de son regard.
            double back = d > 0.05 ? Math.Atan2(dx, dz) : yaw * Math.PI / 180 + Math.PI;
            for (double apart = Apart; apart >= Math.Max(Least, d + 0.1) - 1e-9; apart -= 0.2)
                foreach (double turn in Turns)
                {
                    double a = back + turn * Math.PI / 180, sx = px + Math.Sin(a) * apart, sz = pz + Math.Cos(a) * apart;
                    if (Clear(x, z, sx, sz, free)) return (sx, sz);
                }
            return (x, z);
        }

        /// <summary>Le pas jusqu'à la place est-il libre ? Le départ ne compte pas : le héros y est déjà.</summary>
        private static bool Clear(double x, double z, double sx, double sz, Func<double, double, bool> free)
        {
            for (int i = 4; i >= 2; i--)
                if (!free(x + (sx - x) * i / 4, z + (sz - z) * i / 4)) return false;
            return true;
        }

        /// <summary>
        /// Ce qui est libre autour de (<paramref name="x"/>, <paramref name="z"/>) : dans l'aire de <paramref name="map"/>, hors de tout obstacle (eau comprise) et de
        /// tout étal, à un coude des autres personnes <paramref name="people"/>. Seuls les obstacles à deux pas sont relus.
        /// </summary>
        public static Func<double, double, bool> FreeAround(AdventureMap map, double x, double z, IEnumerable<(double X, double Z)> people)
        {
            if (map is null) throw new ArgumentNullException(nameof(map));
            const double reach = 2 * Apart + Clearance;
            var near = new List<(double X, double Z)[]>();
            foreach (SpaceObstacle o in map.Obstacles)
            {
                (double X, double Z)[] points = o.Points.Select(p => (p.X.Raw / 10000.0, p.Z.Raw / 10000.0)).ToArray();
                if (points.Min(p => p.X) - reach < x && points.Max(p => p.X) + reach > x && points.Min(p => p.Z) - reach < z && points.Max(p => p.Z) + reach > z) near.Add(points);
            }
            List<(double X, double Z)> others = (people ?? Array.Empty<(double X, double Z)>()).ToList();
            return (sx, sz) =>
            {
                if (sx < map.MinX + Clearance || sx > map.MaxX - Clearance || sz < map.MinZ + Clearance || sz > map.MaxZ - Clearance) return false;
                if (map.Stalls.Covers(sx, sz, Clearance)) return false;
                foreach ((double X, double Z)[] o in near)
                    if (Within(o, sx, sz, Clearance)) return false;
                foreach ((double ox, double oz) in others)
                    if ((ox - sx) * (ox - sx) + (oz - sz) * (oz - sz) < Elbow * Elbow) return false;
                return true;
            };
        }

        /// <summary>Le point est dans le polygone convexe, ou à moins de <paramref name="margin"/> m d'un de ses côtés.</summary>
        private static bool Within((double X, double Z)[] points, double x, double z, double margin)
        {
            if (AdventureMap.Inside(points, x, z)) return true;
            for (int i = 0; i < points.Length; i++)
            {
                (double ax, double az) = points[i];
                (double bx, double bz) = points[(i + 1) % points.Length];
                double ex = bx - ax, ez = bz - az, length2 = ex * ex + ez * ez;
                double t = length2 < 1e-12 ? 0 : Math.Max(0, Math.Min(1, ((x - ax) * ex + (z - az) * ez) / length2));
                double dx = ax + ex * t - x, dz = az + ez * t - z;
                if (dx * dx + dz * dz < margin * margin) return true;
            }
            return false;
        }
    }
}
