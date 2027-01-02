using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.28.1 : la tournée de photos des dessous, la même que celle du 29 décembre 2026 (mêmes portes, mêmes places, mêmes noms de fichiers), pour comparer
    /// avant et après. Depuis les Vallons ; chaque étape passe une porte, celles qui sont photographiées ont leur caméra de jeu, puis deux vues du centre de
    /// chaque lieu.
    /// </summary>
    public static class DungeonTourPlan
    {
        /// <summary>Zone de départ, hauteur de l'œil (m), inclinaison (degrés vers le bas), taille des images (px).</summary>
        public const string Start = "zone.vallons";

        public const double Eye = 2.4, Pitch = 8;
        public const int Width = 1120, Height = 630;

        /// <summary>Attente (s) après une porte photographiée, et après une porte de passage.</summary>
        public const double Settle = 16, Through = 8;

        /// <summary>Les deux lacets (degrés) à chaque lieu.</summary>
        public static readonly IReadOnlyList<double> Yaws = new[] { 40.0, 220.0 };

        /// <summary>Les portes, dans l'ordre ; vrai : photographiée de l'autre côté.</summary>
        public static readonly IReadOnlyList<(string Door, bool Photo)> Steps = new[]
        {
            ("porte_mine_galeries", true), ("ascenseur", true), ("echelles", true), ("echelles", false), ("ascenseur", false), ("sortie", false),
            ("porte_grotte_cascade", true), ("sortie", false),
            ("porte_crypte_abbaye", true), ("escalier_du_tombeau", true), ("escalier_du_tombeau", false), ("secret_reliquaire", true), ("passage_secret", false), ("sortie", false),
            ("porte_egouts_marche", true), ("echelle_de_la_citerne", true), ("echelle", false), ("deversoir", false),
            ("porte_galeries_seuil", true), ("faille_des_eclats", true), ("faille", false), ("sortie", false),
            ("porte_grottes_noyees", true), ("siphon", true), ("siphon", false), ("roselieres", false),
            ("porte_chapelle", true), ("secret_dalle", true), ("dalle", false), ("sortie", false),
        };

        private static string Zone(int step, string zone) => (step + 1).ToString("00") + "_" + (zone.StartsWith("zone.", System.StringComparison.Ordinal) ? zone.Substring(5) : zone);

        /// <summary>« 01_mine_galeries_a_jeu » : la caméra du jeu, après l'étape <paramref name="step"/> (0 pour la première).</summary>
        public static string GameShot(int step, string zone) => Zone(step, zone) + "_a_jeu";

        /// <summary>« 01_mine_galeries_b_galerie_d_entree_0 » : le lieu <paramref name="place"/>, lacet <paramref name="yaw"/> (0 ou 1).</summary>
        public static string PlaceShot(int step, string zone, string place, int yaw) => Zone(step, zone) + "_b_" + place + "_" + yaw;

        /// <summary>
        /// Les places d'où photographier un lieu : son centre, comme le 29 décembre 2026 ; et, quand ce centre est dans une paroi (ou contre elle), la place
        /// praticable la plus proche (<see cref="DungeonShell.Lookout"/>), sous le même nom suivi de « _place ».
        /// </summary>
        public static IReadOnlyList<(double X, double Z, string Suffix)> Views(MapPlace place, DungeonShell? shell)
        {
            if (place == null) throw new System.ArgumentNullException(nameof(place));
            var views = new List<(double, double, string)> { (place.CenterX, place.CenterZ, "") };
            if (shell == null || shell.Plan.Rock(place.CenterX, place.CenterZ) < -0.4) return views;
            (double x, double z) = shell.Lookout(place);
            if (x != place.CenterX || z != place.CenterZ) views.Add((x, z, "_place"));
            return views;
        }
    }
}
