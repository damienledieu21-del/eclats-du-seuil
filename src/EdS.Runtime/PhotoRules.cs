using System;
using System.Collections.Generic;
using System.Globalization;
using EdS.World;

namespace EdS.Runtime
{
    /// <summary>V3.24.3 : filtre de couleur du mode photo (affichage seulement).</summary>
    public enum PhotoFilter
    {
        Natural = 0,
        Warm = 1,
        Cold = 2,
        Sepia = 3,
        BlackWhite = 4,
        Vivid = 5,
        Dream = 6,
    }

    /// <summary>V3.24.3 : pose du héros dans le mode photo (son orientation à l'image ; aucune règle ne change).</summary>
    public enum HeroPose
    {
        /// <summary>Le héros reste comme il était.</summary>
        Natural = 0,

        /// <summary>Le héros regarde l'objectif.</summary>
        FacingCamera = 1,

        /// <summary>Le héros de profil (quart de tour par rapport à l'objectif).</summary>
        Profile = 2,

        /// <summary>Le héros de dos, il regarde ce que regarde l'objectif (le paysage).</summary>
        Horizon = 3,
    }

    /// <summary>V3.24.3 : réglages d'un filtre : saturation et contraste (-100 à 100), exposition (diaphragmes), teinte (RVB 0 à 1), vignette (0 à 1).</summary>
    public readonly struct PhotoGrade
    {
        public PhotoGrade(float saturation, float contrast, float exposure, float red, float green, float blue, float vignette)
        {
            Saturation = saturation;
            Contrast = contrast;
            Exposure = exposure;
            Red = red;
            Green = green;
            Blue = blue;
            Vignette = vignette;
        }

        public float Saturation { get; }
        public float Contrast { get; }
        public float Exposure { get; }
        public float Red { get; }
        public float Green { get; }
        public float Blue { get; }
        public float Vignette { get; }
    }

    /// <summary>
    /// V3.24.3 (décision de Damien du 19 décembre 2026, mode photo et cartes postales) : règles d'affichage du mode photo, sans Unity et testées :
    /// caméra libre bornée autour du héros (distance, hauteur au-dessus du sol et du héros), champ, filtres, poses, profondeur de champ,
    /// noms des fichiers du dossier des photos, messages. Affichage seulement : rien ici ne touche à la partie. Les valeurs sont des
    /// propositions de Claude.
    /// </summary>
    public static class PhotoRules
    {
        /// <summary>Distance au plus entre la caméra et le héros (m, mesurée dans l'espace) : la caméra ne part pas explorer seule.</summary>
        public const double MaxDistance = 12.0;

        /// <summary>Hauteur au moins de la caméra au-dessus du sol (m) : jamais sous le terrain.</summary>
        public const double MinAboveGround = 0.4;

        /// <summary>Hauteur au plus de la caméra au-dessus des pieds du héros (m).</summary>
        public const double MaxAboveHero = 8.0;

        /// <summary>Vitesse de la caméra au clavier (m/s) ; rotation à la souris (degrés par unité) ; champ (degrés).</summary>
        public const double MoveSpeed = 3.5, LookSpeed = 3.0, MinFov = 20.0, MaxFov = 80.0, DefaultFov = 55.0, FovStep = 4.0;

        /// <summary>Inclinaison de la caméra (degrés : positif, vers le bas), bornée.</summary>
        public const double MinPitch = -70.0, MaxPitch = 80.0;

        /// <summary>Dossier des photos, dans le dossier de données du joueur (<c>Application.persistentDataPath</c>), hors de la sauvegarde.</summary>
        public const string Folder = "Photos";

        /// <summary>Les filtres, dans l'ordre de la touche « filtre suivant ».</summary>
        public static IReadOnlyList<PhotoFilter> Filters { get; } = (PhotoFilter[])Enum.GetValues(typeof(PhotoFilter));

        /// <summary>Les poses, dans l'ordre de la touche « pose du héros ».</summary>
        public static IReadOnlyList<HeroPose> Poses { get; } = (HeroPose[])Enum.GetValues(typeof(HeroPose));

        public static PhotoFilter Next(PhotoFilter filter) => (PhotoFilter)(((int)filter + 1) % Filters.Count);

        public static HeroPose Next(HeroPose pose) => (HeroPose)(((int)pose + 1) % Poses.Count);

        /// <summary>Réglages du filtre (« Naturel » : rien ne change).</summary>
        public static PhotoGrade Grade(PhotoFilter filter) => filter switch
        {
            PhotoFilter.Warm => new PhotoGrade(5f, 5f, 0.05f, 1f, 0.9f, 0.76f, 0.2f),
            PhotoFilter.Cold => new PhotoGrade(-5f, 5f, 0f, 0.8f, 0.9f, 1f, 0.2f),
            PhotoFilter.Sepia => new PhotoGrade(-100f, 10f, 0.05f, 1f, 0.84f, 0.62f, 0.35f),
            PhotoFilter.BlackWhite => new PhotoGrade(-100f, 25f, 0f, 1f, 1f, 1f, 0.3f),
            PhotoFilter.Vivid => new PhotoGrade(30f, 15f, 0.1f, 1f, 1f, 1f, 0.15f),
            PhotoFilter.Dream => new PhotoGrade(-15f, -20f, 0.35f, 1f, 0.95f, 1f, 0.4f),
            _ => new PhotoGrade(0f, 0f, 0f, 1f, 1f, 1f, 0f),
        };

        /// <summary>Clé du texte du filtre.</summary>
        public static string FilterKey(PhotoFilter filter) => "text.ui.v3243.filter." + filter.ToString().ToLowerInvariant();

        /// <summary>Clé du texte de la pose.</summary>
        public static string PoseKey(HeroPose pose) => "text.ui.v3243.pose." + pose.ToString().ToLowerInvariant();

        /// <summary>
        /// Orientation du héros pour la pose (degrés, 0 vers +Z, 90 vers +X, comme Unity), ou null : celle du jeu. <paramref name="cameraYaw"/> :
        /// orientation de l'objectif.
        /// </summary>
        public static double? PoseYaw(HeroPose pose, double cameraYaw) => pose switch
        {
            HeroPose.FacingCamera => Wrap(cameraYaw + 180.0),
            HeroPose.Profile => Wrap(cameraYaw + 90.0),
            HeroPose.Horizon => Wrap(cameraYaw),
            _ => (double?)null,
        };

        /// <summary>Angle ramené dans [0, 360).</summary>
        public static double Wrap(double degrees)
        {
            double d = degrees % 360.0;
            return d < 0 ? d + 360.0 : d;
        }

        public static double Pitch(double pitch) => Math.Max(MinPitch, Math.Min(MaxPitch, pitch));

        public static double Fov(double fov) => Math.Max(MinFov, Math.Min(MaxFov, fov));

        /// <summary>
        /// La place voulue de la caméra (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>) ramenée dans ses bornes autour du
        /// héros (pieds en <paramref name="heroX"/>, <paramref name="heroY"/>, <paramref name="heroZ"/>) : au plus <see cref="MaxDistance"/> m
        /// du milieu du corps, au plus <see cref="MaxAboveHero"/> m au-dessus de ses pieds, au moins <see cref="MinAboveGround"/> m au-dessus du
        /// sol sous elle (<paramref name="groundAt"/> ; null : sans relief, le sol est à la hauteur des pieds).
        /// </summary>
        public static (double X, double Y, double Z) Clamp(double x, double y, double z, double heroX, double heroY, double heroZ,
            Func<double, double, double>? groundAt)
        {
            double cy = heroY + 1.0;   // milieu du corps
            double dx = x - heroX, dy = y - cy, dz = z - heroZ;
            double d = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (double.IsNaN(d)) return (heroX, cy, heroZ);
            if (d > MaxDistance)
            {
                double k = MaxDistance / d;
                x = heroX + dx * k;
                y = cy + dy * k;
                z = heroZ + dz * k;
            }
            y = Math.Min(y, heroY + MaxAboveHero);
            double ground = groundAt?.Invoke(x, z) ?? heroY;
            if (double.IsNaN(ground) || double.IsInfinity(ground)) ground = heroY;
            y = Math.Max(y, ground + MinAboveGround);
            return (x, y, z);
        }

        /// <summary>Mise au point de la profondeur de champ : la distance au héros (m), au moins 0,5 m ; flou de 1,5 fois cette distance à 4 fois.</summary>
        public static (double Start, double End) Focus(double distanceToHero)
        {
            double d = Math.Max(0.5, double.IsNaN(distanceToHero) ? 3.0 : distanceToHero);
            return (d * 1.5, d * 4.0);
        }

        /// <summary>Nom du fichier d'une photo, à la date et l'heure locales de la prise (affichage : la seule horloge réelle est celle du joueur).</summary>
        public static string PhotoFile(DateTime taken, int index) =>
            "eclats_" + taken.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + (index > 0 ? "_" + index.ToString(CultureInfo.InvariantCulture) : "") + ".png";

        /// <summary>Nom du fichier de la photo du joueur qui accompagne une carte postale (la dernière prise réussie à ce point de vue).</summary>
        public static string PostcardFile(string viewpoint)
        {
            if (!EdS.Data.Saves.SavedExploration.IsPostcardId(viewpoint)) throw new ArgumentException("Point de vue mal formé.", nameof(viewpoint));
            return "carte_" + viewpoint + ".png";
        }

        /// <summary>Chemin dans <c>Resources</c> (sans extension) de l'illustration d'une carte : une peinture déjà livrée (chargement ou titre).</summary>
        public static string PaintingPath(string painting, DeviceTier tier)
        {
            if (painting is null) throw new ArgumentNullException(nameof(painting));
            string size = MachineTier.Light(tier) ? "1280" : "1920";
            return (painting.StartsWith("titre_", StringComparison.Ordinal) ? "EdsInterface/Titre/" : "EdsInterface/Chargements/") + size + "/" + painting;
        }

        /// <summary>Clé du message d'un refus de photo ou d'ouverture du mode photo (null : aucun message).</summary>
        public static string? RefusalKey(PostcardRefusal refusal) => refusal switch
        {
            PostcardRefusal.Unavailable => "text.ui.v3243.refused.unavailable",
            PostcardRefusal.InCombat => "text.ui.v3243.refused.combat",
            PostcardRefusal.WrongDirection => "text.ui.v3243.refused.direction",
            PostcardRefusal.WrongMoment => "text.ui.v3243.refused.moment",
            PostcardRefusal.WrongSeason => "text.ui.v3243.refused.season",
            PostcardRefusal.WrongWeather => "text.ui.v3243.refused.weather",
            PostcardRefusal.AlbumFull => "text.ui.v3243.refused.full",
            _ => null,
        };
    }
}
