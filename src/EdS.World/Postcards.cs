using System;
using System.Collections.Generic;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Domain.Time;

namespace EdS.World
{
    /// <summary>V3.24.3 : motif d'un refus du mode photo ou d'une carte postale (rien n'a changé).</summary>
    public enum PostcardRefusal
    {
        None = 0,

        /// <summary>Personnage absent, mort ou vaincu.</summary>
        Unavailable,

        /// <summary>En plein combat : le mode photo est fermé (décision de Damien du 19 décembre 2026).</summary>
        InCombat,

        /// <summary>Aucun point de vue ici (la photo est prise, sans carte postale).</summary>
        NoViewpoint,

        /// <summary>Au point de vue, mais la vue ne vise pas ce qu'il faut (hors du cône).</summary>
        WrongDirection,

        /// <summary>Au point de vue, dans le bon sens, mais pas au bon moment de la journée.</summary>
        WrongMoment,

        /// <summary>Au point de vue, mais pas à la bonne saison.</summary>
        WrongSeason,

        /// <summary>Au point de vue, mais pas par le bon temps.</summary>
        WrongWeather,

        /// <summary>Album plein (cartes d'une autre liste gardées) : rien n'est ajouté.</summary>
        AlbumFull,
    }

    /// <summary>
    /// V3.24.3 (décision de Damien du 19 décembre 2026, mode photo et cartes postales) : un point de vue caché des Vallons. La photo prise à
    /// moins de <see cref="Radius"/> m de <see cref="Position"/>, la vue tournée vers <see cref="Target"/> (à moins de <see cref="Cone"/>
    /// degrés), au bon moment, à la bonne saison et par le bon temps (listes vides : toujours), ajoute sa carte postale à l'album. Le contrôle
    /// se fait dans le cœur, sur la place du héros et la direction de la vue, sans lire l'image. <see cref="Painting"/> : l'illustration fixe
    /// de la carte, une peinture déjà livrée (écran de chargement ou écran titre), aucune nouvelle dépense.
    /// </summary>
    public sealed class PostcardSpot
    {
        public string Id { get; }
        public string Zone { get; }
        public GroundVector Position { get; }

        /// <summary>Rayon du point de vue (m).</summary>
        public int Radius { get; }

        /// <summary>Ce que la vue doit cadrer : un point de la zone (la cascade, l'île, le Bourg…).</summary>
        public GroundVector Target { get; }

        /// <summary>Écart permis entre la vue et la direction de <see cref="Target"/> (degrés, multiple de 5, de 10 à 45).</summary>
        public int Cone { get; }

        /// <summary>Moments de la journée (« night », « dawn », « day », « dusk ») ; vide : à toute heure.</summary>
        public IReadOnlyList<string> Phases { get; }

        /// <summary>Saisons (« spring », « summer », « autumn », « winter ») ; vide : en toute saison.</summary>
        public IReadOnlyList<string> Seasons { get; }

        /// <summary>Temps (« clear », « mist », « rain »… comme l'exploration) ; vide : par tout temps.</summary>
        public IReadOnlyList<string> Weather { get; }

        /// <summary>Illustration de la carte : nom d'une peinture livrée (« ch_03_vallee_cascade », « titre_11_hiver_jour »).</summary>
        public string Painting { get; }

        /// <summary>Clés des textes : nom de la carte, légende, indice montré tant qu'elle manque à l'album.</summary>
        public string NameKey => "text.v3243.postcard." + Id + ".name";
        public string CaptionKey => "text.v3243.postcard." + Id + ".caption";
        public string ClueKey => "text.v3243.postcard." + Id + ".clue";

        public PostcardSpot(string id, string zone, int x, int z, int radius, int targetX, int targetZ, int cone, string painting,
            string[]? phases = null, string[]? seasons = null, string[]? weather = null)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Zone = zone ?? throw new ArgumentNullException(nameof(zone));
            Position = new GroundVector(Fixed.FromInt(x), Fixed.FromInt(z));
            if (radius < 4 || radius > 40) throw new ArgumentOutOfRangeException(nameof(radius));
            Radius = radius;
            Target = new GroundVector(Fixed.FromInt(targetX), Fixed.FromInt(targetZ));
            if (Target.X == Position.X && Target.Z == Position.Z) throw new ArgumentException("La cible est le point de vue lui-même.", nameof(targetX));
            if (Postcards.ConeCos(cone) < 0) throw new ArgumentOutOfRangeException(nameof(cone));
            Cone = cone;
            Painting = painting ?? throw new ArgumentNullException(nameof(painting));
            Phases = Array.AsReadOnly(phases ?? Array.Empty<string>());
            Seasons = Array.AsReadOnly(seasons ?? Array.Empty<string>());
            Weather = Array.AsReadOnly(weather ?? Array.Empty<string>());
        }
    }

    /// <summary>
    /// V3.24.3 : la liste déterministe des points de vue des Vallons et les règles pures de la carte postale (place, sens de la vue, moment,
    /// saison, temps), en entiers : aucune virgule flottante, aucune horloge réelle. Les valeurs (une vingtaine de points de vue, rayons,
    /// cônes, conditions) sont des propositions de Claude, à juger à l'essai.
    /// </summary>
    public static class Postcards
    {
        private const string Vallons = "zone.vallons";
        private static readonly string[] Night = { "night" }, Dawn = { "dawn" }, Day = { "day" }, Dusk = { "dusk" }, DawnDusk = { "dawn", "dusk" };

        /// <summary>Les points de vue, dans l'ordre de l'album.</summary>
        public static IReadOnlyList<PostcardSpot> All { get; } = Array.AsReadOnly(new[]
        {
            // Le village et ses abords.
            new PostcardSpot("village_a_l_aube", Vallons, -8, 32, 12, -10, -6, 30, "ch_02_village", phases: Dawn),
            new PostcardSpot("village_sous_la_neige", Vallons, -18, -12, 12, -3, 12, 30, "titre_11_hiver_jour", seasons: new[] { "winter" }),
            new PostcardSpot("champs_en_ete", Vallons, -70, -44, 12, -60, -64, 35, "titre_05_ete_jour", seasons: new[] { "summer" }, weather: new[] { "clear" }),
            // Le Bourg.
            new PostcardSpot("marche_du_bourg", Vallons, -1012, -60, 12, -897, 26, 30, "ch_01_bourg_aube", phases: Day),
            new PostcardSpot("bourg_depuis_l_abbaye", Vallons, 1680, 160, 15, -1090, -40, 25, "ch_07_abbaye"),
            // La vallée de la rivière et la cascade.
            new PostcardSpot("pont_suspendu", Vallons, 538, 990, 12, 595, 1070, 30, "ch_03_vallee_cascade"),
            new PostcardSpot("cascade_gelee", Vallons, 600, 1060, 12, 594, 1090, 30, "titre_10_hiver_aube", seasons: new[] { "winter" }),
            new PostcardSpot("moulin_a_foulon", Vallons, 472, 840, 12, 472, 860, 35, "ch_03_vallee_cascade", phases: DawnDusk),
            // Les hautes collines et le col.
            new PostcardSpot("sommet_des_collines", Vallons, 183, 1350, 15, 400, 700, 30, "ch_06_hautes_collines", phases: Day, weather: new[] { "clear" }),
            new PostcardSpot("bergerie_au_printemps", Vallons, -130, 1066, 12, -150, 1100, 35, "titre_02_printemps_jour", seasons: new[] { "spring" }),
            new PostcardSpot("col_au_lever", Vallons, 2080, 1150, 15, 2188, 1160, 30, "ch_12_col_pont_murmures", phases: Dawn),
            new PostcardSpot("relais_du_pont", Vallons, 1975, 168, 12, 2000, 200, 35, "ch_12_col_pont_murmures"),
            // La forêt des loups et l'ouest.
            new PostcardSpot("arbre_millenaire", Vallons, -843, 770, 12, -846, 792, 35, "ch_05_foret_loups"),
            new PostcardSpot("lisiere_de_nuit", Vallons, -140, 920, 15, -500, 1000, 30, "ch_05_foret_loups", phases: Night),
            new PostcardSpot("pont_des_murmures", Vallons, -1497, 440, 12, -1497, 470, 30, "ch_12_col_pont_murmures", weather: new[] { "mist" }),
            new PostcardSpot("vignes_aux_vendanges", Vallons, -1250, -680, 15, -1330, -705, 30, "ch_04_chateau_coteaux", seasons: new[] { "autumn" }),
            // Le lac.
            new PostcardSpot("lac_sous_la_lune", Vallons, 3, -875, 12, 180, -1230, 25, "ch_08_marais_lac", phases: Night),
            new PostcardSpot("rives_au_crepuscule", Vallons, 400, -700, 15, 400, -1000, 30, "ch_08_marais_lac", phases: Dusk),
            // La mine, le fort, les terres grises.
            new PostcardSpot("gradins_de_la_carriere", Vallons, 1010, 230, 15, 1010, 330, 35, "ch_09_carriere_mine"),
            new PostcardSpot("fort_au_couchant", Vallons, 1181, 905, 12, 1200, 995, 30, "ch_10_fort_bandits", phases: Dusk),
            new PostcardSpot("pierres_levees", Vallons, 1500, -625, 15, 1565, -625, 30, "ch_11_terres_seuil", phases: Night),
            new PostcardSpot("terres_grises_sous_l_orage", Vallons, 1300, -560, 15, 1700, -600, 35, "ch_11_terres_seuil", weather: new[] { "storm" }),
        });

        /// <summary>Le point de vue d'identifiant <paramref name="id"/>, ou null.</summary>
        public static PostcardSpot? Of(string id)
        {
            foreach (PostcardSpot s in All) if (s.Id == id) return s;
            return null;
        }

        /// <summary>Le premier point de vue (ordre de l'album) de la zone <paramref name="zone"/> dont <paramref name="at"/> est à portée, ou null.</summary>
        public static PostcardSpot? At(string zone, GroundVector at)
        {
            foreach (PostcardSpot s in All)
            {
                if (s.Zone != zone) continue;
                long dx = checked(at.X.Raw - s.Position.X.Raw), dz = checked(at.Z.Raw - s.Position.Z.Raw);
                long r = checked(s.Radius * Fixed.Scale);
                if (checked(dx * dx + dz * dz) <= checked(r * r)) return s;
            }
            return null;
        }

        /// <summary>
        /// Cosinus d'un écart de <paramref name="degrees"/> degrés, en millièmes, pour les écarts permis (multiples de 5, de 10 à 45) ; -1
        /// pour un autre écart. Une table, pas de calcul flottant.
        /// </summary>
        public static int ConeCos(int degrees) => degrees switch
        {
            10 => 985,
            15 => 966,
            20 => 940,
            25 => 906,
            30 => 866,
            35 => 819,
            40 => 766,
            45 => 707,
            _ => -1,
        };

        /// <summary>Le vecteur ramené à des composantes de -1 000 à 1 000 (même direction) ; (0, 0) pour un vecteur nul.</summary>
        private static (long X, long Z) Unit(long x, long z)
        {
            long m = Math.Max(Math.Abs(x), Math.Abs(z));
            if (m == 0) return (0, 0);
            // |x| et |z| sont au plus m : chaque produit tient (m vient d'un Fixed de la carte, bien sous 2^53).
            return (checked(x * 1000) / m, checked(z * 1000) / m);
        }

        /// <summary>
        /// La vue <paramref name="aim"/> (direction au sol, sa longueur ne compte pas), prise depuis <paramref name="at"/>, cadre la cible du point
        /// de vue : l'angle entre elle et la direction de la cible est au plus le cône. Calcul entier : produit scalaire positif et
        /// (a·t)² × 1 000² ≥ |a|² |t|² × cos²(cône), composantes ramenées à ±1 000 (aucun débordement : au plus 4 × 10^18).
        /// </summary>
        public static bool Aimed(PostcardSpot spot, GroundVector at, GroundVector aim)
        {
            if (spot is null) throw new ArgumentNullException(nameof(spot));
            (long ax, long az) = Unit(aim.X.Raw, aim.Z.Raw);
            (long tx, long tz) = Unit(checked(spot.Target.X.Raw - at.X.Raw), checked(spot.Target.Z.Raw - at.Z.Raw));
            if ((ax == 0 && az == 0) || (tx == 0 && tz == 0)) return false;
            long dot = checked(ax * tx + az * tz);
            if (dot <= 0) return false;
            long na = checked(ax * ax + az * az), nt = checked(tx * tx + tz * tz);
            long c = ConeCos(spot.Cone);
            return AimedExact(dot, na, nt, c);
        }

        // (a·t)² × 10^6 ≥ |a|² |t|² c² : (a·t)² ≤ 4 × 10^12, donc le membre de gauche ≤ 4 × 10^18 ; |a|² |t|² ≤ 4 × 10^12 et c² ≤ 10^6.
        private static bool AimedExact(long dot, long na, long nt, long c) =>
            checked(dot * dot * 1_000_000L) >= checked(checked(na * nt) * c * c);

        /// <summary>
        /// Règle pure de la carte postale : la photo prise depuis <paramref name="at"/>, vue <paramref name="aim"/>, au point de vue
        /// <paramref name="spot"/>, au moment <paramref name="phase"/>, par le temps <paramref name="weather"/>, à la saison
        /// <paramref name="season"/> (sous terre ou à l'intérieur, <paramref name="sheltered"/>, le temps ne compte pas). Le premier motif qui
        /// manque, dans l'ordre : place, sens, moment, saison, temps.
        /// </summary>
        public static PostcardRefusal Check(PostcardSpot spot, GroundVector at, GroundVector aim, DayPhase phase, WeatherKind weather, int season, bool sheltered)
        {
            if (spot is null) throw new ArgumentNullException(nameof(spot));
            if (At(spot.Zone, at) != spot) return PostcardRefusal.NoViewpoint;
            if (!Aimed(spot, at, aim)) return PostcardRefusal.WrongDirection;
            if (spot.Phases.Count > 0 && !Contains(spot.Phases, Discoveries.PhaseId(phase))) return PostcardRefusal.WrongMoment;
            if (spot.Seasons.Count > 0 && !Contains(spot.Seasons, SeasonCalendar.Id((Season)season))) return PostcardRefusal.WrongSeason;
            if (spot.Weather.Count > 0 && !sheltered)
            {
                bool any = false;
                foreach (string w in spot.Weather) any |= WorldWeather.Matches(weather, w);
                if (!any) return PostcardRefusal.WrongWeather;
            }
            return PostcardRefusal.None;
        }

        private static bool Contains(IReadOnlyList<string> list, string value)
        {
            foreach (string s in list) if (s == value) return true;
            return false;
        }
    }
}
