using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>V3.26.2 : les réglages de la lumière du dehors, dans l'ordre de <see cref="LightTable.Names"/>.</summary>
    public enum LightValue
    {
        SunR, SunG, SunB, Sun,
        UpR, UpG, UpB, SideR, SideG, SideB, DownR, DownG, DownB, SnowDownR, SnowDownG, SnowDownB,
        FogR, FogG, FogB, FogStart, FogEnd,
        Exposure, Contrast, Saturation, Bloom, Tones,
        ZenithR, ZenithG, ZenithB, CloudR, CloudG, CloudB, CloudShadeR, CloudShadeG, CloudShadeB, GlowR, GlowG, GlowB, Glow, Panorama, Cover, Stars,
        HorizonR, HorizonG, HorizonB, HorizonHaze,
        SnowSunR, SnowSunG, SnowSunB, SnowShadeR, SnowShadeG, SnowShadeB, SnowWrap,
        Shine, Lanterns,
        Count,
    }

    /// <summary>
    /// V3.26.2 (« deux ambiances de référence soignées à égalité », décision de Damien du 29 décembre 2026) : la table unique de la lumière du dehors, réglée
    /// pour l'espace Linéaire. Une ligne par moment du jour ; entre deux, une courbe lisse ; puis le temps (<see cref="WeatherLook"/>) et la neige du sol.
    /// Couleurs d'écran (sRGB), comme dans l'inspecteur de Unity ; force du soleil en lumière ; brume en mètres. La hauteur du soleil, la lune, les lanternes
    /// allumées et la part de nuit restent à <see cref="DayCycle"/>. Affichage seulement ; pièces, dessous, souvenir et Envers ont leurs propres réglages.
    /// </summary>
    public static class LightTable
    {
        /// <summary>Le nom de chaque réglage (<c>LightTuning</c>) ; précédé d'un moment (« soir.soleil.force »), il vise la ligne de la table.</summary>
        public static readonly IReadOnlyList<string> Names = new[]
        {
            "soleil.r", "soleil.v", "soleil.b", "soleil.force",
            "ambiance.haut.r", "ambiance.haut.v", "ambiance.haut.b", "ambiance.cote.r", "ambiance.cote.v", "ambiance.cote.b",
            "ambiance.sol.r", "ambiance.sol.v", "ambiance.sol.b", "ambiance.solneige.r", "ambiance.solneige.v", "ambiance.solneige.b",
            "brume.r", "brume.v", "brume.b", "brume.debut", "brume.fin",
            "image.exposition", "image.contraste", "image.saturation", "image.eclat", "image.agx",
            "ciel.haut.r", "ciel.haut.v", "ciel.haut.b", "ciel.nuage.r", "ciel.nuage.v", "ciel.nuage.b", "ciel.nuageombre.r", "ciel.nuageombre.v", "ciel.nuageombre.b",
            "ciel.lueur.r", "ciel.lueur.v", "ciel.lueur.b", "ciel.lueur.force", "ciel.panorama", "ciel.couvert", "ciel.etoiles",
            "horizon.r", "horizon.v", "horizon.b", "horizon.voile",
            "neige.soleil.r", "neige.soleil.v", "neige.soleil.b", "neige.ombre.r", "neige.ombre.v", "neige.ombre.b", "neige.enveloppe",
            "sol.brillance", "lanternes.force",
        };

        /// <summary>Les moments de la table.</summary>
        public static readonly IReadOnlyList<string> Moments = new[] { "nuit", "avantaube", "aube", "jour", "soir", "tombee" };

        private const int Night = 0, BeforeDawn = 1, Dawn = 2, Day = 3, Evening = 4, Dusk = 5;

        /// <summary>Clarté (couleur d'écran, règle d'URP) au-delà de laquelle une lumière du dehors rayonne : la neige au soleil reste en dessous.</summary>
        public const double BloomThreshold = 1.45;

        private static readonly double[][] Rows =
        {
            Row(sun: (0.62, 0.74, 1.0), force: 0.36, up: (0.25, 0.32, 0.51), side: (0.23, 0.28, 0.42), down: (0.17, 0.19, 0.27), snowDown: (0.26, 0.3, 0.43),
                fog: (0.13, 0.17, 0.28), start: 45, end: 560, exposure: 0.35, contrast: 0, saturation: 2, bloom: 0.45,
                zenith: (0.045, 0.065, 0.15), cloud: (0.17, 0.21, 0.32), cloudShade: (0.07, 0.09, 0.16), glow: (0.3, 0.38, 0.55), glowForce: 0.15, panorama: 0, stars: 1,
                horizon: (0.24, 0.3, 0.48), haze: 0.35, snowSun: (0.84, 0.94, 1.12), snowShade: (0.72, 0.88, 1.2), wrap: 0.15, shine: 0.3, lanterns: 1.5),
            Row(sun: (1.0, 0.7, 0.58), force: 0, up: (0.36, 0.41, 0.6), side: (0.36, 0.38, 0.52), down: (0.26, 0.26, 0.34), snowDown: (0.34, 0.36, 0.48),
                fog: (0.36, 0.36, 0.5), start: 35, end: 500, exposure: 0.35, contrast: 0, saturation: 3, bloom: 0.4,
                zenith: (0.12, 0.17, 0.35), cloud: (0.4, 0.38, 0.52), cloudShade: (0.2, 0.22, 0.36), glow: (0.8, 0.5, 0.45), glowForce: 0.35, panorama: 0, stars: 0.45,
                horizon: (0.42, 0.43, 0.6), haze: 0.45, snowSun: (1.0, 0.86, 0.86), snowShade: (0.78, 0.88, 1.12), wrap: 0.35, shine: 0.4, lanterns: 1.5),
            Row(sun: (1.0, 0.72, 0.58), force: 1.9, up: (0.5, 0.52, 0.68), side: (0.55, 0.52, 0.6), down: (0.4, 0.37, 0.4), snowDown: (0.62, 0.58, 0.63),
                fog: (0.82, 0.71, 0.74), start: 30, end: 460, exposure: 0.35, contrast: 0, saturation: 4, bloom: 0.35,
                zenith: (0.36, 0.45, 0.7), cloud: (0.98, 0.77, 0.73), cloudShade: (0.55, 0.53, 0.67), glow: (1.0, 0.7, 0.5), glowForce: 0.7, panorama: 0, stars: 0,
                horizon: (0.8, 0.72, 0.8), haze: 0.5, snowSun: (1.0, 0.84, 0.85), snowShade: (0.83, 0.89, 1.08), wrap: 0.35, shine: 0.45, lanterns: 1.5),
            Row(sun: (1.0, 0.91, 0.76), force: 2.7, up: (0.6, 0.69, 0.86), side: (0.61, 0.64, 0.7), down: (0.46, 0.44, 0.41), snowDown: (0.8, 0.8, 0.82),
                fog: (0.8, 0.87, 0.96), start: 45, end: 620, exposure: 0.35, contrast: 0, saturation: 2, bloom: 0.25,
                zenith: (0.2, 0.41, 0.76), cloud: (1.0, 0.99, 0.97), cloudShade: (0.68, 0.75, 0.85), glow: (1.0, 0.93, 0.78), glowForce: 0.35, panorama: 0.3, stars: 0,
                horizon: (0.96, 0.98, 1.0), haze: 0.4, snowSun: (1.0, 0.985, 0.95), snowShade: (0.8, 0.9, 1.08), wrap: 0.15, shine: 0.12, lanterns: 1.5),
            Row(sun: (1.0, 0.63, 0.37), force: 2.6, up: (0.52, 0.48, 0.66), side: (0.58, 0.5, 0.58), down: (0.42, 0.35, 0.36), snowDown: (0.68, 0.57, 0.6),
                fog: (0.88, 0.63, 0.57), start: 35, end: 500, exposure: 0.35, contrast: 0, saturation: 6, bloom: 0.4,
                zenith: (0.3, 0.38, 0.63), cloud: (1.0, 0.68, 0.55), cloudShade: (0.52, 0.44, 0.58), glow: (1.0, 0.58, 0.3), glowForce: 0.85, panorama: 0, stars: 0,
                horizon: (0.86, 0.68, 0.74), haze: 0.5, snowSun: (1.0, 0.74, 0.72), snowShade: (0.86, 0.84, 1.04), wrap: 0.35, shine: 0.6, lanterns: 1.7),
            Row(sun: (1.0, 0.58, 0.4), force: 0, up: (0.35, 0.37, 0.57), side: (0.37, 0.35, 0.49), down: (0.26, 0.24, 0.32), snowDown: (0.35, 0.33, 0.45),
                fog: (0.44, 0.35, 0.46), start: 40, end: 520, exposure: 0.35, contrast: 0, saturation: 4, bloom: 0.45,
                zenith: (0.11, 0.14, 0.32), cloud: (0.46, 0.36, 0.47), cloudShade: (0.2, 0.2, 0.33), glow: (0.9, 0.45, 0.35), glowForce: 0.45, panorama: 0, stars: 0.35,
                horizon: (0.42, 0.38, 0.55), haze: 0.45, snowSun: (1.0, 0.76, 0.76), snowShade: (0.8, 0.86, 1.1), wrap: 0.35, shine: 0.45, lanterns: 1.6),
        };

        /// <summary>Quand chaque ligne vaut, dans l'ordre des minutes (les mêmes que <see cref="DayCycle"/>).</summary>
        private static readonly (double Minute, int Row)[] Keys =
        {
            (0, Night), (255, Night), (DayCycle.MoonSets, BeforeDawn), (360, Dawn), (450, Day), (1110, Day), (DayCycle.EveningMinute, Evening), (DayCycle.MoonRises, Dusk),
            (1350, Night), (1440, Night),
        };

        /// <summary>
        /// Remplit <paramref name="into"/> (<see cref="LightValue.Count"/> nombres, gardé par l'appelant : rien n'est créé à chaque image) : la lumière de l'heure
        /// <paramref name="day"/> sous le temps <paramref name="weather"/>, avec <paramref name="snow"/> (0 à 1) de neige au sol, qui renvoie la lumière sous les
        /// toits. <paramref name="tuned"/> : les essais en direct (null : la table).
        /// </summary>
        public static void Fill(double[] into, DayLight day, WeatherLook weather, double snow, LightOverrides? tuned = null)
        {
            if (into is null) throw new ArgumentNullException(nameof(into));
            if (into.Length < (int)LightValue.Count) throw new ArgumentException("Tableau trop court.", nameof(into));
            double minute = day.Minute;
            int i = 0;
            while (i < Keys.Length - 2 && Keys[i + 1].Minute <= minute) i++;
            double t = Smooth((minute - Keys[i].Minute) / (Keys[i + 1].Minute - Keys[i].Minute));
            for (int v = 0; v < (int)LightValue.Count; v++)
            {
                double a = Value(Keys[i].Row, v, tuned), b = Value(Keys[i + 1].Row, v, tuned);
                // La lune a sa couleur dès son lever, lumière éteinte (DayCycle.At) : ni la lune ni la neige ne gardent l'orangé du couchant.
                into[v] = day.Moon && Moonlit(v) ? Value(Night, v, tuned) : a + (b - a) * t;
            }
            Weather(into, weather, Clamp(snow), Clamp(day.Night));
            tuned?.Shown(into);
        }

        private static bool Moonlit(int v) => v <= (int)LightValue.SunB || v >= (int)LightValue.SnowSunR && v <= (int)LightValue.SnowSunB;

        private static double Value(int row, int value, LightOverrides? tuned) => tuned?.Of(row, value) ?? Rows[row][value];

        /// <summary>La valeur de la table : <paramref name="moment"/> (<see cref="Moments"/>), sans essai en direct.</summary>
        public static double At(string moment, LightValue value)
        {
            int row = ((IList<string>)Moments).IndexOf(moment);
            if (row < 0) throw new ArgumentOutOfRangeException(nameof(moment));
            return Rows[row][(int)value];
        }

        private static void Weather(double[] v, WeatherLook w, double snow, double night)
        {
            // La neige au sol renvoie la lumière vers le haut : les dessous de toit et les visages se lisent sans lampe ni occlusion de l'écran.
            for (int c = 0; c < 3; c++)
                v[(int)LightValue.DownR + c] += (v[(int)LightValue.SnowDownR + c] - v[(int)LightValue.DownR + c]) * snow;
            double cover = Clamp((1 - w.Sun) / 0.72), clear = 1 - cover;
            // Le voile des nuages a été réglé sur des couleurs d'écran : porté en lumière, sinon un ciel couvert garderait des ombres franches. Le jour, ce que le
            // soleil perd vient en partie de tout le ciel.
            v[(int)LightValue.Sun] *= LinearColor.ToLinear(w.Sun);
            Scale(v, LightValue.UpR, w.AmbientTint, w.Ambient * (1 + 0.16 * cover * (1 - night)));
            Scale(v, LightValue.SideR, w.AmbientTint, w.Ambient);
            Scale(v, LightValue.DownR, w.AmbientTint, w.Ambient);
            Scale(v, LightValue.HorizonR, w.AmbientTint, w.Ambient);
            Scale(v, LightValue.ZenithR, StyleTint.White, w.Sky);
            Scale(v, LightValue.CloudR, w.AmbientTint, 1 - 0.28 * cover);
            Scale(v, LightValue.CloudShadeR, w.AmbientTint, 1 - 0.18 * cover);
            v[(int)LightValue.Glow] *= clear * clear;
            v[(int)LightValue.Panorama] *= clear * clear;   // relecture : la photo est de beau temps
            v[(int)LightValue.Stars] *= clear * clear;
            v[(int)LightValue.Cover] = Clamp(v[(int)LightValue.Cover] + cover);
            v[(int)LightValue.Exposure] += w.Exposure;
            v[(int)LightValue.Saturation] += w.Saturation;
            v[(int)LightValue.Shine] = Math.Max(v[(int)LightValue.Shine], 0.9 * Clamp(w.Wetness));
        }

        private static void Scale(double[] v, LightValue first, StyleTint tint, double level)
        {
            v[(int)first] *= tint.R * level;
            v[(int)first + 1] *= tint.G * level;
            v[(int)first + 2] *= tint.B * level;
        }

        private static double Clamp(double v) => !(v > 0) ? 0 : v > 1 ? 1 : v;

        private static double Smooth(double t)
        {
            t = Clamp(t);
            return t * t * (3 - 2 * t);
        }

        private static double[] Row((double R, double G, double B) sun, double force, (double R, double G, double B) up, (double R, double G, double B) side,
            (double R, double G, double B) down, (double R, double G, double B) snowDown, (double R, double G, double B) fog, double start, double end,
            double exposure, double contrast, double saturation, double bloom, (double R, double G, double B) zenith, (double R, double G, double B) cloud,
            (double R, double G, double B) cloudShade, (double R, double G, double B) glow, double glowForce, double panorama, double stars,
            (double R, double G, double B) horizon, double haze, (double R, double G, double B) snowSun, (double R, double G, double B) snowShade, double wrap,
            double shine, double lanterns) => new[]
        {
            sun.R, sun.G, sun.B, force,
            up.R, up.G, up.B, side.R, side.G, side.B, down.R, down.G, down.B, snowDown.R, snowDown.G, snowDown.B,
            fog.R, fog.G, fog.B, start, end,
            exposure, contrast, saturation, bloom, 1.0,
            zenith.R, zenith.G, zenith.B, cloud.R, cloud.G, cloud.B, cloudShade.R, cloudShade.G, cloudShade.B, glow.R, glow.G, glow.B, glowForce, panorama, 0.0, stars,
            horizon.R, horizon.G, horizon.B, haze,
            snowSun.R, snowSun.G, snowSun.B, snowShade.R, snowShade.G, snowShade.B, wrap,
            shine, lanterns,
        };
    }

    /// <summary>
    /// V3.26.2 : les valeurs essayées en direct dans l'éditeur, par leur nom : « soleil.force » remplace la valeur montrée (heure et temps compris) ;
    /// « soir.soleil.force » remplace celle de la ligne du soir. Tout le reste vient de la table.
    /// </summary>
    public sealed class LightOverrides
    {
        private readonly double?[] _shown = new double?[(int)LightValue.Count];
        private readonly double?[,] _rows = new double?[LightTable.Moments.Count, (int)LightValue.Count];

        /// <summary>Pose <paramref name="value"/> ; faux (et rien ne change) pour un nom inconnu ou un nombre invalide.</summary>
        public bool Set(string name, double value) => !double.IsNaN(value) && !double.IsInfinity(value) && Put(name, value);

        /// <summary>Revient à la table pour ce nom ; faux pour un nom inconnu.</summary>
        public bool Reset(string name) => Put(name, null);

        /// <summary>Revient à la table pour tout.</summary>
        public void Clear()
        {
            Array.Clear(_shown, 0, _shown.Length);
            Array.Clear(_rows, 0, _rows.Length);
        }

        internal double? Of(int row, int value) => _rows[row, value];

        internal void Shown(double[] into)
        {
            for (int i = 0; i < _shown.Length; i++)
                if (_shown[i] is double value) into[i] = value;
        }

        private bool Put(string name, double? value)
        {
            if (string.IsNullOrEmpty(name)) return false;
            for (int i = 0; i < LightTable.Names.Count; i++)
            {
                string known = LightTable.Names[i];
                if (name == known)
                {
                    _shown[i] = value;
                    return true;
                }
                if (!name.EndsWith("." + known, StringComparison.Ordinal)) continue;
                for (int row = 0; row < LightTable.Moments.Count; row++)
                    if (name.Length == LightTable.Moments[row].Length + 1 + known.Length && name.StartsWith(LightTable.Moments[row], StringComparison.Ordinal))
                    {
                        _rows[row, i] = value;
                        return true;
                    }
            }
            return false;
        }
    }
}
