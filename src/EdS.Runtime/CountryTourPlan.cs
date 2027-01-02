using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>V3.28.2 : un arrêt de la tournée de la campagne : le point sûr où voyager, et les photos qu'on y prend.</summary>
    public sealed class CountryStop
    {
        internal CountryStop(string safePoint, params LightView[] shots)
        {
            SafePoint = safePoint;
            Shots = shots;
        }

        public string SafePoint { get; }
        public IReadOnlyList<LightView> Shots { get; }
    }

    /// <summary>
    /// V3.28.2 : la tournée de la campagne (<c>CountryTour</c>), toujours la même, pour comparer deux versions : sept points sûrs des Vallons, vingt-huit photos aux places et
    /// aux noms de la série du 30 décembre 2026, temps clair, 11 h 30. Affichage seulement ; le héros, lui, voyage vraiment.
    /// </summary>
    public static class CountryTourPlan
    {
        public const string Zone = "zone.vallons";

        /// <summary>Taille des photos, comme le 30 décembre 2026.</summary>
        public const int Width = 1138, Height = 739;

        /// <summary>Champ (degrés) de la caméra du jeu.</summary>
        public const double Fov = 50;

        /// <summary>Minute du jour montrée, et temps.</summary>
        public const double Minute = 11 * 60 + 30;
        public const string Weather = "clear";

        /// <summary>Attente (s) au moins et au plus après un voyage, et à chaque nouvelle place : le lieu se pose par morceaux.</summary>
        public const double ArriveLeast = 6, ArriveMost = 60, ShotLeast = 1.2, ShotMost = 8;

        /// <summary>Date d'été donnée au jeu par « Photos d'été » : le 15 juillet 2027, comme « Essais → Météo → Été ».</summary>
        public static readonly long SummerUtc = new DateTimeOffset(2027, 7, 15, 10, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds();

        private static LightView Shot(string id, double x, double z, double height, double toX, double toZ, double toHeight) => new LightView(id, x, z, height, toX, toZ, toHeight, Fov);

        public static readonly IReadOnlyList<CountryStop> Stops = new[]
        {
            new CountryStop("hameau_de_la_carriere",
                Shot("car_est", 78, -36, 2.4, 140, -30, 4), Shot("car_sud", 78, -40, 2.4, 80, -110, 4), Shot("car_nord", 76, -20, 2.4, 70, 60, 4), Shot("car_haut", 60, -60, 26, 110, 10, 0)),
            new CountryStop("place_du_village",
                Shot("vil_riv_n", -1, 14, 2.6, 6, 45, 0), Shot("vil_pont", 14, 6, 3, 2, -14, 0), Shot("vil_lac", -14, -42, 2.6, 12, -58, 0), Shot("vil_lac_est", 26, -44, 2.6, -5, -56, 0),
                Shot("vil_ouest", -30, -8, 2.6, -110, 0, 4), Shot("vil_haut", 60, 40, 34, 0, -20, 0)),
            new CountryStop("ferme_des_champs",
                Shot("fer_ouest", -76, -44, 2.6, -160, -70, 4), Shot("fer_sud", -60, -60, 2.6, -30, -140, 2), Shot("fer_haut", -110, -20, 28, -40, -90, 0)),
            new CountryStop("gue_de_la_vallee",
                Shot("val_aval", 344, 642, 3, 300, 560, 0), Shot("val_amont", 328, 654, 3, 390, 740, 1), Shot("val_haut", 370, 610, 26, 300, 560, 0), Shot("val_cote", 340, 660, 2.4, 260, 700, 6)),
            new CountryStop("pontons_du_lac",
                Shot("lac_rive", 6, -846, 2.6, -60, -930, 0), Shot("lac_est", 40, -846, 2.6, 140, -900, 0), Shot("lac_haut", 0, -810, 24, 40, -930, 0), Shot("lac_nord", 0, -850, 2.4, 0, -760, 4)),
            new CountryStop("hameau_des_mineurs",
                Shot("min_nord", 1016, 150, 2.4, 1000, 230, 6), Shot("min_ouest", 1010, 134, 2.4, 920, 140, 5), Shot("min_haut", 1040, 110, 30, 980, 220, 4)),
            new CountryStop("bergerie",
                Shot("ber_est", -124, 1078, 2.4, -40, 1100, 4), Shot("ber_nord", -130, 1084, 2.4, -120, 1180, 6), Shot("ber_ouest", -138, 1074, 2.4, -230, 1060, 4), Shot("ber_haut", -90, 1040, 26, -160, 1140, 4)),
        };

        /// <summary>Un autre arrêt que <paramref name="safePoint"/>, d'où y revenir quand le héros s'y trouve déjà.</summary>
        public static string Detour(string safePoint) => Stops[0].SafePoint == safePoint ? Stops[1].SafePoint : Stops[0].SafePoint;
    }
}
