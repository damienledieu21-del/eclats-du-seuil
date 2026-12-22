using System;

namespace EdS.Runtime
{
    /// <summary>
    /// Correctifs du 21 décembre 2026 (deux lunes dans le ciel de la Nuit Rouge) : la lune fendue est posée exactement devant l'astre que montre
    /// déjà le panorama du ciel (l'image HDR du catalogue : le soleil du jour, qui se lit la nuit comme une pleine lune blanche), assez grande
    /// pour le couvrir ; la lumière de la nuit vient de là. Fonctions pures : l'affichage lit une réduction du panorama une fois
    /// (<c>StyleWorld</c>), rien n'est lu ni écrit ailleurs.
    /// </summary>
    public static class SkyMoon
    {
        /// <summary>Rayon de la lune fendue dans le ciel (degrés) : l'astre du panorama et son éblouissement (mesurés à 1° dans Unity) sont dessous.</summary>
        public const double AngularRadius = 3.0;

        /// <summary>Diamètre de la lune en part du côté de sa texture ; côté du halo en diamètres de lune (<c>scripts/atelier/lune/lune_fendue.py</c>).</summary>
        public const double DiscShare = 0.80, HaloSize = 4.0;

        /// <summary>Dossier des textures (ressources de Unity).</summary>
        public const string Folder = "EdsCiel/";

        /// <summary>Taille de la réduction du panorama lue par l'affichage : un tiers de degré par point.</summary>
        public const int ReadWidth = 1024, ReadHeight = 512;

        /// <summary>L'astre est au moins tant de fois plus clair que la moyenne du ciel ; sinon le panorama n'en montre pas.</summary>
        public const double PeakOverMean = 6;

        /// <summary>Hauteur minimale (degrés) de l'astre : plus bas, ses ombres seraient sans fin ; la lune garde alors sa place d'avant.</summary>
        public const double LowestHeight = 10;

        /// <summary>Direction (unitaire, y vers le haut) que montre le point (<paramref name="u"/>, <paramref name="v"/>) d'un panorama en
        /// latitude-longitude (v = 1 : le zénith), sans rotation : la même projection que « Skybox/Panoramic » d'Unity.</summary>
        public static (double X, double Y, double Z) Direction(double u, double v)
        {
            double longitude = (0.5 - u) * 2 * Math.PI, latitude = (1 - v) * Math.PI;
            double flat = Math.Sin(latitude);
            return (flat * Math.Cos(longitude), Math.Cos(latitude), flat * Math.Sin(longitude));
        }

        /// <summary>La direction <paramref name="d"/> dans le monde, le ciel tourné de <paramref name="degrees"/> (réglage « Rotation » du matériau).</summary>
        public static (double X, double Y, double Z) Rotated((double X, double Y, double Z) d, double degrees)
        {
            double a = degrees * Math.PI / 180, cos = Math.Cos(a), sin = Math.Sin(a);
            return (cos * d.X - sin * d.Z, d.Y, sin * d.X + cos * d.Z);
        }

        /// <summary>
        /// Direction du centre de l'astre du panorama : <paramref name="light"/> donne la clarté linéaire de ses <paramref name="width"/> ×
        /// <paramref name="height"/> points, rangée du bas d'abord (l'ordre de <c>Texture2D.GetPixels</c>). Le point le plus clair, puis le
        /// centre de la tache à plus de la moitié de sa clarté, à <see cref="AngularRadius"/> degrés autour. Null si rien ne ressort
        /// (<see cref="PeakOverMean"/>) ou si l'astre est trop bas (<see cref="LowestHeight"/>). Un astre lu sous l'horizon l'est dans une image
        /// retournée (une carte graphique qui lit les rangées du haut d'abord) : il est remis au-dessus.
        /// </summary>
        public static (double X, double Y, double Z)? Find(float[] light, int width, int height)
        {
            if (light is null) throw new ArgumentNullException(nameof(light));
            if (width < 2 || height < 2 || light.Length != checked(width * height))
                throw new ArgumentException("Le panorama n'a pas la taille annoncée.", nameof(light));
            double Clean(float v) => float.IsNaN(v) || v < 0 ? 0 : Math.Min(v, 1e9);
            double sum = 0, best = 0;
            int at = -1;
            for (int i = 0; i < light.Length; i++)
            {
                double l = Clean(light[i]);
                sum += l;
                if (l > best)
                {
                    best = l;
                    at = i;
                }
            }
            if (at < 0 || best < PeakOverMean * sum / light.Length) return null;
            (double X, double Y, double Z) Of(int i) => Direction((i % width + 0.5) / width, (i / width + 0.5) / height);
            var peak = Of(at);
            double near = Math.Cos(AngularRadius * Math.PI / 180), x = 0, y = 0, z = 0;
            for (int row = 0; row < height; row++)
            {
                double share = Math.Sin((1 - (row + 0.5) / height) * Math.PI);   // un point près du zénith couvre moins de ciel
                for (int i = row * width; i < (row + 1) * width; i++)
                {
                    double l = Clean(light[i]);
                    if (l < best / 2) continue;
                    var d = Of(i);
                    if (d.X * peak.X + d.Y * peak.Y + d.Z * peak.Z < near) continue;
                    x += d.X * l * share;
                    y += d.Y * l * share;
                    z += d.Z * l * share;
                }
            }
            double length = Math.Sqrt(x * x + y * y + z * z);
            if (length <= 0) return null;
            y = Math.Abs(y);
            return y / length < Math.Sin(LowestHeight * Math.PI / 180) ? ((double, double, double)?)null : (x / length, y / length, z / length);
        }
    }
}
