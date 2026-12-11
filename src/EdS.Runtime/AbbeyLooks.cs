using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Domain.Space;

namespace EdS.Runtime
{
    /// <summary>V3.15.1 : ce que dessine un obstacle de l'abbaye en ruine des Vallons (surface).</summary>
    public enum AbbeyPiece
    {
        /// <summary>Rien de propre à l'abbaye.</summary>
        None = 0,
        /// <summary>Mur de la nef (« eboulement_ruine_nef_…_abbaye ») : pans à fenêtre en ogive et pans effondrés.</summary>
        NaveWall = 1,
        /// <summary>Chevet du chœur (« eboulement_ruine_choeur_abbaye ») : la grande verrière entre deux pans de nef.</summary>
        Choir = 2,
        /// <summary>Reste de la façade ouest (« eboulement_ruine_facade_…_abbaye »), de part et d'autre du portail.</summary>
        Facade = 3,
        /// <summary>Galerie du cloître (« eboulement_ruine_cloitre_abbaye_… ») : arcades debout et arcades effondrées.</summary>
        Cloister = 4,
        /// <summary>Mur du dortoir (« eboulement_ruine_dortoir_…_abbaye ») : pans à deux niveaux et pans effondrés.</summary>
        Dormitory = 5,
        /// <summary>Mur d'enceinte (« eboulement_ruine_enceinte_…_abbaye ») : pans debout et pans écroulés.</summary>
        Enclosure = 6,
        /// <summary>Tour de la porterie (« tour_porterie_abbaye_… »).</summary>
        GateTower = 7,
        /// <summary>Statue du cloître (« bloc_statue_abbaye_… »), deux variantes : encore debout, ou brisée (un torse sans tête sur son socle).</summary>
        Statue = 8,
        /// <summary>Muret du jardin (« haie_jardin_abbaye_… ») : il garde son muret de pierres sèches (aucun modèle du kit).</summary>
        Garden = 9,
    }

    /// <summary>
    /// V3.15.1 : un module du kit posé sur un obstacle de l'abbaye : le modèle, son rang le long du mur, le rectangle au sol qu'il remplit
    /// exactement (m, aligné sur les axes), sa hauteur (m) et son lacet (degrés : 0 ou 180 pour un pan de mur, un quart de tour pour une
    /// statue ou une tour).
    /// </summary>
    public readonly struct AbbeyModule
    {
        public AbbeyModule(string model, int index, double minX, double minZ, double maxX, double maxZ, double height, double yaw)
        {
            Model = model;
            Index = index;
            MinX = minX;
            MinZ = minZ;
            MaxX = maxX;
            MaxZ = maxZ;
            Height = height;
            Yaw = yaw;
        }

        public string Model { get; }
        public int Index { get; }
        public double MinX { get; }
        public double MinZ { get; }
        public double MaxX { get; }
        public double MaxZ { get; }
        public double Height { get; }
        public double Yaw { get; }

        /// <summary>Centre du module : c'est lui qui dit quelle vue le pose (la zone sous sa fenêtre, la case au-dehors).</summary>
        public double X => (MinX + MaxX) / 2;
        public double Z => (MinZ + MaxZ) / 2;
    }

    /// <summary>
    /// V3.15.1 (essai complet du 10 décembre 2026, défaut 3 : « l'abbaye n'est que des rangées de rochers blancs et quelques poteaux sombres ;
    /// ni nef, ni murs, ni cloître reconnaissables ») : l'habit de l'abbaye en ruine des Vallons (V2.35), sans Unity. Chaque obstacle de
    /// l'abbaye prend une pièce par son identifiant (<see cref="PieceFor"/>) ; un mur est une suite de modules du kit (douze modèles Tripo,
    /// <see cref="Models"/>, cherchés dans <see cref="AssetFolder"/>) posés bout à bout le long de son grand axe, sans trou ni débord
    /// (<see cref="Modules"/>) : variante (debout ou effondrée), sens et hauteur de chacun sont tirés de l'identifiant de l'obstacle et du
    /// rang du module, donc les mêmes d'une partie, d'une machine et d'une vue à l'autre. Si un modèle manque, Unity garde l'habit d'avant
    /// (paroi de rochers, tour de guet, rocher). Affichage seulement : aucun obstacle, aucune règle, aucune donnée du moteur ne change ; le
    /// reflet de l'abbaye dans l'Envers garde ses propres pièces (<see cref="EnversLieux"/>).
    /// </summary>
    public static class AbbeyLooks
    {
        /// <summary>Dossier des modèles dans Unity (<c>Resources/Abbaye/&lt;nom&gt;</c>).</summary>
        public const string Folder = "Abbaye/";

        /// <summary>Dossier des modèles dans le projet Unity : <c>&lt;nom&gt;.fbx</c>, <c>&lt;nom&gt;_couleur.jpg</c>, <c>&lt;nom&gt;_normale.png</c> à plat.</summary>
        public const string AssetFolder = "Assets/EdS/Modeles/Resources/Abbaye";

        public const string NaveWallModel = "mur_nef_abbaye", FallenWallModel = "mur_effondre_abbaye", ChoirModel = "choeur_abbaye",
            FacadeModel = "facade_abbaye", ArcadeModel = "arcade_cloitre_abbaye", FallenArcadeModel = "arcade_effondree_abbaye",
            StatueModel = "statue_debout_abbaye", FallenStatueModel = "statue_brisee_abbaye", EnclosureModel = "enceinte_abbaye",
            FallenEnclosureModel = "enceinte_ecroulee_abbaye", GateTowerModel = "tour_porterie_abbaye", DormitoryModel = "mur_dortoir_abbaye";

        /// <summary>Les douze modèles du kit, dans l'ordre des fiches de l'atelier (A01 à A12, <c>scripts/atelier/kit_abbaye_fiches.json</c>).</summary>
        public static readonly IReadOnlyList<string> Models = Array.AsReadOnly(new[]
        {
            NaveWallModel, FallenWallModel, ChoirModel, FacadeModel, ArcadeModel, FallenArcadeModel, StatueModel, FallenStatueModel,
            EnclosureModel, FallenEnclosureModel, GateTowerModel, DormitoryModel,
        });

        /// <summary>
        /// Taille de chaque modèle fini (long côté, épaisseur, hauteur, en mètres), celle de sa fiche (<c>kit_abbaye_fiches.json</c>,
        /// mesurée après la finition de l'atelier, <c>scripts/atelier/kit_abbaye.py</c>).
        /// </summary>
        private static readonly Dictionary<string, (double Long, double Short, double Height)> Sizes = new Dictionary<string, (double, double, double)>
        {
            [NaveWallModel] = (8.0, 1.2, 11.0),
            [FallenWallModel] = (8.0, 1.2, 3.6),
            [ChoirModel] = (12.0, 1.4, 15.5),
            [FacadeModel] = (4.2, 1.2, 13.0),
            [ArcadeModel] = (10.0, 1.0, 4.0),
            [FallenArcadeModel] = (10.0, 1.0, 3.4),
            [StatueModel] = (1.0, 1.0, 2.2),
            [FallenStatueModel] = (1.0, 1.0, 1.8),
            [EnclosureModel] = (9.0, 1.2, 2.5),
            [FallenEnclosureModel] = (9.0, 1.2, 1.9),
            [GateTowerModel] = (4.4, 4.4, 7.5),
            [DormitoryModel] = (5.0, 1.0, 7.0),
        };

        /// <summary>Taille de la fiche du modèle <paramref name="model"/> (long côté, épaisseur, hauteur, m) ; nulle pour un nom inconnu.</summary>
        public static (double Long, double Short, double Height) SizeOf(string? model) =>
            model != null && Sizes.TryGetValue(model, out var size) ? size : (0.0, 0.0, 0.0);

        private static readonly (string Prefix, AbbeyPiece Piece)[] Prefixes =
        {
            ("eboulement_ruine_nef_", AbbeyPiece.NaveWall),
            ("eboulement_ruine_choeur_", AbbeyPiece.Choir),
            ("eboulement_ruine_facade_", AbbeyPiece.Facade),
            ("eboulement_ruine_cloitre_", AbbeyPiece.Cloister),
            ("eboulement_ruine_dortoir_", AbbeyPiece.Dormitory),
            ("eboulement_ruine_enceinte_", AbbeyPiece.Enclosure),
            ("tour_porterie_", AbbeyPiece.GateTower),
            ("bloc_statue_", AbbeyPiece.Statue),
            ("haie_jardin_", AbbeyPiece.Garden),
        };

        /// <summary>
        /// Pièce de l'obstacle <paramref name="id"/> : par le début de son identifiant, s'il porte le mot « abbaye » (« …_abbaye » ou
        /// « …_abbaye_3 ») ; <see cref="AbbeyPiece.None"/> pour tout autre (les ruines et les tours d'ailleurs gardent leur habit).
        /// </summary>
        public static AbbeyPiece PieceFor(string? id)
        {
            if (string.IsNullOrEmpty(id)) return AbbeyPiece.None;
            string key = id!;
            if (!("_" + key + "_").Contains("_abbaye_")) return AbbeyPiece.None;
            foreach ((string prefix, AbbeyPiece piece) in Prefixes)
                if (key.StartsWith(prefix, StringComparison.Ordinal)) return piece;
            return AbbeyPiece.None;
        }

        /// <summary>
        /// La pièce est-elle habillée par des modèles du kit ? Non pour le muret du jardin, qui garde son muret de pierres sèches, ni pour
        /// <see cref="AbbeyPiece.None"/>.
        /// </summary>
        public static bool HasModels(AbbeyPiece piece) => piece != AbbeyPiece.None && piece != AbbeyPiece.Garden;

        /// <summary>Modèle debout puis modèle effondré d'une pièce (le même deux fois pour une pièce sans variante effondrée) ; null sans modèle.</summary>
        public static (string Standing, string Fallen)? ModelsFor(AbbeyPiece piece) => piece switch
        {
            AbbeyPiece.NaveWall => (NaveWallModel, FallenWallModel),
            AbbeyPiece.Choir => (ChoirModel, ChoirModel),
            AbbeyPiece.Facade => (FacadeModel, FacadeModel),
            AbbeyPiece.Cloister => (ArcadeModel, FallenArcadeModel),
            AbbeyPiece.Dormitory => (DormitoryModel, FallenWallModel),
            AbbeyPiece.Enclosure => (EnclosureModel, FallenEnclosureModel),
            AbbeyPiece.GateTower => (GateTowerModel, GateTowerModel),
            AbbeyPiece.Statue => (StatueModel, FallenStatueModel),
            _ => ((string, string)?)null,
        };

        /// <summary>Part (sur 100) des modules effondrés le long d'un mur : la nef reste surtout debout (on doit la reconnaître), l'enceinte est la plus écroulée.</summary>
        public static int FallenShare(AbbeyPiece piece) => piece switch
        {
            AbbeyPiece.NaveWall => 25,
            AbbeyPiece.Cloister => 38,
            AbbeyPiece.Dormitory => 35,
            AbbeyPiece.Enclosure => 45,
            _ => 0,
        };

        /// <summary>Un module de plus de 3 m de haut cache le héros : il est enregistré comme occulteur (fondu ou coupé comme les autres murs).</summary>
        public static bool Occludes(string? model) => SizeOf(model).Height >= OccluderHeight;

        public const double OccluderHeight = 3.0;

        /// <summary>
        /// Pas des modules le long d'un mur, selon la machine : sur un téléphone, chaque module est allongé d'environ 40 % pour en poser
        /// moins (les modules remplissent ensuite l'emprise exactement) ; le PC modeste et le PC fort gardent la longueur de la fiche.
        /// </summary>
        public static double Pitch(DeviceTier tier) => tier == DeviceTier.Phone ? 1.4 : 1.0;

        /// <summary>Au plus tant de modules par obstacle (le mur nord de l'enceinte, 170 m, en demande 19).</summary>
        public const int MaxModules = 48;

        /// <summary>La hauteur d'un module de mur varie de ± cette part autour de celle de sa fiche (crête irrégulière d'un module à l'autre).</summary>
        public const double HeightJitter = 0.06;

        /// <summary>
        /// Il faut au moins cette longueur de mur (m) de chaque côté de la grande verrière pour l'encadrer de pans de nef ; sinon le chevet
        /// est d'une seule pièce.
        /// </summary>
        public const double ChoirSideMin = 4.0;

        /// <summary>
        /// Les modules de l'obstacle <paramref name="id"/> d'emprise <paramref name="points"/> (m), dans l'ordre de leur rang : vide pour un
        /// obstacle sans modèle du kit (<see cref="HasModels"/>) ou une emprise vide. Un mur (nef, cloître, dortoir, enceinte) est découpé le
        /// long de son grand axe en modules égaux, au plus près de la longueur de la fiche (arrondi de la longueur sur le pas, au moins 1, au
        /// plus <see cref="MaxModules"/>) : ils couvrent le rectangle de l'emprise exactement, sans trou, sans chevauchement, sans débord.
        /// Le chevet du chœur porte la grande verrière en son milieu, entre des pans de nef ; la façade, la tour et la statue sont d'une
        /// seule pièce. Variante, sens et hauteur de chaque module : <see cref="Fallen"/>, <see cref="Flip"/>, <see cref="HeightOf"/>.
        /// </summary>
        public static IReadOnlyList<AbbeyModule> Modules(string? id, IReadOnlyList<(double X, double Z)> points, DeviceTier tier = DeviceTier.Full)
        {
            var result = new List<AbbeyModule>();
            AbbeyPiece piece = PieceFor(id);
            if (!HasModels(piece) || points is null || points.Count == 0) return result;
            string key = id!;
            double x0 = points.Min(p => p.X), x1 = points.Max(p => p.X), z0 = points.Min(p => p.Z), z1 = points.Max(p => p.Z);
            if (!(x1 > x0) || !(z1 > z0)) return result;
            bool alongX = x1 - x0 >= z1 - z0;
            double a0 = alongX ? x0 : z0, a1 = alongX ? x1 : z1;
            var models = ModelsFor(piece)!.Value;
            switch (piece)
            {
                case AbbeyPiece.Statue:
                    string statue = FallenStatue(key) ? models.Fallen : models.Standing;
                    result.Add(new AbbeyModule(statue, 0, x0, z0, x1, z1, SizeOf(statue).Height, 90.0 * StyleRules.Variant(key + "/lacet", 4)));
                    break;
                case AbbeyPiece.GateTower:
                    result.Add(new AbbeyModule(models.Standing, 0, x0, z0, x1, z1, SizeOf(models.Standing).Height, 90.0 * StyleRules.Variant(key + "/lacet", 4)));
                    break;
                case AbbeyPiece.Facade:
                    // Le reste de façade n'est pas étiré au-delà de FacadeStretch : sur une emprise plus longue, il se tient du côté du portail.
                    double span = Math.Min(a1 - a0, SizeOf(FacadeModel).Long * FacadeStretch);
                    double f0 = PortalAtLowEnd(key) ? a0 : a1 - span, f1 = f0 + span;
                    result.Add(alongX ? new AbbeyModule(FacadeModel, 0, f0, z0, f1, z1, SizeOf(FacadeModel).Height, 0)
                        : new AbbeyModule(FacadeModel, 0, x0, f0, x1, f1, SizeOf(FacadeModel).Height, 0));
                    break;
                case AbbeyPiece.Choir:
                    double window = SizeOf(ChoirModel).Long, side = (a1 - a0 - window) / 2;
                    if (side < ChoirSideMin)
                    {
                        result.Add(new AbbeyModule(ChoirModel, 0, x0, z0, x1, z1, SizeOf(ChoirModel).Height, 0));
                        break;
                    }
                    Run(result, key, AbbeyPiece.NaveWall, a0, a0 + side, alongX, x0, z0, x1, z1, tier, false);
                    double b0 = a0 + side, b1 = a1 - side;
                    result.Add(alongX ? new AbbeyModule(ChoirModel, result.Count, b0, z0, b1, z1, SizeOf(ChoirModel).Height, 0)
                        : new AbbeyModule(ChoirModel, result.Count, x0, b0, x1, b1, SizeOf(ChoirModel).Height, 0));
                    Run(result, key, AbbeyPiece.NaveWall, a1 - side, a1, alongX, x0, z0, x1, z1, tier, false);
                    break;
                default:
                    Run(result, key, piece, a0, a1, alongX, x0, z0, x1, z1, tier, true);
                    break;
            }
            return result;
        }

        /// <summary>Une suite de modules de mur de <paramref name="a0"/> à <paramref name="a1"/> le long du grand axe, ajoutée à <paramref name="result"/>.</summary>
        private static void Run(List<AbbeyModule> result, string key, AbbeyPiece piece, double a0, double a1, bool alongX, double x0, double z0, double x1, double z1,
            DeviceTier tier, bool ruined)
        {
            var models = ModelsFor(piece)!.Value;
            double length = a1 - a0, step = SizeOf(models.Standing).Long * Pitch(tier);
            int n = (int)Math.Max(1, Math.Min(MaxModules, Math.Round(length / step, MidpointRounding.AwayFromZero)));
            // Jamais un mur tout effondré : s'ils le sont tous, celui que désigne l'identifiant reste debout.
            int first = result.Count, kept = -1;
            if (ruined && Enumerable.Range(0, n).All(i => Fallen(key, piece, first + i))) kept = first + StyleRules.Variant(key + "/debout", n);
            for (int i = 0; i < n; i++)
            {
                int index = first + i;
                double b0 = a0 + length * i / n, b1 = i + 1 == n ? a1 : a0 + length * (i + 1) / n;
                string model = ruined && index != kept && Fallen(key, piece, index) ? models.Fallen : models.Standing;
                double height = HeightOf(key, model, index) * Squat(model, b1 - b0), yaw = Flip(key, index) ? 180.0 : 0.0;
                result.Add(alongX ? new AbbeyModule(model, index, b0, z0, b1, z1, height, yaw) : new AbbeyModule(model, index, x0, b0, x1, b1, height, yaw));
            }
        }

        /// <summary>Le module de rang <paramref name="index"/> de l'obstacle est-il effondré ? Tiré de l'identifiant et du rang (<see cref="FallenShare"/>).</summary>
        public static bool Fallen(string id, AbbeyPiece piece, int index) => StyleRules.Variant(id + "/" + index, 100) < FallenShare(piece);

        /// <summary>Le module est-il retourné d'un demi-tour (ses deux faces et ses deux bouts échangés) ? Tiré de l'identifiant et du rang.</summary>
        public static bool Flip(string id, int index) => StyleRules.Variant(id + "/" + index + "/sens", 2) == 1;

        /// <summary>Hauteur (m) du module de rang <paramref name="index"/> : celle de la fiche du modèle, à ± <see cref="HeightJitter"/> près.</summary>
        public static double HeightOf(string id, string model, int index) =>
            SizeOf(model).Height * (1.0 - HeightJitter + 2 * HeightJitter * StyleRules.Variant(id + "/" + index + "/haut", 101) / 100.0);

        /// <summary>
        /// Un pan effondré posé sur un module plus court que sa fiche (le mur effondré de 8 m sur les modules de 5 m du dortoir) est abaissé
        /// d'autant, au plus d'un quart : il garde ses proportions au lieu de devenir un pan étroit et haut. Un pan debout garde sa hauteur
        /// (la crête d'un mur reste à son niveau).
        /// </summary>
        public static double Squat(string model, double length)
        {
            if (model != FallenWallModel && model != FallenEnclosureModel) return 1.0;
            double sheet = SizeOf(model).Long;
            return sheet > 0 ? Math.Max(0.75, Math.Min(1.0, length / sheet)) : 1.0;
        }

        /// <summary>
        /// Les statues du cloître alternent : celle dont l'identifiant finit par un nombre pair est brisée (un torse sans tête sur son
        /// socle), l'autre encore debout ; sans nombre, le tirage de l'identifiant décide.
        /// </summary>
        public static bool FallenStatue(string id)
        {
            string key = id ?? string.Empty;
            int cut = key.LastIndexOf('_');
            if (cut >= 0 && cut + 1 < key.Length && key.Skip(cut + 1).All(c => c >= '0' && c <= '9') && key.Length - cut - 1 <= 9)
                return int.Parse(key.Substring(cut + 1), System.Globalization.CultureInfo.InvariantCulture) % 2 == 0;
            return StyleRules.Variant(key + "/statue", 2) == 1;
        }

        /// <summary>Le reste de façade est allongé au plus de cette part par rapport à sa fiche.</summary>
        public const double FacadeStretch = 1.25;

        /// <summary>
        /// Le portail de la façade ouest s'ouvre entre ses deux restes : au sud du reste nord (« …_nord_… » : vers les petites coordonnées de
        /// son grand axe), au nord du reste sud. Le modèle se tient de ce côté de l'emprise.
        /// </summary>
        public static bool PortalAtLowEnd(string id) => ("_" + (id ?? string.Empty) + "_").Contains("_nord_");

        /// <summary>
        /// Revue Codex de la PR #353 : la vue de la zone pose tous les modules dont le centre est sous sa fenêtre peinte
        /// (<paramref name="covered"/> : la fenêtre de la session et sa marge, <c>SpaceView.Covered</c>), les cases aucun. Or la session ne
        /// reçoit que les obstacles qui touchent sa fenêtre sans marge (<see cref="AdventureMap.WindowOf"/>) : voici les modules sous
        /// <paramref name="covered"/> des obstacles de l'aire entière (<paramref name="whole"/>) absents de la session
        /// (<paramref name="session"/>), que la zone pose d'après l'aire entière ; sans eux, les tours de la porterie manquaient (secteur s14_07).
        /// Dans l'ordre de l'aire, puis des modules.
        /// </summary>
        public static IReadOnlyList<(string Obstacle, AbbeyModule Module)> BeyondSession(IEnumerable<SpaceObstacle> whole,
            IEnumerable<SpaceObstacle> session, (double MinX, double MinZ, double MaxX, double MaxZ) covered, DeviceTier tier = DeviceTier.Full)
        {
            if (whole is null) throw new ArgumentNullException(nameof(whole));
            if (session is null) throw new ArgumentNullException(nameof(session));
            var present = new HashSet<string>(session.Select(o => o.Id), StringComparer.Ordinal);
            var result = new List<(string, AbbeyModule)>();
            foreach (SpaceObstacle o in whole)
            {
                if (present.Contains(o.Id) || !HasModels(PieceFor(o.Id))) continue;
                var points = o.Points.Select(p => (X: p.X.Raw / 10000.0, Z: p.Z.Raw / 10000.0)).ToList();
                foreach (AbbeyModule m in Modules(o.Id, points, tier))
                    if (Inside(m, covered.MinX, covered.MinZ, covered.MaxX, covered.MaxZ)) result.Add((o.Id, m));
            }
            return result;
        }

        /// <summary>Le centre du module est-il dans le rectangle donné (bords compris) ? La zone pose ceux de sa fenêtre, les cases les autres.</summary>
        public static bool Inside(AbbeyModule module, double minX, double minZ, double maxX, double maxZ) =>
            module.X >= minX && module.X <= maxX && module.Z >= minZ && module.Z <= maxZ;

        /// <summary>
        /// Nom du modèle du kit (<see cref="Models"/>) du fichier <paramref name="path"/>, ou null : autre dossier, sous-dossier, autre
        /// extension que .fbx (casse ignorée) ou nom inconnu.
        /// </summary>
        public static string? NameOf(string? path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            string p = path!.Replace('\\', '/');
            if (!p.StartsWith(AssetFolder + "/", StringComparison.Ordinal)) return null;
            string file = p.Substring(AssetFolder.Length + 1);
            if (file.IndexOf('/') >= 0 || !file.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) return null;
            string name = file.Substring(0, file.Length - 4);
            return Models.Contains(name) ? name : null;
        }
    }
}
