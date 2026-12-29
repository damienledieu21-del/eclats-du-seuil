using System;
using System.Collections.Generic;
using System.Text;

namespace EdS.Runtime
{
    /// <summary>Un point de vue des photos de contrôle : place et cible (m), hauteurs au-dessus du sol, champ (degrés).</summary>
    public readonly struct LightView
    {
        public LightView(string id, double x, double z, double height, double targetX, double targetZ, double targetHeight, double fov)
        {
            Id = id;
            X = x;
            Z = z;
            Height = height;
            TargetX = targetX;
            TargetZ = targetZ;
            TargetHeight = targetHeight;
            Fov = fov;
        }

        public string Id { get; }
        public double X { get; }
        public double Z { get; }
        public double Height { get; }
        public double TargetX { get; }
        public double TargetZ { get; }
        public double TargetHeight { get; }
        public double Fov { get; }
    }

    /// <summary>Une ambiance des photos de contrôle : minute du jour et temps montrés, secondes laissées à l'image pour s'y poser.</summary>
    public readonly struct LightMoment
    {
        public LightMoment(string id, double minute, string weather, double settle)
        {
            Id = id;
            Minute = minute;
            Weather = weather;
            Settle = settle;
        }

        public string Id { get; }
        public double Minute { get; }

        /// <summary>Temps forcé à l'affichage (<see cref="WeatherTrial.KindOf"/>).</summary>
        public string Weather { get; }

        public double Settle { get; }
    }

    /// <summary>
    /// V3.26.2 : le parcours fixe des photos de la place du Bourg, pour comparer deux versions de la lumière : toujours les mêmes places, heures et temps.
    /// Affichage seulement : l'heure du monde, le temps et la sauvegarde ne changent pas.
    /// </summary>
    public static class LightViews
    {
        /// <summary>Le milieu de la place (m), et la distance au plus du héros pour qu'elle soit chargée autour de lui.</summary>
        public const double CenterX = -1090, CenterZ = -36, Reach = 60;

        public static readonly IReadOnlyList<LightView> Views = new[]
        {
            new LightView("ouest", -1100, -35.5, 2.6, -1084, -35, 2.2, 60),
            new LightView("est", -1079, -34.5, 2.6, -1096, -37, 2.2, 60),
            new LightView("sentier", -1090.5, -47, 3, -1089, -33, 2, 60),
            new LightView("hauteur", -1081, -41, 7.5, -1096, -34, 1, 65),
        };

        /// <summary>Plein jour et soir d'abord (les deux références). La pluie en dernier : ses nuages mettent six secondes à prendre le ciel.</summary>
        public static readonly IReadOnlyList<LightMoment> Moments = new[]
        {
            new LightMoment("1_midi", 12 * 60, "clear", 7.5),
            new LightMoment("2_soir", DayCycle.EveningMinute, "clear", 1.5),
            new LightMoment("3_aube", 6 * 60 + 15, "clear", 1.5),
            new LightMoment("4_nuit", 0, "clear", 1.5),
            new LightMoment("5_pluie", 15 * 60, "shower", 8),
        };

        /// <summary>Dossier d'une série : lettres, chiffres, point, tiret ou soulignement de <paramref name="label"/> ; « essai » s'il n'en reste rien.</summary>
        public static string Folder(string? label)
        {
            var name = new StringBuilder();
            foreach (char c in label ?? string.Empty)
                if (char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == '.' && name.Length > 0) name.Append(c);
                else if (c == ' ') name.Append('-');
            string kept = name.ToString().Trim('.', '-');
            return kept.Length == 0 ? "essai" : kept.Length > 60 ? kept.Substring(0, 60) : kept;
        }

        /// <summary>Le héros est assez près de la place pour qu'elle soit affichée.</summary>
        public static bool Near(double x, double z) => (x - CenterX) * (x - CenterX) + (z - CenterZ) * (z - CenterZ) <= Reach * Reach;
    }
}
