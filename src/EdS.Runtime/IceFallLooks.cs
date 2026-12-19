using System;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.23.17 : la place de la cascade de glace sculptée devant sa falaise (<see cref="IceFallLooks.Pose"/>) : centre de son pied (m),
    /// lacet (degrés autour de la verticale, sens de Unity : à 0, la face de glace du modèle regarde vers +z), et la taille qu'elle prend
    /// (largeur le long de la falaise, hauteur, épaisseur vers le large ; m). Son pied est à <see cref="IceFallLooks.Sink"/> m sous la
    /// surface de l'eau au pied de la chute.
    /// </summary>
    public readonly struct IceFallPose
    {
        public IceFallPose(double x, double z, double yaw, double width, double height, double depth)
        {
            X = x;
            Z = z;
            Yaw = yaw;
            Width = width;
            Height = height;
            Depth = depth;
        }

        public double X { get; }
        public double Z { get; }
        public double Yaw { get; }
        public double Width { get; }
        public double Height { get; }
        public double Depth { get; }
    }

    /// <summary>
    /// V3.23.17 (décision de Damien du 18 décembre 2026, 0 h 22 : « oui à la dépense » pour un modèle Tripo de cascade de glace) : la chute
    /// du dehors, une fois prise par la glace (le rideau de glace de <see cref="FrozenFallLooks.CurtainShown"/>), prend le modèle sculpté
    /// <see cref="Model"/> (rideaux de glace ridés, stalactites, pied de colonnes soudées, adossé à un pan de roche) à la place des formes
    /// simples du V3.23.15 (rideau, colonnes, dôme). Pendant que la glace se forme (gel sous <see cref="FrozenFallLooks.CurtainFrom"/>), les
    /// colonnes simples s'allongent comme avant, la nappe d'eau coule encore. Sans le modèle (fichier absent, matières pas encore posées),
    /// les formes simples restent : rien ne change par rapport au V3.23.15. Le rideau d'eau de la grotte, vu de dedans, garde les formes
    /// simples (le modèle est fait pour être vu de face). Le bassin au pied ne gèle pas (seul le lac gèle : décisions du 20 novembre et du
    /// 18 décembre 2026). Affichage seulement, déterministe.
    /// </summary>
    public static class IceFallLooks
    {
        /// <summary>Dossier du modèle dans Unity (<c>Resources/Cascade/&lt;nom&gt;</c>) et dans le projet.</summary>
        public const string Folder = "Cascade/";

        public const string AssetFolder = "Assets/EdS/Modeles/Resources/Cascade";

        /// <summary>Le modèle (<c>cascade_glace.fbx</c>, <c>_couleur.jpg</c>, <c>_normale.png</c>), fiche G01 de <c>scripts/atelier/cascade</c>.</summary>
        public const string Model = "cascade_glace";

        /// <summary>
        /// Taille du modèle fini (largeur au sol sur X, épaisseur, hauteur ; m), mesurée par l'atelier (<c>scripts/atelier/cascade/mesures.json</c>) :
        /// Tripo respecte mal les proportions, la règle suit le modèle reçu.
        /// </summary>
        public static readonly (double Long, double Short, double Height) ModelSize = (6.47, 6.07, 11.02);

        /// <summary>
        /// V3.23.21 (essai de Damien du 18 décembre 2026 : la cascade paraissait un peu étroite) : part de la largeur du modèle (ses bornes
        /// sur X) que prend le rideau de glace lui-même à mi-hauteur, mesurée sur la planche de contrôle (<c>docs/cartes/kit_cascade_glace.jpg</c>,
        /// vue de face : environ 0,58) ; le reste, ce sont les blocs de glace du pied et le pan de roche du dos, plus larges que le rideau.
        /// </summary>
        public const double CurtainShare = 0.6;

        /// <summary>
        /// V3.23.21 : teinte posée sur la matière de la cascade (multipliée par sa texture, qui rend blanc-gris en jeu) : un bleu glacé pâle,
        /// rouge 0,78, vert 0,89, bleu 1. Affichage seulement.
        /// </summary>
        public static readonly (double R, double G, double B) Tint = (0.78, 0.89, 1.0);

        /// <summary>Le pied du modèle s'enfonce de tant (m) sous la surface de l'eau (aucun jour sous la glace).</summary>
        public const double Sink = 0.25;

        /// <summary>
        /// La cascade de glace sculptée se montre à la place des formes simples : le modèle est là (<paramref name="hasModel"/>) et la
        /// chute est prise (gel <paramref name="freeze"/> arrondi d'au moins <see cref="FrozenFallLooks.CurtainFrom"/>).
        /// </summary>
        public static bool Shown(double freeze, bool hasModel) => hasModel && FrozenFallLooks.CurtainShown(freeze);

        /// <summary>
        /// V3.23.21 : largeur (m) de la nappe d'eau d'été de <paramref name="fall"/> à mi-hauteur de la chute : la nappe tombe en parabole
        /// (hauteur <c>Lip × (1 − t²)</c>, <see cref="WaterfallLooks.Sheet"/>), la mi-hauteur est à t = √½, où elle s'est élargie de
        /// <see cref="WaterfallLooks.Widen"/> × √½ (le V3.23.17 prenait t = ½, aux trois quarts de la hauteur).
        /// </summary>
        public static double SheetWidthAtMidHeight(Waterfall fall) => fall.Width * (1 + WaterfallLooks.Widen * Math.Sqrt(0.5));

        /// <summary>
        /// Place de la cascade de glace devant la chute <paramref name="fall"/> : tournée vers le large ; V3.23.21 : son rideau de glace
        /// (<see cref="CurtainShare"/> de la largeur du modèle) a la largeur de la nappe à mi-hauteur (<see cref="SheetWidthAtMidHeight"/> ;
        /// au V3.23.17, c'était tout le modèle, pied et roche compris : le rideau n'en faisait qu'environ 0,6) ; sa hauteur de la lèvre jusqu'à <see cref="Sink"/> m sous l'eau ; son épaisseur suit le modèle
        /// (<paramref name="model"/>) à la plus petite des deux échelles (jamais plus épaisse que le modèle étiré), et l'avant de son pied
        /// arrive au pied de la nappe (le reste, le pan de roche du dos, rentre dans la falaise).
        /// </summary>
        public static IceFallPose Pose(Waterfall fall, (double Long, double Short, double Height) model)
        {
            if (!(model.Long > 0) || !(model.Short > 0) || !(model.Height > 0)) throw new ArgumentOutOfRangeException(nameof(model));
            if (!(fall.Width > 0) || !(fall.Lip > 0)) throw new ArgumentOutOfRangeException(nameof(fall));
            double width = SheetWidthAtMidHeight(fall) / CurtainShare, height = fall.Lip + Sink;
            double depth = model.Short * Math.Min(width / model.Long, height / model.Height);
            double away = fall.Reach - depth / 2;
            double yaw = Math.Atan2(fall.OutX, fall.OutZ) * 180 / Math.PI;
            return new IceFallPose(fall.X + fall.OutX * away, fall.Z + fall.OutZ * away, yaw, width, height, depth);
        }

        /// <summary>
        /// Le nom du modèle du fichier <paramref name="path"/> (<c>Assets/EdS/Modeles/Resources/Cascade/cascade_glace.fbx</c>, casse de
        /// l'extension ignorée), ou null : autre dossier, sous-dossier, autre fichier.
        /// </summary>
        public static string? NameOf(string? path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            string p = path!.Replace('\\', '/');
            if (!p.StartsWith(AssetFolder + "/", StringComparison.Ordinal)) return null;
            string file = p.Substring(AssetFolder.Length + 1);
            if (file.IndexOf('/') >= 0 || !file.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) return null;
            string name = file.Substring(0, file.Length - 4);
            return name == Model ? name : null;
        }
    }
}
