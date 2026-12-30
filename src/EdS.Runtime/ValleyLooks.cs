using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EdS.Domain.Space;

namespace EdS.Runtime
{
    /// <summary>V3.15.4 : ce que dessine une pièce du kit de la vallée, de la cascade et de la forêt des Vallons (<see cref="ValleyLooks"/>).</summary>
    public enum ValleyPiece
    {
        /// <summary>Rien de propre au kit.</summary>
        None = 0,

        /// <summary>Falaise (« falaise… » : collines, crête, cascade) : des pans de roche bout à bout, en deux variantes.</summary>
        Cliff = 1,

        /// <summary>Cabane du pêcheur de la vallée (« maison_cabane_du_pecheur… »).</summary>
        FisherHut = 2,

        /// <summary>Pont suspendu de la vallée (passage « riviere_vallee_pont_suspendu… »), posé quand le passage est ouvert.</summary>
        Bridge = 3,

        /// <summary>Tanière de la meute (« bloc_taniere… ») : la gueule de la tanière au fond du fer à cheval, des rochers moussus sur les côtés.</summary>
        Den = 4,

        /// <summary>Cabane du bûcheron (« maison_cabane_du_bucheron… »).</summary>
        WoodcutterHut = 5,

        /// <summary>Pierre du cercle des druides (« bloc_cercle_des_druides… »), en deux variantes : levée, ou brisée.</summary>
        DruidStone = 6,

        /// <summary>Souche (décor sans obstacle : cour du bûcheron, abords de la tanière, sous-bois).</summary>
        Stump = 7,

        /// <summary>Tronc couché (décor sans obstacle, comme la souche).</summary>
        Log = 8,
    }

    /// <summary>
    /// V3.15.4 : une pièce posée du kit : le modèle, son centre au sol (m), la taille qu'il prend (le long de son grand côté, en travers,
    /// en hauteur ; m), son lacet (degrés autour de la verticale, sens de Unity : à 0, le grand côté du modèle suit x et son avant regarde
    /// vers +z) et ce dont il est enfoncé dans le sol (m).
    /// </summary>
    public readonly struct ValleyProp
    {
        public ValleyProp(string id, string? obstacle, ValleyPiece piece, string model, double x, double z, double along, double across, double height,
            double yaw, double sink, double? lean = null)
        {
            Id = id;
            Lean = lean;
            Obstacle = obstacle;
            Piece = piece;
            Model = model;
            X = x;
            Z = z;
            Along = along;
            Across = across;
            Height = height;
            Yaw = yaw;
            Sink = sink;
        }

        /// <summary>Nom unique de la pièce (l'identifiant de son obstacle, suivi du rang pour un pan de falaise ; un nom de décor sinon).</summary>
        public string Id { get; }

        /// <summary>
        /// V3.29.0 (<see cref="CragLooks"/>) : le pan se couche sur la pente le long de son grand côté (<see cref="CragLooks.Slant"/>), penché en plus de tant
        /// de degrés ; null : debout, comme toute autre pièce.
        /// </summary>
        public double? Lean { get; }

        /// <summary>L'obstacle habillé ; null pour un décor sans obstacle (souche, tronc couché).</summary>
        public string? Obstacle { get; }

        public ValleyPiece Piece { get; }
        public string Model { get; }

        /// <summary>Centre au sol : c'est lui qui dit quelle vue pose la pièce (la zone sous sa fenêtre, la case au-dehors).</summary>
        public double X { get; }
        public double Z { get; }

        /// <summary>Taille le long du grand côté du modèle (m).</summary>
        public double Along { get; }

        /// <summary>Taille en travers (m).</summary>
        public double Across { get; }
        public double Height { get; }
        public double Yaw { get; }
        public double Sink { get; }
    }

    /// <summary>
    /// V3.15.4 (décision de Damien du 10 décembre 2026 : « modèles Tripo… de la vallée, de la forêt ») : l'habit de la vallée, de la cascade
    /// et de la forêt des Loups des Vallons, sans Unity. Chaque obstacle concerné prend une pièce par son identifiant
    /// (<see cref="PieceFor"/>) ; <see cref="Layout"/> donne toutes les pièces de l'aire entière, toujours les mêmes d'une partie, d'une
    /// machine et d'une vue à l'autre : pans de falaise bout à bout le long de chaque falaise (deux variantes, sans trou ni débord), cabanes
    /// la porte vers le sentier, gueule de la tanière au fond du fer à cheval, pierres du cercle des druides tournées vers l'arbre
    /// millénaire (levées ou brisées), et, sans obstacle, souches et troncs couchés (cour du bûcheron, abords de la tanière, sous-bois des
    /// forêts). Le pont suspendu se pose à part, quand son passage est ouvert (<see cref="OpenBridges"/>), et la chute d'eau de la cascade vient de <see cref="WaterfallLooks"/>. Onze modèles Tripo
    /// (<see cref="Models"/>, cherchés dans <see cref="AssetFolder"/>). La vue de la zone pose les pièces dont le centre est sous sa fenêtre
    /// peinte (<see cref="ForZone"/>), les cases les autres (<see cref="ForCell"/>) : ni double, ni manque. Si un modèle d'une pièce manque,
    /// Unity garde l'habit d'avant (paroi de rochers, maison du catalogue, rocher). Affichage seulement : aucun obstacle, aucune règle,
    /// aucune donnée du moteur ne change ; rien dans l'Envers.
    /// </summary>
    public static class ValleyLooks
    {
        /// <summary>Dossier des modèles dans Unity (<c>Resources/Vallee/&lt;nom&gt;</c>).</summary>
        public const string Folder = "Vallee/";

        /// <summary>Dossier des modèles dans le projet Unity : <c>&lt;nom&gt;.fbx</c>, <c>&lt;nom&gt;_couleur.jpg</c>, <c>&lt;nom&gt;_normale.png</c> à plat.</summary>
        public const string AssetFolder = "Assets/EdS/Modeles/Resources/Vallee";

        public const string CliffModel = "falaise_vallee", ScreeCliffModel = "falaise_eboulis_vallee", FisherHutModel = "cabane_pecheur_vallee",
            BridgeModel = "pont_suspendu_vallee", DenModel = "taniere_foret", DenRockModel = "rocher_taniere_foret",
            WoodcutterHutModel = "cabane_bucheron_foret", StoneModel = "pierre_druide_foret", BrokenStoneModel = "pierre_druide_couchee_foret",
            StumpModel = "souche_foret", LogModel = "tronc_couche_foret";

        /// <summary>Les onze modèles du kit, dans l'ordre des fiches de l'atelier (V01 à V11, <c>scripts/atelier/vallee/modeles.json</c>).</summary>
        public static readonly IReadOnlyList<string> Models = Array.AsReadOnly(new[]
        {
            CliffModel, ScreeCliffModel, FisherHutModel, BridgeModel, DenModel, DenRockModel, WoodcutterHutModel, StoneModel, BrokenStoneModel,
            StumpModel, LogModel,
        });

        /// <summary>
        /// Taille de chaque modèle fini (grand côté au sol, petit côté au sol, hauteur ; m), mesurée après la finition de l'atelier
        /// (<c>scripts/atelier/vallee/mesures.json</c>) : Tripo respecte mal les proportions demandées, la fiche suit donc le modèle reçu.
        /// </summary>
        private static readonly Dictionary<string, (double Long, double Short, double Height)> Sizes = new Dictionary<string, (double, double, double)>
        {
            [CliffModel] = (12.02, 9.5, 12.9),
            [ScreeCliffModel] = (11.99, 8.16, 13.18),
            [FisherHutModel] = (4.99, 4.2, 3.73),
            [BridgeModel] = (9.61, 2.62, 3.38),
            [DenModel] = (4.98, 4.64, 3.43),
            [DenRockModel] = (4.53, 3.75, 3.67),
            [WoodcutterHutModel] = (6.01, 4.28, 4.11),
            [StoneModel] = (0.94, 0.93, 4.0),
            [BrokenStoneModel] = (1.91, 1.86, 2.16),
            [StumpModel] = (1.79, 1.73, 1.05),
            [LogModel] = (4.98, 2.01, 1.61),
        };

        /// <summary>Taille de la fiche du modèle <paramref name="model"/> (grand côté, petit côté, hauteur ; m) ; nulle pour un nom inconnu.</summary>
        public static (double Long, double Short, double Height) SizeOf(string? model) =>
            model != null && Sizes.TryGetValue(model, out var size) ? size : (0.0, 0.0, 0.0);

        /// <summary>Hauteur (m) du dessus des planches du pont au-dessus du pied du modèle fini (« tablier » de <c>mesures.json</c>).</summary>
        public const double BridgeDeck = 1.07;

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

        // --- Pièces des obstacles ----------------------------------------------------------------------------------------------------

        private static readonly (string Prefix, ValleyPiece Piece)[] Prefixes =
        {
            ("falaise", ValleyPiece.Cliff),
            ("maison_cabane_du_pecheur", ValleyPiece.FisherHut),
            ("maison_cabane_du_bucheron", ValleyPiece.WoodcutterHut),
            ("riviere_vallee_pont_suspendu", ValleyPiece.Bridge),
            ("bloc_taniere", ValleyPiece.Den),
            ("bloc_cercle_des_druides", ValleyPiece.DruidStone),
        };

        /// <summary>
        /// Pièce de l'obstacle <paramref name="id"/> : son identifiant est l'un des débuts connus, seul ou suivi de « _… »
        /// (« falaise_cascade », « bloc_taniere_foret_3 ») ; <see cref="ValleyPiece.None"/> pour tout autre (les ancrages du pont et les
        /// rochers du bassin gardent leur rocher).
        /// </summary>
        public static ValleyPiece PieceFor(string? id)
        {
            if (string.IsNullOrEmpty(id)) return ValleyPiece.None;
            foreach ((string prefix, ValleyPiece piece) in Prefixes)
                if (id == prefix || id!.StartsWith(prefix + "_", StringComparison.Ordinal)) return piece;
            return ValleyPiece.None;
        }

        /// <summary>
        /// Les modèles dont une pièce a besoin : s'il en manque un seul, tout ce qui porte cette pièce garde l'habit d'avant (la zone et les
        /// cases décident de même : aucune falaise à moitié en rochers).
        /// </summary>
        public static IReadOnlyList<string> ModelsOf(ValleyPiece piece) => piece switch
        {
            ValleyPiece.Cliff => new[] { CliffModel, ScreeCliffModel },
            ValleyPiece.FisherHut => new[] { FisherHutModel },
            ValleyPiece.Bridge => new[] { BridgeModel },
            ValleyPiece.Den => new[] { DenModel, DenRockModel },
            ValleyPiece.WoodcutterHut => new[] { WoodcutterHutModel },
            ValleyPiece.DruidStone => new[] { StoneModel, BrokenStoneModel },
            ValleyPiece.Stump => new[] { StumpModel },
            ValleyPiece.Log => new[] { LogModel },
            _ => Array.Empty<string>(),
        };

        /// <summary>Une pièce de plus de 3 m de haut cache le héros : elle est enregistrée comme occulteur (fondue ou coupée comme les murs).</summary>
        public static bool Occludes(ValleyProp prop) => prop.Height >= OccluderHeight;

        public const double OccluderHeight = 3.0;

        /// <summary>
        /// Un rocher de paroi des cases (<see cref="CellRock.Id"/> : « obstacle/rang ») est-il celui d'une falaise que le kit habille ? Les
        /// cases ne le posent plus quand les modèles des falaises sont là.
        /// </summary>
        public static bool CliffRock(string? rockId)
        {
            if (string.IsNullOrEmpty(rockId)) return false;
            int cut = rockId!.LastIndexOf('/');
            return PieceFor(cut < 0 ? rockId : rockId.Substring(0, cut)) == ValleyPiece.Cliff;
        }

        // --- Falaises ------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Pas des pans le long d'une falaise, selon la machine : sur un téléphone, chaque pan est allongé d'environ 40 % pour en poser
        /// moins (les pans remplissent ensuite l'emprise exactement) ; le PC modeste et le PC fort gardent la longueur de la fiche.
        /// </summary>
        public static double Pitch(DeviceTier tier) => tier == DeviceTier.Phone ? 1.4 : 1.0;

        /// <summary>Au plus tant de pans par falaise (celle des collines, 1 302 m, en demande 108).</summary>
        public const int MaxCliffModules = 160;

        /// <summary>Hauteur d'un pan (m) : celle de sa fiche à la longueur du pan, gardée entre ces bornes, puis à ± <see cref="CliffJitter"/>.</summary>
        public const double CliffMinHeight = 9.0, CliffMaxHeight = 14.0, CliffJitter = 0.1;

        /// <summary>Une falaise épaisse d'au moins <see cref="GreatCliffDepth"/> m (celle de la cascade, 14 m) est une grande paroi : ses pans sont plus longs et plus hauts de cette part.</summary>
        public const double GreatCliffDepth = 10.0, GreatCliffScale = 1.45;

        /// <summary>
        /// Un pan est plus long que son pas de cette part : il pénètre ses voisins (les rochers s'amincissent vers leurs bouts, la falaise
        /// reste d'un seul tenant) ; les pans des deux bouts restent dans l'emprise.
        /// </summary>
        public const double CliffOverlap = 1.35;

        /// <summary>Un pan de falaise est enfoncé d'autant (m) : son pied ne flotte pas sur une pente.</summary>
        public const double CliffSink = 0.35;

        /// <summary>
        /// Les pans de la falaise <paramref name="id"/> d'emprise <paramref name="points"/> (m), dans l'ordre de leur rang : la bande est
        /// découpée le long de son grand axe (celui du plus long côté du polygone : une bande en biais, comme la crête, garde son sens) en
        /// pans égaux, au pas le plus proche de la longueur de la fiche ; ils couvrent le rectangle de l'emprise exactement (toute la longueur,
        /// toute l'épaisseur), sans trou ni débord, chacun pénétrant ses voisins (<see cref="CliffOverlap"/>) ; seuls les deux pans de bout d'une bande
        /// taillée en biais (la crête, un parallélogramme) dépassent d'un coin, de moins de 1,6 m. Variante (<see cref="CliffVariant"/> : jamais trois pans pareils
        /// de suite), sens (un demi-tour sur deux, tiré du rang) et hauteur de chaque pan sont tirés de l'identifiant et du rang.
        /// V3.29.0 : les longues bandes étroites (collines, crête) suivent <see cref="CragLooks"/> : pans inégaux, tournés, trouées et éboulis.
        /// </summary>
        public static IReadOnlyList<ValleyProp> CliffModules(string id, IReadOnlyList<(double X, double Z)> points, DeviceTier tier = DeviceTier.Full)
        {
            var result = new List<ValleyProp>();
            if (PieceFor(id) != ValleyPiece.Cliff || points is null || points.Count < 3) return result;
            var f = FrameOf(points);
            if (!(f.Length > 0) || !(f.Depth > 0)) return result;
            if (CragLooks.Covers(id, points)) return CragLooks.Pans(id, points, tier);   // V3.29.0 : une ligne de rochers, plus une dalle répétée
            double great = f.Depth >= GreatCliffDepth ? GreatCliffScale : 1.0;
            double step = SizeOf(CliffModel).Long * great * Pitch(tier);
            int n = (int)Math.Max(1, Math.Min(MaxCliffModules, Math.Round(f.Length / step, MidpointRounding.AwayFromZero)));
            // Les rochers de Tripo s'amincissent vers leurs bouts : chaque pan déborde sur ses voisins (CliffOverlap), le premier et le
            // dernier restant au ras des bouts de l'emprise.
            double along = n == 1 ? f.Length : Math.Min(f.Length, f.Length / n * CliffOverlap), yaw = YawOf(f.DirX, f.DirZ);
            for (int i = 0; i < n; i++)
            {
                string model = CliffVariant(id, i) == 0 ? CliffModel : ScreeCliffModel;
                var sheet = SizeOf(model);
                double u = n == 1 ? f.A0 + f.Length / 2 : f.A0 + along / 2 + i * (f.Length - along) / (n - 1);
                double height = Math.Max(CliffMinHeight, Math.Min(CliffMaxHeight, sheet.Height * f.Length / n / (sheet.Long * great))) * great
                    * (1.0 - CliffJitter + 2 * CliffJitter * StyleRules.Variant(id + "/" + i + "/haut", 101) / 100.0);
                bool flip = StyleRules.Variant(id + "/" + i + "/sens", 2) == 1;
                result.Add(new ValleyProp(id + "/" + i, id, ValleyPiece.Cliff, model, u * f.DirX + f.Mid * f.NormalX, u * f.DirZ + f.Mid * f.NormalZ,
                    along, f.Depth, height, Turn(yaw + (flip ? 180.0 : 0.0)), CliffSink));
            }
            return result;
        }

        /// <summary>
        /// Variante du pan de rang <paramref name="index"/> de la falaise <paramref name="id"/> (0 : la paroi en strates, 1 : la paroi à
        /// éboulis) : tirée de l'identifiant et du rang, sauf après deux pans pareils, où elle change (les deux variantes se voient partout).
        /// </summary>
        public static int CliffVariant(string id, int index)
        {
            if (index < 0) throw new ArgumentOutOfRangeException(nameof(index));
            int a = -1, b = -1;   // les deux pans d'avant
            for (int i = 0; i <= index; i++)
            {
                int v = StyleRules.Variant(id + "/" + i, 2);
                if (a == b && a >= 0 && v == a) v = 1 - v;
                a = b;
                b = v;
            }
            return b;
        }

        // --- Cabanes ---------------------------------------------------------------------------------------------------------------------

        /// <summary>Une cabane est étirée au plus de cette part sur chaque côté pour remplir son emprise (au-delà, elle reste au centre).</summary>
        public const double HutStretch = 1.15;

        /// <summary>
        /// La cabane de modèle <paramref name="model"/> sur l'emprise donnée : son grand côté suit le grand côté de l'emprise, sa porte (l'avant
        /// du modèle) regarde celui des deux grands côtés qui est le plus près d'une route ou d'un sentier (à égalité ou sans route : le sud,
        /// ou l'ouest pour une emprise en long sur z). Le modèle garde ses proportions (échelle unique : il tient dans l'emprise), puis il est
        /// étiré au plus de <see cref="HutStretch"/> par côté pour la remplir.
        /// </summary>
        public static ValleyProp Hut(string id, ValleyPiece piece, string model, double minX, double minZ, double maxX, double maxZ, IReadOnlyList<StyleRoad>? roads)
        {
            double dx = maxX - minX, dz = maxZ - minZ, cx = (minX + maxX) / 2, cz = (minZ + maxZ) / 2;
            bool alongX = dx >= dz;
            (int X, int Z) first = alongX ? (0, -1) : (-1, 0), second = alongX ? (0, 1) : (1, 0);
            double Edge((int X, int Z) side) => roads == null || roads.Count == 0 ? double.PositiveInfinity
                : TownRules.RoadAt(cx + side.X * (dx / 2 + 1), cz + side.Z * (dz / 2 + 1), roads).Edge;
            (int X, int Z) facing = Edge(second) < Edge(first) - 1e-9 ? second : first;
            var sheet = SizeOf(model);
            double spanAlong = alongX ? dx : dz, spanAcross = alongX ? dz : dx;
            double k = Math.Min(spanAlong / sheet.Long, spanAcross / sheet.Short);
            double along = Math.Min(spanAlong, sheet.Long * k * HutStretch), across = Math.Min(spanAcross, sheet.Short * k * HutStretch);
            return new ValleyProp(id, id, piece, model, cx, cz, along, across, sheet.Height * k, FacingYaw(facing.X, facing.Z), 0.0);
        }

        /// <summary>Côté (vecteur unitaire le long d'un axe) que regarde l'avant d'une pièce de lacet <paramref name="yaw"/> (multiple d'un quart de tour).</summary>
        public static (int X, int Z) FacingOf(double yaw)
        {
            int q = (((int)Math.Round(yaw / 90.0, MidpointRounding.AwayFromZero)) % 4 + 4) % 4;
            return q == 0 ? (0, 1) : q == 1 ? (1, 0) : q == 2 ? (0, -1) : (-1, 0);
        }

        // --- Tanière et cercle des druides -----------------------------------------------------------------------------------------------

        /// <summary>Un rocher de la tanière est grandi en hauteur au plus de cette part (les blocs de 5 m ne deviennent pas des tours).</summary>
        public const double DenMaxRise = 1.2;

        /// <summary>Une pierre levée fait cette hauteur (m), à ± <see cref="StoneJitter"/> près selon son identifiant ; une pierre brisée, celle de sa fiche.</summary>
        public const double StoneHeight = 4.0, StoneJitter = 0.12;

        /// <summary>
        /// Les pierres du cercle alternent : celle dont le numéro est un multiple de trois est brisée (un tronçon penché, son sommet tombé à
        /// son pied), les autres sont levées ; sans numéro, le tirage de l'identifiant décide (une sur trois).
        /// </summary>
        public static bool BrokenStone(string id)
        {
            int? n = NumberOf(id);
            return n.HasValue ? n.Value % 3 == 0 : StyleRules.Variant((id ?? string.Empty) + "/pierre", 3) == 0;
        }

        /// <summary>Numéro final d'un identifiant (« bloc_taniere_foret_3 » : 3), ou null.</summary>
        public static int? NumberOf(string? id)
        {
            string key = id ?? string.Empty;
            int cut = key.LastIndexOf('_');
            if (cut < 0 || cut + 1 >= key.Length || key.Length - cut - 1 > 9) return null;
            for (int i = cut + 1; i < key.Length; i++)
                if (key[i] < '0' || key[i] > '9') return null;
            return int.Parse(key.Substring(cut + 1), CultureInfo.InvariantCulture);
        }

        /// <summary>Groupe d'un obstacle numéroté (« bloc_taniere_foret_3 » : « bloc_taniere_foret ») ; l'identifiant entier sans numéro.</summary>
        public static string GroupOf(string id) => NumberOf(id).HasValue ? id.Substring(0, id.LastIndexOf('_')) : id;

        // --- Décor sans obstacle : souches et troncs couchés -----------------------------------------------------------------------------

        /// <summary>Maille (m) du semis de souches et de troncs couchés des sous-bois (lieux « foret… ») : au plus une pièce par maille.</summary>
        public const double ScatterCell = 30.0;

        /// <summary>Une maille sur <see cref="ScatterOneIn"/> porte une pièce ; sur cinq pièces, <see cref="ScatterLogs"/> sont des troncs couchés.</summary>
        public const int ScatterOneIn = 3, ScatterLogs = 2;

        /// <summary>Écart gardé (m) entre une pièce du décor et une route, un obstacle, un arbre des nappes de forêt.</summary>
        public const double ScatterRoadGap = 3.0, ScatterObstacleGap = 2.0, ScatterTreeGap = 0.8;

        /// <summary>Écart gardé (m) entre le bord d'une pièce du décor et une place à garder dégagée (<see cref="KeepClear"/>).</summary>
        public const double ScatterClearGap = 2.5;

        /// <summary>
        /// Relecture indépendante de la PR #355 : les places de l'aire où l'on s'arrête, où une souche ou un tronc couché gênerait : les
        /// places dégagées qui ne changent pas avec l'heure (<see cref="AdventureMap.ReliefClearings"/> : PNJ à leur place de jour, points
        /// sûrs, ateliers, nœuds de récolte, portes), les portes (<see cref="AdventureMap.Doors"/>) et les secrets (coffres, stèles). Les
        /// places qui changent avec l'heure (<see cref="AdventureMap.Clearings"/>, <see cref="AdventureMap.Speakers"/>) n'y sont pas : la
        /// mise en place doit rester la même à toute heure, d'une visite à l'autre.
        /// </summary>
        public static IReadOnlyList<(double X, double Z)> KeepClear(AdventureMap whole)
        {
            if (whole is null) throw new ArgumentNullException(nameof(whole));
            var result = new List<(double X, double Z)>(whole.ReliefClearings);
            result.AddRange(whole.Doors.Select(d => (d.X, d.Z)));
            result.AddRange(whole.Secrets.Select(c => (c.X, c.Z)));
            return result;
        }

        /// <summary>
        /// Relecture indépendante de la PR #355 : modèles posés par dizaines (pans de falaise, souches, troncs, rochers de la tanière,
        /// pierres) : leur matière est instanciée par l'éditeur, comme celles des pièces du Bourg ; les pièces uniques (cabanes, pont,
        /// gueule de la tanière) non.
        /// </summary>
        public static bool Instanced(string? model) =>
            model == CliffModel || model == ScreeCliffModel || model == StumpModel || model == LogModel || model == DenRockModel
            || model == StoneModel || model == BrokenStoneModel;

        /// <summary>Une pièce d'une cour (bûcheron, tanière) reste à cet écart (m) des obstacles ; places essayées, en parts de la distance au centre.</summary>
        public const double YardGap = 0.4;

        private static readonly double[] YardTries = { 1.0, 1.15, 1.3 };

        /// <summary>
        /// Part (sur 100) du semis des sous-bois gardée selon la machine : tout sur un PC fort, la moitié sur un PC modeste, rien sur un
        /// téléphone (la cour du bûcheron et les abords de la tanière gardent leurs souches partout).
        /// </summary>
        public static int ScatterShare(DeviceTier tier) => tier == DeviceTier.Phone ? 0 : tier == DeviceTier.Modest ? 50 : 100;

        /// <summary>
        /// Places de la cour d'une cabane de bûcheron, dans son repère (à droite de la porte, devant la porte ; m, depuis le centre de
        /// l'emprise) : pièce, lacet ajouté à celui de la cabane, échelle. Souches à billot sur les côtés, troncs à débiter derrière et
        /// sur le flanc ; rien devant la porte.
        /// </summary>
        private static readonly (ValleyPiece Piece, double Right, double Front, double Turn, double Scale)[] Yard =
        {
            (ValleyPiece.Stump, 5.6, 1.8, 20, 1.0),
            (ValleyPiece.Stump, -5.4, 0.6, 140, 0.85),
            (ValleyPiece.Stump, 6.3, -2.6, 250, 1.15),
            (ValleyPiece.Log, 0.8, -5.6, 4, 1.0),
            (ValleyPiece.Log, -6.4, -3.4, 78, 0.9),
        };

        /// <summary>Abords d'une tanière, dans le repère de sa gueule (à droite, devant, depuis le centre du fer à cheval) : dehors, derrière et sur les flancs.</summary>
        private static readonly (ValleyPiece Piece, double Right, double Front, double Turn, double Scale)[] DenSurround =
        {
            (ValleyPiece.Log, 1.5, -9.5, 8, 1.1),
            (ValleyPiece.Stump, 12.5, -2.0, 60, 1.0),
            (ValleyPiece.Stump, -12.0, 1.5, 200, 0.9),
            (ValleyPiece.Log, -13.0, -6.0, 115, 0.95),
        };

        // --- Toutes les pièces de l'aire -------------------------------------------------------------------------------------------------

        /// <summary>
        /// Toutes les pièces du kit de l'aire entière <paramref name="whole"/> (jamais l'Envers : vide), dans un ordre stable : celles des
        /// obstacles dans l'ordre de l'aire (falaises en pans, cabanes, tanières, pierres des druides), puis le décor sans obstacle (cours des
        /// bûcherons, abords des tanières, semis des sous-bois, d'ouest en est puis du sud au nord). Le pont suspendu n'y est pas : il dépend
        /// de l'état de son passage (<see cref="OpenBridges"/>). Calcul à faire une fois par aire (quelques centaines de pièces).
        /// </summary>
        public static IReadOnlyList<ValleyProp> Layout(AdventureMap whole, DeviceTier tier = DeviceTier.Full)
        {
            if (whole is null) throw new ArgumentNullException(nameof(whole));
            var result = new List<ValleyProp>();
            if (whole.Envers) return result;
            var boxes = new List<(SpaceObstacle Obstacle, List<(double X, double Z)> Points, double MinX, double MinZ, double MaxX, double MaxZ)>();
            foreach (SpaceObstacle o in whole.Obstacles)
            {
                var pts = o.Points.Select(p => (X: p.X.Raw / 10000.0, Z: p.Z.Raw / 10000.0)).ToList();
                boxes.Add((o, pts, pts.Min(p => p.X), pts.Min(p => p.Z), pts.Max(p => p.X), pts.Max(p => p.Z)));
            }
            // Groupes numérotés (tanières, cercles) : centre du groupe, et pour une tanière le bloc du fond et le sens de l'ouverture.
            var groups = boxes.Where(b => PieceFor(b.Obstacle.Id) == ValleyPiece.Den || PieceFor(b.Obstacle.Id) == ValleyPiece.DruidStone)
                .GroupBy(b => GroupOf(b.Obstacle.Id), StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.OrderBy(b => NumberOf(b.Obstacle.Id) ?? 0).ThenBy(b => b.Obstacle.Id, StringComparer.Ordinal).ToList(), StringComparer.Ordinal);
            var decor = new List<(string Id, double X, double Z, (int X, int Z) Facing, (ValleyPiece, double, double, double, double)[] Spots)>();
            foreach (var b in boxes)
            {
                string id = b.Obstacle.Id;
                double cx = (b.MinX + b.MaxX) / 2, cz = (b.MinZ + b.MaxZ) / 2, dx = b.MaxX - b.MinX, dz = b.MaxZ - b.MinZ;
                switch (PieceFor(id))
                {
                    case ValleyPiece.Cliff:
                        result.AddRange(CliffModules(id, b.Points, tier));
                        break;
                    case ValleyPiece.FisherHut:
                        result.Add(Hut(id, ValleyPiece.FisherHut, FisherHutModel, b.MinX, b.MinZ, b.MaxX, b.MaxZ, whole.Roads));
                        break;
                    case ValleyPiece.WoodcutterHut:
                        ValleyProp hut = Hut(id, ValleyPiece.WoodcutterHut, WoodcutterHutModel, b.MinX, b.MinZ, b.MaxX, b.MaxZ, whole.Roads);
                        result.Add(hut);
                        decor.Add((id, cx, cz, FacingOf(hut.Yaw), Yard));
                        break;
                    case ValleyPiece.Den:
                    {
                        var group = groups[GroupOf(id)];
                        var back = group[group.Count / 2];
                        bool mouth = group.Count >= 3 && ReferenceEquals(back.Obstacle, b.Obstacle);
                        // L'ouverture du fer à cheval : du bloc du fond vers le milieu des deux bouts, au quart de tour près.
                        double ox = (group[0].MinX + group[0].MaxX + group[group.Count - 1].MinX + group[group.Count - 1].MaxX) / 4 - (back.MinX + back.MaxX) / 2;
                        double oz = (group[0].MinZ + group[0].MaxZ + group[group.Count - 1].MinZ + group[group.Count - 1].MaxZ) / 4 - (back.MinZ + back.MaxZ) / 2;
                        (int X, int Z) opening = Math.Abs(ox) > Math.Abs(oz) ? (ox > 0 ? 1 : -1, 0) : (0, oz > 0 ? 1 : -1);
                        if (mouth)
                        {
                            // La gueule regarde l'ouverture : son grand côté en travers.
                            double along = opening.X == 0 ? dx : dz, across = opening.X == 0 ? dz : dx;
                            result.Add(new ValleyProp(id, id, ValleyPiece.Den, DenModel, cx, cz, along, across,
                                SizeOf(DenModel).Height * Math.Min(DenMaxRise, Math.Max(1.0, along / SizeOf(DenModel).Long)), FacingYaw(opening.X, opening.Z), 0.15));
                            double gx = group.Average(g => (g.MinX + g.MaxX) / 2), gz = group.Average(g => (g.MinZ + g.MaxZ) / 2);
                            decor.Add((GroupOf(id), gx, gz, opening, DenSurround));
                        }
                        else
                        {
                            bool alongX = dx >= dz;
                            var sheet = SizeOf(DenRockModel);
                            double along = alongX ? dx : dz, across = alongX ? dz : dx;
                            double rise = Math.Min(DenMaxRise, Math.Max(0.85, Math.Sqrt(along / sheet.Long * (across / sheet.Short))));
                            double yaw = (alongX ? 0.0 : 90.0) + 180.0 * StyleRules.Variant(id + "/sens", 2);
                            result.Add(new ValleyProp(id, id, ValleyPiece.Den, DenRockModel, cx, cz, along, across,
                                sheet.Height * rise * (0.94 + 0.12 * StyleRules.Variant(id + "/haut", 101) / 100.0), yaw, 0.2));
                        }
                        break;
                    }
                    case ValleyPiece.DruidStone:
                    {
                        var group = groups[GroupOf(id)];
                        double gx = group.Average(g => (g.MinX + g.MaxX) / 2), gz = group.Average(g => (g.MinZ + g.MaxZ) / 2);
                        bool broken = BrokenStone(id);
                        string model = broken ? BrokenStoneModel : StoneModel;
                        // Une face vers le centre du cercle ; la pierre tient dans le petit côté de son emprise, quel que soit son lacet.
                        double side = Math.Min(dx, dz);
                        double yaw = group.Count > 1 ? Turn(Math.Atan2(gx - cx, gz - cz) * 180.0 / Math.PI) : 90.0 * StyleRules.Variant(id + "/lacet", 4);
                        double height = broken ? SizeOf(model).Height * Math.Max(1.0, Math.Min(1.25, side / SizeOf(model).Long))
                            : StoneHeight * (1.0 - StoneJitter + 2 * StoneJitter * StyleRules.Variant(id + "/haut", 101) / 100.0);
                        result.Add(new ValleyProp(id, id, ValleyPiece.DruidStone, model, cx, cz, side, side * SizeOf(model).Short / SizeOf(model).Long, height, yaw, 0.1));
                        break;
                    }
                }
            }
            // Décor sans obstacle : hors de tout obstacle, de toute route et des arbres des nappes.
            var clear = KeepClear(whole);
            bool Free(double x, double z, double radius, double gap)
            {
                if (whole.Roads.Count > 0 && TownRules.RoadAt(x, z, whole.Roads).Edge < ScatterRoadGap + radius) return false;
                double keep = ScatterClearGap + radius;
                foreach ((double px, double pz) in clear)
                    if ((px - x) * (px - x) + (pz - z) * (pz - z) < keep * keep) return false;
                foreach (var b in boxes)
                    if (x > b.MinX - gap - radius && x < b.MaxX + gap + radius && z > b.MinZ - gap - radius && z < b.MaxZ + gap + radius) return false;
                return true;
            }
            var forests = whole.Places.Where(p => StyleRules.Key(p.Id).Contains("foret")).ToList();
            bool Wooded(double x, double z) => forests.Any(p => x >= p.MinX && x <= p.MaxX && z >= p.MinZ && z <= p.MaxZ);
            bool Add(string id, ValleyPiece piece, double x, double z, double yaw, double scale, double gap)
            {
                string model = piece == ValleyPiece.Log ? LogModel : StumpModel;
                var sheet = SizeOf(model);
                double radius = piece == ValleyPiece.Log ? sheet.Long * scale / 2 : sheet.Long * scale / 2 * 0.6;
                if (!Free(x, z, radius, gap)) return false;
                // Un tronc couché ne traverse pas un arbre de la forêt : son axe reste à l'écart des pieds des arbres des nappes.
                if (Wooded(x, z) && TreeNear(x, z, yaw, piece == ValleyPiece.Log ? sheet.Long * scale / 2 : 0.0,
                    ScatterTreeGap + (piece == ValleyPiece.Log ? sheet.Short * scale / 2 * 0.5 : sheet.Long * scale / 2 * 0.45))) return false;
                result.Add(new ValleyProp(id, null, piece, model, x, z, sheet.Long * scale, sheet.Short * scale, sheet.Height * scale, Turn(yaw),
                    piece == ValleyPiece.Log ? 0.12 * scale : 0.05));
                return true;
            }
            foreach (var (id, x, z, facing, spots) in decor)
                for (int i = 0; i < spots.Length; i++)
                {
                    var (piece, right, front, turn, scale) = spots[i];
                    // À droite de l'avant : pour un avant vers +z (lacet 0), la droite est vers +x. Une place prise (arbre, sentier, obstacle)
                    // est reculée de 15 % puis de 30 % depuis le centre ; au-delà, la pièce n'est pas posée.
                    double rx = facing.Z, rz = -facing.X;
                    foreach (double far in YardTries)
                        if (Add(id + (piece == ValleyPiece.Log ? "/tronc/" : "/souche/") + (i + 1), piece, x + (rx * right + facing.X * front) * far,
                            z + (rz * right + facing.Z * front) * far, FacingYaw(facing.X, facing.Z) + turn, scale, YardGap)) break;
                }
            int share = ScatterShare(tier);
            if (share > 0 && forests.Count > 0)
            {
                long c0 = (long)Math.Floor(forests.Min(p => p.MinX) / ScatterCell), c1 = (long)Math.Floor(forests.Max(p => p.MaxX) / ScatterCell);
                long r0 = (long)Math.Floor(forests.Min(p => p.MinZ) / ScatterCell), r1 = (long)Math.Floor(forests.Max(p => p.MaxZ) / ScatterCell);
                for (long r = r0; r <= r1; r++)
                    for (long c = c0; c <= c1; c++)
                    {
                        uint h = Mix(c, r);
                        if (h % (uint)ScatterOneIn != 0u || (h >> 5) % 100u >= (uint)share) continue;
                        double x = (c + 0.1 + 0.8 * ((h >> 8) % 1000u) / 1000.0) * ScatterCell, z = (r + 0.1 + 0.8 * ((h >> 18) % 1000u) / 1000.0) * ScatterCell;
                        if (!Wooded(x, z)) continue;
                        bool log = (h >> 2) % 5u < (uint)ScatterLogs;
                        Add((log ? "tronc_foret/" : "souche_foret/") + c.ToString(CultureInfo.InvariantCulture) + "/" + r.ToString(CultureInfo.InvariantCulture),
                            log ? ValleyPiece.Log : ValleyPiece.Stump, x, z, (h >> 12) % 360u, 0.85 + 0.35 * ((h >> 22) % 100u) / 100.0, ScatterObstacleGap);
                    }
            }
            return result;
        }

        /// <summary>
        /// Un arbre des nappes de forêt (<see cref="CellDecor.ForestSpot"/>) a-t-il son pied à moins de <paramref name="gap"/> m du segment
        /// centré en (x, z), de demi-longueur <paramref name="half"/> m, dans le sens du grand côté d'une pièce de lacet <paramref name="yaw"/> ?
        /// </summary>
        private static bool TreeNear(double x, double z, double yaw, double half, double gap)
        {
            double rad = yaw * Math.PI / 180.0, ax = Math.Cos(rad), az = -Math.Sin(rad);
            double reach = half + gap;
            long c0 = (long)Math.Floor((x - reach) / CellDecor.ForestSpacing) - 1, c1 = (long)Math.Floor((x + reach) / CellDecor.ForestSpacing) + 1;
            long r0 = (long)Math.Floor((z - reach) / CellDecor.ForestSpacing) - 1, r1 = (long)Math.Floor((z + reach) / CellDecor.ForestSpacing) + 1;
            for (long r = r0; r <= r1; r++)
                for (long c = c0; c <= c1; c++)
                {
                    if (!(CellDecor.ForestSpot(c, r) is (double tx, double tz))) continue;
                    double t = Math.Max(-half, Math.Min(half, (tx - x) * ax + (tz - z) * az));
                    double ex = tx - (x + ax * t), ez = tz - (z + az * t);
                    if (ex * ex + ez * ez < gap * gap) return true;
                }
            return false;
        }

        private static uint Mix(long c, long r)
        {
            unchecked
            {
                uint h = (uint)(c * 668265263L) ^ (uint)(r * 374761393L) ^ 0x85EBCA6Bu;
                h ^= h >> 15;
                h *= 0x2C1B3C6Du;
                h ^= h >> 12;
                h *= 0x297A2D39u;
                h ^= h >> 15;
                return h;
            }
        }

        // --- Pont suspendu ---------------------------------------------------------------------------------------------------------------

        /// <summary>Le pont dépasse la rivière de cette longueur (m) sur chaque rive : ses poteaux sont sur la berge.</summary>
        public const double BridgeBank = 3.2;

        /// <summary>
        /// Le dessus des planches est à cette hauteur (m) au-dessus du sol des berges : on marche dessus (le héros reste à la hauteur du
        /// sol, le lit creusé sous lui), sans s'y enfoncer.
        /// </summary>
        public const double BridgeDeckRise = 0.02;

        /// <summary>
        /// Le pont suspendu du passage <paramref name="id"/> d'emprise <paramref name="points"/> (le tronçon de rivière qu'il enjambe : son
        /// grand axe suit le courant) : posé en travers, long de la largeur de l'eau et de <see cref="BridgeBank"/> sur chaque rive, haut
        /// comme sa fiche à cette longueur, et **aussi large que le passage** (on marche sur toute la largeur du passage : hors du tablier,
        /// on marcherait au-dessus de l'eau ; ses planches, posées en travers, s'allongent d'autant). Il est enfoncé pour que ses planches
        /// soient au niveau des berges (<see cref="BridgeDeck"/>) : ses poteaux et leurs dés de pierre s'ancrent dans les rives.
        /// </summary>
        public static ValleyProp BridgeFor(string id, IReadOnlyList<(double X, double Z)> points)
        {
            var f = FrameOf(points);
            var sheet = SizeOf(BridgeModel);
            double along = f.Depth + 2 * BridgeBank, k = along / sheet.Long;
            double u = f.A0 + f.Length / 2;
            return new ValleyProp(id, id, ValleyPiece.Bridge, BridgeModel, u * f.DirX + f.Mid * f.NormalX, u * f.DirZ + f.Mid * f.NormalZ, along, f.Length,
                sheet.Height * k, Turn(YawOf(f.NormalX, f.NormalZ)), Math.Max(0.0, BridgeDeck * k - BridgeDeckRise));
        }

        /// <summary>
        /// Les passages de pont suspendu ouverts : ceux dont l'obstacle, présent dans l'aire entière (<paramref name="whole"/>), n'est plus
        /// dans la session (<paramref name="session"/>) alors que son emprise touche la fenêtre de la session (<paramref name="window"/>,
        /// m : fermé, il y serait). Un passage hors de la fenêtre n'a pas d'état connu : il n'est pas rendu. Sous chacun, le lit de la
        /// rivière est creusé et l'eau coule (comme sous le pont du village) ; on marche sur le tablier, au niveau des berges.
        /// </summary>
        public static IReadOnlyList<SpaceObstacle> OpenPassages(IEnumerable<SpaceObstacle> whole, IEnumerable<SpaceObstacle> session,
            (double MinX, double MinZ, double MaxX, double MaxZ) window)
        {
            if (whole is null) throw new ArgumentNullException(nameof(whole));
            if (session is null) throw new ArgumentNullException(nameof(session));
            var present = new HashSet<string>(session.Select(o => o.Id), StringComparer.Ordinal);
            var result = new List<SpaceObstacle>();
            foreach (SpaceObstacle o in whole)
            {
                if (PieceFor(o.Id) != ValleyPiece.Bridge || present.Contains(o.Id) || o.Points.Count < 3) continue;
                if (o.Points.Max(p => p.X.Raw) / 10000.0 < window.MinX || o.Points.Min(p => p.X.Raw) / 10000.0 > window.MaxX
                    || o.Points.Max(p => p.Z.Raw) / 10000.0 < window.MinZ || o.Points.Min(p => p.Z.Raw) / 10000.0 > window.MaxZ) continue;
                result.Add(o);
            }
            return result;
        }

        /// <summary>
        /// Relecture indépendante de la PR #355 : les lits de rivière à creuser pour la vue de la session <paramref name="session"/> de
        /// la carte <paramref name="map"/> : l'emprise (m) de chaque passage de pont suspendu ouvert (<see cref="OpenPassages"/>, fenêtre :
        /// celle de la session). Aucun si le modèle du pont manque (<paramref name="bridgeReady"/> faux : le passage reste la bande de terre
        /// d'avant, on ne marche pas au-dessus d'un trou), dans l'Envers, dans une pièce ou dans un dessous. La vue creuse ces lits comme
        /// ceux des rivières, y fait couler l'eau et pose un pont sur chacun (<see cref="BridgeFor"/>).
        /// </summary>
        public static IReadOnlyList<(string Id, IReadOnlyList<(double X, double Z)> Points)> PassageBeds(AdventureMap? map, CombatSpace? session, bool bridgeReady)
        {
            var result = new List<(string, IReadOnlyList<(double X, double Z)>)>();
            if (map is null || session is null || !bridgeReady || map.Indoor || map.Underground || map.Whole.Envers) return result;
            foreach (SpaceObstacle o in OpenPassages(map.Whole.Obstacles, session.Obstacles,
                (session.Min.X.Raw / 10000.0, session.Min.Z.Raw / 10000.0, session.Max.X.Raw / 10000.0, session.Max.Z.Raw / 10000.0)))
                result.Add((o.Id, o.Points.Select(p => (X: p.X.Raw / 10000.0, Z: p.Z.Raw / 10000.0)).ToList()));
            return result;
        }

        /// <summary>Les ponts suspendus à poser : un par passage ouvert (<see cref="OpenPassages"/>, <see cref="BridgeFor"/>).</summary>
        public static IReadOnlyList<ValleyProp> OpenBridges(IEnumerable<SpaceObstacle> whole, IEnumerable<SpaceObstacle> session,
            (double MinX, double MinZ, double MaxX, double MaxZ) window) =>
            OpenPassages(whole, session, window).Select(o => BridgeFor(o.Id, o.Points.Select(p => (X: p.X.Raw / 10000.0, Z: p.Z.Raw / 10000.0)).ToList())).ToList();

        // --- Partage entre la zone et les cases --------------------------------------------------------------------------------------------

        /// <summary>Le centre de la pièce est-il dans le rectangle donné (bords compris) ? La zone pose celles de sa fenêtre, les cases les autres.</summary>
        public static bool Inside(ValleyProp prop, (double MinX, double MinZ, double MaxX, double MaxZ) rect) =>
            prop.X >= rect.MinX && prop.X <= rect.MaxX && prop.Z >= rect.MinZ && prop.Z <= rect.MaxZ;

        /// <summary>
        /// Les pièces de <paramref name="layout"/> que pose la vue de la zone : celles dont le centre est sous sa fenêtre peinte
        /// (<paramref name="covered"/> : la fenêtre de la session et sa marge, <c>SpaceView.Covered</c>) ; toutes sans fenêtre (null : l'aire
        /// est dessinée d'un bloc, il n'y a pas de cases). La session ne reçoit que les obstacles qui touchent sa fenêtre sans marge
        /// (<see cref="AdventureMap.WindowOf"/>) : la zone pose donc aussi, d'après l'aire entière, les pièces des obstacles absents de la
        /// session (<see cref="Beyond"/>) et le décor sans obstacle.
        /// </summary>
        public static IEnumerable<ValleyProp> ForZone(IEnumerable<ValleyProp> layout, (double MinX, double MinZ, double MaxX, double MaxZ)? covered)
        {
            if (layout is null) throw new ArgumentNullException(nameof(layout));
            return covered is (double, double, double, double) rect ? layout.Where(p => Inside(p, rect)) : layout;
        }

        /// <summary>
        /// Parmi les pièces de la zone (<see cref="ForZone"/>), celles qui ne sont pas posées avec un obstacle de la session
        /// (<paramref name="session"/>) : décor sans obstacle, et pièces des obstacles de l'aire entière absents de la session.
        /// </summary>
        public static IEnumerable<ValleyProp> Beyond(IEnumerable<ValleyProp> layout, IEnumerable<SpaceObstacle> session,
            (double MinX, double MinZ, double MaxX, double MaxZ)? covered)
        {
            if (session is null) throw new ArgumentNullException(nameof(session));
            var present = new HashSet<string>(session.Select(o => o.Id), StringComparer.Ordinal);
            return ForZone(layout, covered).Where(p => p.Obstacle == null || !present.Contains(p.Obstacle));
        }

        /// <summary>
        /// Les pièces de <paramref name="layout"/> que pose la case [<paramref name="x0"/>, <paramref name="x1"/>[ × [<paramref name="z0"/>,
        /// <paramref name="z1"/>[ : celles dont le centre est dans la case (bords ouest et sud compris, est et nord exclus : chaque pièce dans
        /// une seule case) et hors de la fenêtre de la zone (<paramref name="hole"/>, bords compris : celles-là sont à la zone).
        /// </summary>
        public static IEnumerable<ValleyProp> ForCell(IEnumerable<ValleyProp> layout, double x0, double z0, double x1, double z1,
            (double MinX, double MinZ, double MaxX, double MaxZ)? hole)
        {
            if (layout is null) throw new ArgumentNullException(nameof(layout));
            return layout.Where(p => p.X >= x0 && p.X < x1 && p.Z >= z0 && p.Z < z1 && !(hole is (double, double, double, double) rect && Inside(p, rect)));
        }

        // --- Géométrie -------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Repère d'une bande : sens de son grand axe (celui du plus long côté du polygone ; x croissant, sinon z croissant), perpendiculaire
        /// (vers les x ou les z croissants), étendue le long de l'axe (de <c>A0</c>, sur <c>Length</c>), milieu et épaisseur en travers.
        /// Le même repère que les rochers d'une paroi (<see cref="StyleRules.RockFaceSpots"/>).
        /// </summary>
        public static (double DirX, double DirZ, double NormalX, double NormalZ, double A0, double Length, double Mid, double Depth) FrameOf(
            IReadOnlyList<(double X, double Z)> points)
        {
            if (points is null) throw new ArgumentNullException(nameof(points));
            if (points.Count == 0) return (1, 0, 0, 1, 0, 0, 0, 0);
            double dx = 1, dz = 0, best = -1;
            for (int k = 0; k < points.Count; k++)
            {
                var a = points[k];
                var b = points[(k + 1) % points.Count];
                double ex = b.X - a.X, ez = b.Z - a.Z, l = ex * ex + ez * ez;
                if (l > best + 1e-9) { best = l; dx = ex; dz = ez; }
            }
            double len = Math.Sqrt(Math.Max(best, 0));
            if (len < 1e-9) { dx = 1; dz = 0; }
            else { dx /= len; dz /= len; }
            if (dx < -1e-12 || Math.Abs(dx) <= 1e-12 && dz < 0) { dx = -dx; dz = -dz; }
            double nx = -dz, nz = dx;
            if (nx + nz < 0) { nx = -nx; nz = -nz; }
            double a0 = double.MaxValue, a1 = double.MinValue, b0 = double.MaxValue, b1 = double.MinValue;
            foreach ((double x, double z) in points)
            {
                double u = x * dx + z * dz, v = x * nx + z * nz;
                a0 = Math.Min(a0, u); a1 = Math.Max(a1, u); b0 = Math.Min(b0, v); b1 = Math.Max(b1, v);
            }
            return (dx, dz, nx, nz, a0, a1 - a0, (b0 + b1) / 2, b1 - b0);
        }

        /// <summary>Lacet (degrés, sens de Unity) qui met le grand côté d'un modèle (son axe x) le long de (<paramref name="dx"/>, <paramref name="dz"/>).</summary>
        public static double YawOf(double dx, double dz) => Turn(-Math.Atan2(dz, dx) * 180.0 / Math.PI);

        /// <summary>Lacet (degrés, sens de Unity) qui tourne l'avant d'un modèle (+z) vers le côté (<paramref name="x"/>, <paramref name="z"/>).</summary>
        public static double FacingYaw(int x, int z) => x > 0 ? 90.0 : x < 0 ? 270.0 : z < 0 ? 180.0 : 0.0;

        /// <summary>Le sens du grand côté d'une pièce posée (vecteur unitaire au sol), d'après son lacet.</summary>
        public static (double X, double Z) AxisOf(double yaw)
        {
            double rad = yaw * Math.PI / 180.0;
            return (Math.Cos(rad), -Math.Sin(rad));
        }

        /// <summary>Un lacet ramené dans [0, 360[.</summary>
        public static double Turn(double yaw)
        {
            double t = yaw % 360.0;
            return t < 0 ? t + 360.0 : t;
        }
    }
}
