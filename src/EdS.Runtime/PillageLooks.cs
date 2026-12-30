using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Zones;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.29.0 (campagne des Vallons, défaut relevé sur les photos du jeu : « deux œufs gris foncé flottent au-dessus des charrettes du hameau ») : ce qui
    /// reste d'un lieu pillé quand une attaque a été manquée. La fumée de la V2.5 était faite de sphères pleines de Unity, étirées (1,2 à 2,3 m sur 3,5 m)
    /// et grises, qui montaient lentement : de loin, des œufs qui flottent. Les débris étaient des cubes bruns. À leur place : un foyer de poutres
    /// calcinées sous chaque panache de vraie fumée, et des caisses éventrées. Places d'<see cref="EventLooks.Aftermath"/>, écartées des obstacles (une fumée
    /// sortait du toit de la maison du charron). Formes pures, sans Unity.
    /// </summary>
    public static class PillageLooks
    {
        /// <summary>Écart (m) gardé entre un foyer ou une caisse et un obstacle.</summary>
        public const double HearthGap = 1.4, CrateGap = 0.7;

        /// <summary>Couleur de la fumée (la plus sombre, la plus claire) et opacité d'une bouffée neuve : on voit au travers.</summary>
        public const double SmokeDark = 0.17, SmokePale = 0.34, SmokeAlpha = 0.42;

        /// <summary>
        /// Décor posé au hameau autour de son centre par la 5e vague (<c>WorldMarkers</c> : charrette, abri à bêtes, rouet) : direction (degrés), distance et
        /// dégagement demandés, rayon pris (m). Ce ne sont pas des obstacles : un foyer pourrait brûler sous la charrette.
        /// </summary>
        private static readonly (double Yaw, double Distance, double Clearance, double Radius)[] HamletDecor = { (250, 5, 2.2, 2.4), (120, 9, 3.2, 3.0), (30, 4, 0.6, 0.7) };

        /// <summary>Les places du décor du lieu <paramref name="place"/> à éviter, en petits polygones ; aucune hors du hameau.</summary>
        private static IEnumerable<IReadOnlyList<(double X, double Z)>> Taken(Place place, IReadOnlyList<IReadOnlyList<(double X, double Z)>> obstacles)
        {
            if (place.Id != "hameau") yield break;
            double cx = (place.Min.X.Raw + place.Max.X.Raw) / 20000.0, cz = (place.Min.Z.Raw + place.Max.Z.Raw) / 20000.0;
            foreach ((double yaw, double distance, double clearance, double radius) in HamletDecor)
                if (Wave5.FreeSpot(Wave5.Around(cx, cz, yaw, distance), obstacles, clearance) is (double x, double z))
                    yield return Enumerable.Range(0, 8).Select(i => (x + radius * Math.Cos(i * Math.PI / 4), z + radius * Math.Sin(i * Math.PI / 4))).ToList();
        }

        /// <summary>
        /// Les places du lieu pillé, chacune libre d'obstacle : celle d'avant si elle l'est, sinon la première libre autour ; une place sans issue est
        /// abandonnée. <paramref name="obstacles"/> : polygones (m).
        /// </summary>
        public static IReadOnlyList<(string Kind, double X, double Z)> Spots(Place place, IReadOnlyList<IReadOnlyList<(double X, double Z)>>? obstacles)
        {
            if (place is null) throw new ArgumentNullException(nameof(place));
            var result = new List<(string, double, double)>();
            var walls = new List<IReadOnlyList<(double X, double Z)>>(obstacles ?? Array.Empty<IReadOnlyList<(double X, double Z)>>());
            walls.AddRange(Taken(place, obstacles ?? Array.Empty<IReadOnlyList<(double X, double Z)>>()).ToList());
            foreach ((string kind, double x, double z) in EventLooks.Aftermath(place))
            {
                var tries = new[] { (x, z) }.Concat(Wave5.Around(x, z, 200, 2.2)).Concat(Wave5.Around(x, z, 200, 5.5));
                if (Wave5.FreeSpot(tries, walls, kind == "fumee" ? HearthGap : CrateGap) is (double fx, double fz)) result.Add((kind, fx, fz));
            }
            return result;
        }

        /// <summary>Un foyer éteint : un lit de cendres, des poutres calcinées tombées les unes sur les autres, autour de (0, 0, 0).</summary>
        public static StyleMesh Hearth(string id, double tile = 1.0)
        {
            var mesh = new StyleMesh();
            var dice = new StoneDice(id + "/foyer");
            StoneShapes.Boulder(mesh, dice, new StyleVector(0, 0, 0), 0.95, 0.85, 0.16, dice.Range(0, 360), 0.12, tile);
            for (int i = 0; i < 8; i++)
            {
                double a = i * 2.4 + dice.Range(-0.3, 0.3), length = dice.Range(0.7, 1.7), half = dice.Range(0.045, 0.085), lean = i < 3 ? dice.Range(0.35, 0.6) : dice.Range(-0.05, 0.12);
                var dir = new StyleVector(Math.Cos(a), 0, Math.Sin(a));
                StyleVector along = (dir * Math.Cos(lean) + StyleVector.Up * Math.Sin(lean)).Normalized, side = new StyleVector(-dir.Z, 0, dir.X), up = StyleVector.Cross(side, along);
                // Les poutres debout s'appuient au milieu ; les autres gisent en travers du foyer.
                StyleVector center = i < 3 ? dir * (-0.42 * length * Math.Cos(lean)) + StyleVector.Up * (length / 2 * Math.Sin(lean) + 0.05)
                    : dir * dice.Range(-0.25, 0.25) + side * dice.Range(-0.4, 0.4) + StyleVector.Up * (0.12 + 0.03 * i);
                StoneShapes.Block(mesh, dice, center, along * (length / 2), up * half, side * half * 1.2, 0.012, 0.01, 0.03, tile, StoneShapes.Faces.All);
            }
            return mesh;
        }

        /// <summary>Une caisse éventrée : deux côtés encore debout, le fond, des planches arrachées tout autour de (0, 0, 0).</summary>
        public static StyleMesh Crate(string id, double tile = 1.0)
        {
            var mesh = new StyleMesh();
            var dice = new StoneDice(id + "/caisse");
            double turn = dice.Range(0, 2 * Math.PI), s = dice.Range(0.32, 0.42);
            StyleVector x = new StyleVector(Math.Cos(turn), 0, Math.Sin(turn)), z = new StyleVector(-Math.Sin(turn), 0, Math.Cos(turn));
            void Plank(StyleVector center, StyleVector ax, StyleVector ay, StyleVector az) => StoneShapes.Block(mesh, dice, center, ax, ay, az, 0.006, 0, 0.012, tile, StoneShapes.Faces.All);
            for (int i = 0; i < 3; i++) Plank(z * ((i - 1) * s * 0.66) + StyleVector.Up * 0.03, x * s, StyleVector.Up * 0.015, z * (s * 0.3));
            for (int i = 0; i < 3; i++)
            {
                double y = 0.1 + i * 0.17, broken = i == 2 ? 0.55 : 1;
                Plank(z * s + StyleVector.Up * y - x * (s * (1 - broken)), x * (s * broken), StyleVector.Up * 0.075, z * 0.014);
                if (i < 2) Plank(x * s + StyleVector.Up * y, z * s, StyleVector.Up * 0.075, x * 0.014);
            }
            for (int i = 0; i < 2; i++) Plank((i == 0 ? x : -x) * (s * 0.96) + z * (s * 0.94) + StyleVector.Up * 0.24, x * 0.025, StyleVector.Up * 0.25, z * 0.025);
            for (int i = 0; i < 4; i++)
            {
                double a = turn + Math.PI * 0.9 + i * 0.8 + dice.Range(-0.3, 0.3), d = s + dice.Range(0.25, 0.7), b = dice.Range(0, Math.PI), tip = dice.Range(0, 0.12);
                StyleVector along = new StyleVector(Math.Cos(b), tip, Math.Sin(b)).Normalized, side = new StyleVector(-Math.Sin(b), 0, Math.Cos(b));
                Plank(new StyleVector(Math.Cos(a) * d, 0.03 + tip * 0.3, Math.Sin(a) * d), along * dice.Range(0.2, 0.36), StyleVector.Cross(side, along) * 0.013, side * 0.065);
            }
            return mesh;
        }
    }
}
