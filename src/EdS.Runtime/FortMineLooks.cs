using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EdS.Domain.Space;

namespace EdS.Runtime
{
    /// <summary>V3.15.6 : ce que dessine une pièce du kit de la mine, du fort des bandits, des terres corrompues et des passages (<see cref="FortMineLooks"/>).</summary>
    public enum FortMinePiece
    {
        /// <summary>Rien de propre au kit.</summary>
        None = 0,

        /// <summary>Treuil de la mine (« tour_treuil_mine »).</summary>
        Winch = 1,

        /// <summary>Maison de mineur (« maison_mineur_mine_… »), en deux variantes : de pierre, ou de planches.</summary>
        MinerHouse = 2,

        /// <summary>Chapelle des mineurs (« chapelle_des_mineurs_mine »).</summary>
        MinerChapel = 3,

        /// <summary>Rails de la mine (décor sans obstacle, le long du chemin de la bouche).</summary>
        Rails = 4,

        /// <summary>Wagonnet (décor sans obstacle, sur les rails).</summary>
        Cart = 5,

        /// <summary>Donjon du fort des bandits (« tour_donjon_fort »).</summary>
        Keep = 6,

        /// <summary>Tour d'angle de la palissade du fort (« tour_angle_fort_… »).</summary>
        CornerTower = 7,

        /// <summary>Tente des bandits (« tente_fort_… »).</summary>
        Tent = 8,

        /// <summary>Cage du fort (« palissade_cage_fort »).</summary>
        Cage = 9,

        /// <summary>Tour de guet isolée (« tour_de_guet_isolee_fort »).</summary>
        WatchTower = 10,

        /// <summary>Pierre levée du cercle des terres corrompues (« bloc_pierre_levee_corrompu_… »), en deux variantes : dressée, ou fendue.</summary>
        StandingStone = 11,

        /// <summary>Éclat affleurant (« bloc_eclat_corrompu_… »).</summary>
        Shard = 12,

        /// <summary>Faille basse (« ravin_faille_corrompu_… ») : des tronçons bout à bout sur son creux, qui reste dessiné.</summary>
        Rift = 13,

        /// <summary>Arche du col (« bloc_arche_col_passage_… » : ses deux piliers) : une seule arche d'un pilier à l'autre.</summary>
        Arch = 14,

        /// <summary>Refuge du col (« maison_refuge_du_col_passage »).</summary>
        Refuge = 15,

        /// <summary>Pont des Murmures (« bloc_culee_pont_des_murmures_passage_… » : ses deux culées) : sa première travée, rompue au-dessus de la gorge.</summary>
        Bridge = 16,

        /// <summary>Poste de péage (« maison_poste_de_peage_passage »).</summary>
        TollPost = 17,
    }

    /// <summary>
    /// V3.15.6 : une pièce posée du kit : le modèle, son centre au sol (m), la taille qu'il prend (le long de l'axe x du modèle, le long de
    /// son axe z, en hauteur ; m), son lacet (degrés autour de la verticale, sens de Unity : à 0, l'axe x du modèle suit x et son avant
    /// regarde vers +z) et ce dont il est enfoncé dans le sol (m ; négatif : relevé).
    /// </summary>
    public readonly struct FortMineProp
    {
        public FortMineProp(string id, string? obstacle, FortMinePiece piece, string model, double x, double z, double width, double depth, double height,
            double yaw, double sink)
        {
            Id = id;
            Obstacle = obstacle;
            Piece = piece;
            Model = model;
            X = x;
            Z = z;
            Width = width;
            Depth = depth;
            Height = height;
            Yaw = yaw;
            Sink = sink;
        }

        /// <summary>Nom unique de la pièce (l'identifiant de son obstacle ; un nom de décor sinon : « groupe/arche », « faille/rang », « chemin/rail/rang »).</summary>
        public string Id { get; }

        /// <summary>L'obstacle habillé à la place de son habit d'avant ; null pour une pièce posée à part (<see cref="FortMineLooks.Loose"/>).</summary>
        public string? Obstacle { get; }

        public FortMinePiece Piece { get; }
        public string Model { get; }

        /// <summary>Centre au sol : c'est lui qui dit quelle vue pose la pièce (la zone sous sa fenêtre, la case au-dehors).</summary>
        public double X { get; }
        public double Z { get; }

        /// <summary>Taille le long de l'axe x du modèle (m).</summary>
        public double Width { get; }

        /// <summary>Taille le long de l'axe z du modèle (m) : d'avant en arrière.</summary>
        public double Depth { get; }
        public double Height { get; }
        public double Yaw { get; }
        public double Sink { get; }
    }

    /// <summary>
    /// V3.15.6 (décision de Damien du 10 décembre 2026 : « modèles Tripo… de la mine, du fort, des terres corrompues, des passages ») :
    /// l'habit de la mine en surface (V2.37), du fort des bandits (V2.38), des terres corrompues (V2.39) et des passages (V2.40) des
    /// Vallons, sans Unity. Chaque obstacle concerné prend une pièce par son identifiant (<see cref="PieceFor"/>) ; <see cref="Layout"/>
    /// donne toutes les pièces de l'aire entière, toujours les mêmes d'une partie, d'une machine et d'une vue à l'autre : treuil, maisons
    /// de mineur (deux variantes) et chapelle la porte vers la route, donjon, tours d'angle, tentes tournées vers la cour, cage, tour de
    /// guet, pierres levées tournées vers le centre du cercle (dressées ou fendues), éclats, tronçons de faille bout à bout sur chaque
    /// faille basse, arche d'un pilier à l'autre du col, refuge, première travée du pont des Murmures au-dessus de la gorge, poste de
    /// péage et, sans obstacle, rails le long du chemin de la bouche et wagonnets sur ces rails. Dix-neuf modèles Tripo
    /// (<see cref="Models"/>, cherchés dans <see cref="AssetFolder"/>). La vue de la zone pose les pièces dont le centre est sous sa
    /// fenêtre peinte (<see cref="ForZone"/>), les cases les autres (<see cref="ForCell"/>) : ni double, ni manque. Si un modèle d'une
    /// pièce manque, Unity garde l'habit d'avant (bâtiment du catalogue, rocher, palissade de rondins) et ne pose pas le décor de cette
    /// pièce. Affichage seulement : aucun obstacle, aucune règle, aucune donnée du moteur ne change ; rien dans l'Envers.
    /// </summary>
    public static class FortMineLooks
    {
        /// <summary>Dossier des modèles dans Unity (<c>Resources/FortMine/&lt;nom&gt;</c>).</summary>
        public const string Folder = "FortMine/";

        /// <summary>Dossier des modèles dans le projet Unity : <c>&lt;nom&gt;.fbx</c>, <c>&lt;nom&gt;_couleur.jpg</c>, <c>&lt;nom&gt;_normale.png</c> à plat.</summary>
        public const string AssetFolder = "Assets/EdS/Modeles/Resources/FortMine";

        public const string WinchModel = "treuil_mine", CartModel = "wagonnet_mine", RailsModel = "rails_mine", StoneHouseModel = "maison_mineur_mine",
            PlankHouseModel = "maison_mineur_bois_mine", ChapelModel = "chapelle_mineurs_mine", KeepModel = "donjon_fort",
            CornerTowerModel = "tour_angle_fort", TentModel = "tente_fort", CageModel = "cage_fort", WatchTowerModel = "tour_guet_fort",
            StoneModel = "pierre_levee_corrompue", SplitStoneModel = "pierre_levee_fendue_corrompue", ShardModel = "eclat_corrompu",
            RiftModel = "faille_corrompue", ArchModel = "arche_col_passage", RefugeModel = "refuge_col_passage",
            BridgeModel = "pont_murmures_passage", TollPostModel = "poste_peage_passage";

        /// <summary>Les dix-neuf modèles du kit, dans l'ordre des fiches de l'atelier (F01 à F19, <c>scripts/atelier/fort/modeles.json</c>).</summary>
        public static readonly IReadOnlyList<string> Models = Array.AsReadOnly(new[]
        {
            WinchModel, CartModel, RailsModel, StoneHouseModel, PlankHouseModel, ChapelModel, KeepModel, CornerTowerModel, TentModel, CageModel,
            WatchTowerModel, StoneModel, SplitStoneModel, ShardModel, RiftModel, ArchModel, RefugeModel, BridgeModel, TollPostModel,
        });

        /// <summary>
        /// Taille de chaque modèle fini (le long de son axe x, le long de son axe z, hauteur ; m), mesurée après la finition de l'atelier
        /// (<c>scripts/atelier/fort/mesures.json</c>) : Tripo respecte mal les proportions demandées, la fiche suit donc le modèle reçu.
        /// L'avant d'un bâtiment (sa porte) regarde +z : une maison a sa porte sur un grand côté, la chapelle sur un pignon.
        /// </summary>
        private static readonly Dictionary<string, (double Width, double Depth, double Height)> Sizes = new Dictionary<string, (double, double, double)>
        {
            [WinchModel] = (4.99, 4.43, 8.03),
            [CartModel] = (1.89, 0.78, 1.03),
            [RailsModel] = (3.99, 1.12, 0.36),
            [StoneHouseModel] = (5.99, 5.48, 5.26),
            [PlankHouseModel] = (6.0, 5.16, 4.51),
            [ChapelModel] = (7.19, 9.0, 11.34),
            [KeepModel] = (14.0, 11.92, 32.35),
            [CornerTowerModel] = (5.98, 5.86, 15.4),
            [TentModel] = (4.39, 4.25, 3.91),
            [CageModel] = (3.01, 2.68, 3.05),
            [WatchTowerModel] = (6.01, 4.61, 15.49),
            [StoneModel] = (2.34, 1.8, 5.01),
            [SplitStoneModel] = (3.92, 2.22, 4.18),
            [ShardModel] = (2.2, 2.15, 2.62),
            [RiftModel] = (10.0, 4.62, 1.61),
            [ArchModel] = (21.49, 9.83, 18.3),
            [RefugeModel] = (7.0, 5.96, 5.57),
            [BridgeModel] = (21.96, 7.4, 12.13),
            [TollPostModel] = (6.0, 3.97, 5.24),
        };

        /// <summary>Taille de la fiche du modèle <paramref name="model"/> (axe x, axe z, hauteur ; m) ; nulle pour un nom inconnu.</summary>
        public static (double Width, double Depth, double Height) SizeOf(string? model) =>
            model != null && Sizes.TryGetValue(model, out var size) ? size : (0.0, 0.0, 0.0);

        /// <summary>Hauteur (m) du dessus de la chaussée du pont au-dessus du pied du modèle fini (« tablier » de <c>mesures.json</c>).</summary>
        public const double BridgeDeck = 7.6;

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

        private static readonly (string Prefix, string Numbered, FortMinePiece Piece)[] Prefixes = Numbered(new[]
        {
            ("tour_treuil_mine", FortMinePiece.Winch),
            ("maison_mineur_mine", FortMinePiece.MinerHouse),
            ("chapelle_des_mineurs_mine", FortMinePiece.MinerChapel),
            ("tour_donjon_fort", FortMinePiece.Keep),
            ("tour_angle_fort", FortMinePiece.CornerTower),
            ("tente_fort", FortMinePiece.Tent),
            ("palissade_cage_fort", FortMinePiece.Cage),
            ("tour_de_guet_isolee_fort", FortMinePiece.WatchTower),
            ("bloc_pierre_levee_corrompu", FortMinePiece.StandingStone),
            ("bloc_eclat_corrompu", FortMinePiece.Shard),
            ("ravin_faille_corrompu", FortMinePiece.Rift),
            ("bloc_arche_col_passage", FortMinePiece.Arch),
            ("maison_refuge_du_col_passage", FortMinePiece.Refuge),
            ("bloc_culee_pont_des_murmures_passage", FortMinePiece.Bridge),
            ("maison_poste_de_peage_passage", FortMinePiece.TollPost),
        });

        /// <summary>Chaque début d'identifiant avec sa forme suivie de « _ », calculée une fois (<see cref="PieceFor"/> n'alloue rien).</summary>
        private static (string, string, FortMinePiece)[] Numbered((string Prefix, FortMinePiece Piece)[] prefixes) =>
            prefixes.Select(p => (p.Prefix, p.Prefix + "_", p.Piece)).ToArray();

        /// <summary>
        /// Pièce de l'obstacle <paramref name="id"/> : son identifiant est l'un des débuts connus, seul ou suivi de « _… »
        /// (« tour_donjon_fort », « tente_fort_3 ») ; <see cref="FortMinePiece.None"/> pour tout autre (la palissade du fort, les gradins
        /// et les blocs taillés de la carrière, les autels, les arbres morts, les portes et l'éboulement des passages gardent leur habit).
        /// </summary>
        public static FortMinePiece PieceFor(string? id)
        {
            if (string.IsNullOrEmpty(id)) return FortMinePiece.None;
            foreach ((string prefix, string numbered, FortMinePiece piece) in Prefixes)
                if (id == prefix || id!.StartsWith(numbered, StringComparison.Ordinal)) return piece;
            return FortMinePiece.None;
        }

        /// <summary>
        /// Les modèles dont une pièce a besoin : s'il en manque un seul, tout ce qui porte cette pièce garde l'habit d'avant (la zone et les
        /// cases décident de même : jamais un cercle de pierres à moitié en rochers).
        /// </summary>
        public static IReadOnlyList<string> ModelsOf(FortMinePiece piece) => piece switch
        {
            FortMinePiece.Winch => new[] { WinchModel },
            FortMinePiece.MinerHouse => new[] { StoneHouseModel, PlankHouseModel },
            FortMinePiece.MinerChapel => new[] { ChapelModel },
            FortMinePiece.Rails => new[] { RailsModel },
            FortMinePiece.Cart => new[] { CartModel, RailsModel },
            FortMinePiece.Keep => new[] { KeepModel },
            FortMinePiece.CornerTower => new[] { CornerTowerModel },
            FortMinePiece.Tent => new[] { TentModel },
            FortMinePiece.Cage => new[] { CageModel },
            FortMinePiece.WatchTower => new[] { WatchTowerModel },
            FortMinePiece.StandingStone => new[] { StoneModel, SplitStoneModel },
            FortMinePiece.Shard => new[] { ShardModel },
            FortMinePiece.Rift => new[] { RiftModel },
            FortMinePiece.Arch => new[] { ArchModel },
            FortMinePiece.Refuge => new[] { RefugeModel },
            FortMinePiece.Bridge => new[] { BridgeModel },
            FortMinePiece.TollPost => new[] { TollPostModel },
            _ => Array.Empty<string>(),
        };

        /// <summary>
        /// La pièce est-elle posée à part de tout obstacle de la session (<see cref="FortMineProp.Obstacle"/> null) ? Les rails et les
        /// wagonnets (aucun obstacle), les tronçons d'une faille (posés sur son creux, qui reste dessiné), l'arche (une seule pièce pour
        /// ses deux piliers) et le pont (entre ses deux culées).
        /// </summary>
        public static bool Loose(FortMinePiece piece) =>
            piece == FortMinePiece.Rails || piece == FortMinePiece.Cart || piece == FortMinePiece.Rift || piece == FortMinePiece.Arch || piece == FortMinePiece.Bridge;

        /// <summary>
        /// L'obstacle qui porte cette pièce perd-il son habit d'avant quand les modèles de la pièce sont là ? Oui pour tout, sauf la faille
        /// (son creux sombre reste sous les tronçons) et les culées du pont (elles gardent leurs rochers de part et d'autre de la
        /// chaussée). Les piliers de l'arche ne dessinent alors plus rien, mais seulement ceux qu'une arche du plan couvre
        /// (<see cref="ArchPillars"/>) : un pilier isolé, ou un pilier du milieu d'un groupe de trois, garde son habit d'avant.
        /// </summary>
        public static bool Replaces(FortMinePiece piece) =>
            piece != FortMinePiece.None && piece != FortMinePiece.Rift && piece != FortMinePiece.Bridge && piece != FortMinePiece.Rails && piece != FortMinePiece.Cart;

        /// <summary>La pièce est-elle une maison qui garde sa lanterne de porte (maisons de mineur, chapelle, refuge, poste de péage) ?</summary>
        public static bool House(FortMinePiece piece) =>
            piece == FortMinePiece.MinerHouse || piece == FortMinePiece.MinerChapel || piece == FortMinePiece.Refuge || piece == FortMinePiece.TollPost;

        /// <summary>Une pièce de plus de 3 m de haut cache le héros : elle est enregistrée comme occulteur (fondue ou coupée comme les murs).</summary>
        public static bool Occludes(FortMineProp prop) => prop.Height >= OccluderHeight;

        public const double OccluderHeight = 3.0;

        /// <summary>
        /// Modèles posés plusieurs fois (rails, tronçons de faille, pierres levées, éclats, tentes, tours d'angle, maisons de mineur) :
        /// leur matière est instanciée par l'éditeur, comme celles des pièces du Bourg ; les pièces uniques non.
        /// </summary>
        public static bool Instanced(string? model) =>
            model == RailsModel || model == RiftModel || model == StoneModel || model == SplitStoneModel || model == ShardModel || model == TentModel
            || model == CornerTowerModel || model == StoneHouseModel || model == PlankHouseModel;

        /// <summary>Numéro final d'un identifiant (« tente_fort_3 » : 3), ou null.</summary>
        public static int? NumberOf(string? id)
        {
            string key = id ?? string.Empty;
            int cut = key.LastIndexOf('_');
            if (cut < 0 || cut + 1 >= key.Length || key.Length - cut - 1 > 9) return null;
            for (int i = cut + 1; i < key.Length; i++)
                if (key[i] < '0' || key[i] > '9') return null;
            return int.Parse(key.Substring(cut + 1), CultureInfo.InvariantCulture);
        }

        /// <summary>Groupe d'un obstacle numéroté (« tente_fort_3 » : « tente_fort ») ; l'identifiant entier sans numéro.</summary>
        public static string GroupOf(string id) => NumberOf(id).HasValue ? id.Substring(0, id.LastIndexOf('_')) : id;

        // --- Bâtiments ---------------------------------------------------------------------------------------------------------------------

        /// <summary>Une pièce est étirée au plus de cette part sur chaque côté pour remplir son emprise (au-delà, elle reste au centre).</summary>
        public const double Stretch = 1.15;

        /// <summary>
        /// Les maisons de mineur alternent : celle dont le numéro est pair est de planches, les autres de pierre ; sans numéro, le tirage
        /// de l'identifiant décide.
        /// </summary>
        public static bool PlankHouse(string id)
        {
            int? n = NumberOf(id);
            return n.HasValue ? n.Value % 2 == 0 : StyleRules.Variant((id ?? string.Empty) + "/maison", 2) == 1;
        }

        /// <summary>
        /// Côté que regarde la porte d'un bâtiment de modèle <paramref name="model"/> sur l'emprise donnée : le grand côté du modèle suit le
        /// grand côté de l'emprise (une maison a sa porte sur un grand côté, la chapelle sur un pignon : <see cref="SizeOf"/>), et, des deux
        /// côtés qui restent, la porte prend le plus proche d'une route ou d'un chemin (à égalité ou sans route : le sud, ou l'ouest).
        /// </summary>
        public static (int X, int Z) DoorSide(string model, double minX, double minZ, double maxX, double maxZ, IReadOnlyList<StyleRoad>? roads)
        {
            double dx = maxX - minX, dz = maxZ - minZ, cx = (minX + maxX) / 2, cz = (minZ + maxZ) / 2;
            var sheet = SizeOf(model);
            bool alongZ = (sheet.Width >= sheet.Depth) == (dx >= dz);
            (int X, int Z) first = alongZ ? (0, -1) : (-1, 0), second = alongZ ? (0, 1) : (1, 0);
            double Edge((int X, int Z) side) => roads == null || roads.Count == 0 ? double.PositiveInfinity
                : TownRules.RoadAt(cx + side.X * (dx / 2 + 1), cz + side.Z * (dz / 2 + 1), roads).Edge;
            return Edge(second) < Edge(first) - 1e-9 ? second : first;
        }

        /// <summary>
        /// Une pièce d'un seul tenant sur l'emprise donnée, son avant vers <paramref name="facing"/> : le modèle garde ses proportions
        /// (échelle unique : il tient dans l'emprise), puis il est étiré au plus de <see cref="Stretch"/> par côté pour la remplir.
        /// </summary>
        public static FortMineProp Fitted(string id, FortMinePiece piece, string model, double minX, double minZ, double maxX, double maxZ, (int X, int Z) facing,
            double sink = 0.0)
        {
            double dx = maxX - minX, dz = maxZ - minZ;
            var sheet = SizeOf(model);
            double spanW = facing.X == 0 ? dx : dz, spanD = facing.X == 0 ? dz : dx;
            double k = Math.Min(spanW / sheet.Width, spanD / sheet.Depth);
            return new FortMineProp(id, id, piece, model, (minX + maxX) / 2, (minZ + maxZ) / 2, Math.Min(spanW, sheet.Width * k * Stretch),
                Math.Min(spanD, sheet.Depth * k * Stretch), Capped(piece, sheet.Height * k), FacingYaw(facing.X, facing.Z), sink);
        }

        /// <summary>
        /// Hauteur (m) qu'une tour ne dépasse pas (Tripo fait des tours bien plus élancées que demandé : le donjon reçu ferait 32 m sur
        /// son emprise de 14 m) ; 0 : pas de borne. La tour est tassée jusqu'à cette hauteur, au plus de <see cref="Squash"/>.
        /// </summary>
        public static double MaxHeight(FortMinePiece piece) =>
            piece == FortMinePiece.Keep ? 24.0 : piece == FortMinePiece.CornerTower ? 11.5 : piece == FortMinePiece.WatchTower ? 12.0 : 0.0;

        /// <summary>Une tour trop haute est tassée au plus jusqu'à cette part de sa hauteur (au-delà, ses pierres et ses rondins s'écrasent).</summary>
        public const double Squash = 0.75;

        /// <summary>La hauteur <paramref name="height"/> d'une pièce, ramenée vers <see cref="MaxHeight"/> sans la tasser de plus de <see cref="Squash"/>.</summary>
        public static double Capped(FortMinePiece piece, double height)
        {
            double max = MaxHeight(piece);
            return max > 0 && height > max ? Math.Max(max, height * Squash) : height;
        }

        /// <summary>Côté (vecteur unitaire le long d'un axe) que regarde l'avant d'une pièce de lacet <paramref name="yaw"/> (multiple d'un quart de tour).</summary>
        public static (int X, int Z) FacingOf(double yaw)
        {
            int q = (((int)Math.Round(yaw / 90.0, MidpointRounding.AwayFromZero)) % 4 + 4) % 4;
            return q == 0 ? (0, 1) : q == 1 ? (1, 0) : q == 2 ? (0, -1) : (-1, 0);
        }

        // --- Terres corrompues -------------------------------------------------------------------------------------------------------------

        /// <summary>La hauteur d'une pierre levée ou d'un éclat varie de ± cette part autour de celle de sa fiche, selon son identifiant.</summary>
        public const double StoneJitter = 0.1, ShardJitter = 0.15;

        /// <summary>
        /// Une pierre levée déborde de son emprise au plus de cette part (la pierre fendue de Tripo est large de 3,9 m pour 4,2 m de
        /// haut : tenue dans les 2,5 m de l'emprise, elle ne ferait que 2,7 m de haut) ; un éclat étale ses gravats de
        /// <see cref="ShardSpread"/> fois son emprise (ses cristaux restent au centre, sur l'obstacle).
        /// </summary>
        public const double StoneOverhang = 1.25, ShardSpread = 1.5;

        /// <summary>
        /// Les pierres du cercle alternent : celle dont le numéro est un multiple de trois est fendue (penchée, ouverte par une fissure),
        /// les autres sont dressées ; sans numéro, le tirage de l'identifiant décide (une sur trois).
        /// </summary>
        public static bool SplitStone(string id)
        {
            int? n = NumberOf(id);
            return n.HasValue ? n.Value % 3 == 0 : StyleRules.Variant((id ?? string.Empty) + "/pierre", 3) == 0;
        }

        /// <summary>
        /// Pas des tronçons le long d'une faille ou d'une voie, selon la machine : sur un téléphone, chaque tronçon est allongé d'environ
        /// 40 % pour en poser moins ; le PC modeste et le PC fort gardent la longueur de la fiche.
        /// </summary>
        public static double Pitch(DeviceTier tier) => tier == DeviceTier.Phone ? 1.4 : 1.0;

        /// <summary>Au plus tant de tronçons par faille (la plus longue, 99 m, en demande 10).</summary>
        public const int MaxRiftModules = 32;

        /// <summary>
        /// Un tronçon de faille est plus long que son pas de cette part (il pénètre ses voisins : la faille reste d'un seul tenant), sa
        /// hauteur varie de ± <see cref="RiftJitter"/> et il est enfoncé de <see cref="RiftSink"/> m (ses lèvres sortent du sol).
        /// </summary>
        public const double RiftOverlap = 1.08, RiftJitter = 0.15, RiftSink = 0.12;

        /// <summary>
        /// Les deux lèvres d'un tronçon débordent le creux de la faille (2,5 m) : il est large de <see cref="RiftSpread"/> fois la bande,
        /// et haut de <see cref="RiftHeight"/> m (une faille basse : on voit par-dessus).
        /// </summary>
        public const double RiftSpread = 1.4, RiftHeight = 0.9;

        /// <summary>
        /// Les tronçons de la faille <paramref name="id"/> d'emprise <paramref name="points"/> (m), dans l'ordre de leur rang : la bande est
        /// découpée le long de son grand axe (celui du plus long côté du polygone : une bande en biais garde son sens) en tronçons égaux,
        /// au pas le plus proche de la longueur de la fiche ; ils couvrent la bande sur toute sa longueur, sans trou ni débord au-delà de ses bouts, leurs lèvres
        /// de part et d'autre du creux (<see cref="RiftSpread"/>), chacun pénétrant ses voisins (<see cref="RiftOverlap"/>). Sens (un demi-tour tiré du rang) et
        /// hauteur de chaque tronçon sont tirés de l'identifiant et du rang. Posés à part (<see cref="Loose"/>).
        /// </summary>
        public static IReadOnlyList<FortMineProp> RiftModules(string id, IReadOnlyList<(double X, double Z)> points, DeviceTier tier = DeviceTier.Full)
        {
            var result = new List<FortMineProp>();
            if (PieceFor(id) != FortMinePiece.Rift || points is null || points.Count < 3) return result;
            var f = FrameOf(points);
            if (!(f.Length > 0) || !(f.Depth > 0)) return result;
            var sheet = SizeOf(RiftModel);
            double step = sheet.Width * Pitch(tier);
            int n = (int)Math.Max(1, Math.Min(MaxRiftModules, Math.Round(f.Length / step, MidpointRounding.AwayFromZero)));
            double along = n == 1 ? f.Length : Math.Min(f.Length, f.Length / n * RiftOverlap), yaw = YawOf(f.DirX, f.DirZ);
            for (int i = 0; i < n; i++)
            {
                double u = n == 1 ? f.A0 + f.Length / 2 : f.A0 + along / 2 + i * (f.Length - along) / (n - 1);
                double height = RiftHeight * (1.0 - RiftJitter + 2 * RiftJitter * StyleRules.Variant(id + "/" + i + "/haut", 101) / 100.0);
                bool flip = StyleRules.Variant(id + "/" + i + "/sens", 2) == 1;
                result.Add(new FortMineProp(id + "/" + i, null, FortMinePiece.Rift, RiftModel, u * f.DirX + f.Mid * f.NormalX, u * f.DirZ + f.Mid * f.NormalZ,
                    along, f.Depth * RiftSpread, height, Turn(yaw + (flip ? 180.0 : 0.0)), RiftSink));
            }
            return result;
        }

        // --- Arche du col et pont des Murmures ---------------------------------------------------------------------------------------------

        /// <summary>
        /// Part de la largeur du modèle de l'arche entre les axes de ses deux piliers (mesurée sur le modèle fini) : l'arche est mise à
        /// l'échelle pour que ses piliers tombent sur les deux obstacles du col.
        /// </summary>
        public const double ArchPillarShare = 0.579;

        /// <summary>
        /// L'arche de Tripo est haute et épaisse (18 m de haut et 10 m de gravats pour 21 m de large) : sa hauteur et son épaisseur ne
        /// grandissent pas de plus de cette part, quelle que soit l'échelle que demande l'écart des piliers.
        /// </summary>
        public const double ArchMaxScale = 1.2;

        /// <summary>
        /// Relecture indépendante de la PR #357 : les piliers qu'une arche du plan couvre vraiment, parmi les obstacles
        /// <paramref name="ids"/> : le premier et le dernier (par leur numéro) de chaque groupe d'au moins deux piliers, ceux entre lesquels
        /// <see cref="Layout"/> pose l'arche. Un pilier seul de son groupe n'a pas d'arche, et les piliers du milieu d'un groupe de trois
        /// ou plus ne sont pas sous ses pieds : ils gardent leur habit d'avant (un rocher), au lieu de ne plus rien dessiner.
        /// </summary>
        public static IReadOnlyCollection<string> ArchPillars(IEnumerable<string> ids)
        {
            if (ids is null) throw new ArgumentNullException(nameof(ids));
            var covered = new HashSet<string>(StringComparer.Ordinal);
            foreach (var group in ids.Where(i => PieceFor(i) == FortMinePiece.Arch).Distinct(StringComparer.Ordinal).GroupBy(GroupOf, StringComparer.Ordinal))
            {
                var ordered = group.OrderBy(i => NumberOf(i) ?? 0).ThenBy(i => i, StringComparer.Ordinal).ToList();
                if (ordered.Count < 2) continue;
                covered.Add(ordered[0]);
                covered.Add(ordered[ordered.Count - 1]);
            }
            return covered;
        }

        /// <summary>L'arche est enfoncée d'autant (m) : ses piliers ne flottent pas sur la pente du col.</summary>
        public const double ArchSink = 0.3;

        /// <summary>
        /// L'arche du groupe <paramref name="group"/> entre les piliers de centres (<paramref name="ax"/>, <paramref name="az"/>) et
        /// (<paramref name="bx"/>, <paramref name="bz"/>) : son axe d'un pilier à l'autre, ses piliers sur les deux obstacles
        /// (<see cref="ArchPillarShare"/>), son épaisseur et sa hauteur à la même échelle, bornée par <see cref="ArchMaxScale"/>.
        /// </summary>
        public static FortMineProp ArchFor(string group, double ax, double az, double bx, double bz)
        {
            double dx = bx - ax, dz = bz - az, span = Math.Sqrt(dx * dx + dz * dz);
            var sheet = SizeOf(ArchModel);
            double width = span / ArchPillarShare, k = Math.Min(ArchMaxScale, width / sheet.Width);
            return new FortMineProp(group + "/arche", null, FortMinePiece.Arch, ArchModel, (ax + bx) / 2, (az + bz) / 2, width, sheet.Depth * k, sheet.Height * k,
                span > 1e-9 ? YawOf(dx / span, dz / span) : 0.0, ArchSink);
        }

        /// <summary>Le dessus de la chaussée du pont est à cette hauteur (m) au-dessus du sol de la rive, devant sa porte : une marche, au-dessus du creux sombre de la gorge.</summary>
        public const double BridgeDeckRise = 0.3;

        /// <summary>La travée du pont n'est ni plus courte ni plus longue que cela (m), quelle que soit l'échelle que lui donne sa largeur.</summary>
        public const double BridgeMinLength = 16.0, BridgeMaxLength = 40.0;

        /// <summary>
        /// Relecture indépendante de la PR #357 : comme l'arche, la hauteur du pont (ses pylônes, ses piles, et donc son enfoncement) ne
        /// grandit pas de plus de cette part, quelle que soit l'échelle que demande l'intervalle entre les culées.
        /// </summary>
        public const double BridgeMaxScale = 1.3;

        /// <summary>La chaussée du pont prend cette part de l'intervalle entre les deux culées (elles restent visibles de part et d'autre).</summary>
        public const double BridgeGapShare = 0.8;

        /// <summary>
        /// La première travée du pont du groupe <paramref name="group"/> entre les culées d'emprises données (m) : large de
        /// <see cref="BridgeGapShare"/> de l'intervalle entre elles, à l'échelle que donne cette largeur (longueur gardée entre
        /// <see cref="BridgeMinLength"/> et <see cref="BridgeMaxLength"/>, hauteur à la même échelle bornée par <see cref="BridgeMaxScale"/>), elle part de leur face du côté de la rive et s'avance
        /// au-dessus de la gorge, vers (<paramref name="outX"/>, <paramref name="outZ"/>) (vecteur unitaire le long d'un axe). Elle est
        /// enfoncée pour que sa chaussée soit au niveau de la rive (<see cref="BridgeDeck"/>, <see cref="BridgeDeckRise"/>) : ses piles
        /// descendent dans la gorge.
        /// </summary>
        public static FortMineProp BridgeFor(string group, (double MinX, double MinZ, double MaxX, double MaxZ) a, (double MinX, double MinZ, double MaxX, double MaxZ) b,
            int outX, int outZ)
        {
            double minX = Math.Min(a.MinX, b.MinX), minZ = Math.Min(a.MinZ, b.MinZ), maxX = Math.Max(a.MaxX, b.MaxX), maxZ = Math.Max(a.MaxZ, b.MaxZ);
            var sheet = SizeOf(BridgeModel);
            double gap = outX != 0 ? Math.Max(a.MinZ, b.MinZ) - Math.Min(a.MaxZ, b.MaxZ) : Math.Max(a.MinX, b.MinX) - Math.Min(a.MaxX, b.MaxX);
            double across = Math.Max(1.0, gap * BridgeGapShare), k = across / sheet.Depth;
            double length = Math.Max(BridgeMinLength, Math.Min(BridgeMaxLength, sheet.Width * k));
            // Le bout de la rive : la face des culées opposée à la gorge.
            double startX = outX > 0 ? minX : outX < 0 ? maxX : (minX + maxX) / 2, startZ = outZ > 0 ? minZ : outZ < 0 ? maxZ : (minZ + maxZ) / 2;
            double rise = Math.Min(BridgeMaxScale, k);   // échelle de la hauteur : celle de la chaussée aussi, pour qu'elle reste au niveau de la rive
            return new FortMineProp(group + "/pont", null, FortMinePiece.Bridge, BridgeModel, startX + outX * length / 2, startZ + outZ * length / 2, length, across,
                sheet.Height * rise, YawOf(outX, outZ), Math.Max(0.0, BridgeDeck * rise - BridgeDeckRise));
        }

        /// <summary>
        /// Côté de la gorge pour un pont entre deux culées : des deux côtés en travers de leur alignement, celui où l'on tombe, à
        /// <see cref="BridgeProbe"/> m, dans une gorge ou un ravin (<see cref="StyleRules.Ravine"/>) ; sinon le plus loin d'une route.
        /// </summary>
        public static (int X, int Z) GorgeSide(double midX, double midZ, bool abutmentsAlongZ, IReadOnlyList<(string Id, double MinX, double MinZ, double MaxX, double MaxZ)> boxes,
            IReadOnlyList<StyleRoad>? roads)
        {
            (int X, int Z) first = abutmentsAlongZ ? (-1, 0) : (0, -1), second = abutmentsAlongZ ? (1, 0) : (0, 1);
            bool Gorge((int X, int Z) side)
            {
                double x = midX + side.X * BridgeProbe, z = midZ + side.Z * BridgeProbe;
                foreach (var b in boxes)
                    if (StyleRules.Ravine(b.Id) && x >= b.MinX && x <= b.MaxX && z >= b.MinZ && z <= b.MaxZ) return true;
                return false;
            }
            bool g1 = Gorge(first), g2 = Gorge(second);
            if (g1 != g2) return g1 ? first : second;
            double Edge((int X, int Z) side) => roads == null || roads.Count == 0 ? 0.0 : TownRules.RoadAt(midX + side.X * BridgeProbe, midZ + side.Z * BridgeProbe, roads).Edge;
            return Edge(second) > Edge(first) + 1e-9 ? second : first;
        }

        public const double BridgeProbe = 12.0;

        // --- Décor sans obstacle : rails et wagonnets --------------------------------------------------------------------------------------

        /// <summary>Les chemins de la mine que longe une voie : ceux dont l'identifiant commence ainsi (le chemin de la bouche).</summary>
        public const string RailRoadPrefix = "chemin_de_la_bouche";

        /// <summary>Un chemin porte-t-il une voie ?</summary>
        public static bool RailRoad(string? roadId) =>
            roadId != null && (roadId == RailRoadPrefix || roadId.StartsWith(RailRoadPrefix + "_", StringComparison.Ordinal));

        /// <summary>
        /// La voie longe son chemin à cette distance (m) de son bord, à gauche dans le sens du chemin (au nord du chemin de la bouche, du
        /// côté de la bouche) : un wagonnet posé dessus reste à <see cref="ClearGap"/> du chemin.
        /// </summary>
        public const double RailRoadGap = 3.5;

        /// <summary>
        /// Écart gardé (m) entre le bord d'une pièce sans obstacle (rail, wagonnet) et une place à garder dégagée (<see cref="KeepClear"/>),
        /// une autre route ou un autre chemin ; un wagonnet le garde aussi avec le chemin de sa voie.
        /// </summary>
        public const double ClearGap = 2.5;

        /// <summary>Écart gardé (m) entre une pièce sans obstacle et un obstacle.</summary>
        public const double ObstacleGap = 0.6;

        /// <summary>Le dessus des rails, en part de la hauteur du modèle des rails : les roues d'un wagonnet y sont posées.</summary>
        public const double RailTop = 0.85;

        /// <summary>Nombre de wagonnets par voie selon la machine : un sur un téléphone, deux ailleurs.</summary>
        public static int Carts(DeviceTier tier) => tier == DeviceTier.Phone ? 1 : 2;

        /// <summary>
        /// Les places de l'aire où l'on s'arrête, où un rail ou un wagonnet gênerait : les places dégagées qui ne changent pas avec l'heure
        /// (<see cref="AdventureMap.ReliefClearings"/> : PNJ à leur place de jour, points sûrs, ateliers, nœuds de récolte, portes), les
        /// portes (<see cref="AdventureMap.Doors"/>) et les secrets (coffres, stèles). Les places qui changent avec l'heure n'y sont pas :
        /// la mise en place doit rester la même à toute heure, d'une visite à l'autre.
        /// </summary>
        public static IReadOnlyList<(double X, double Z)> KeepClear(AdventureMap whole)
        {
            if (whole is null) throw new ArgumentNullException(nameof(whole));
            var result = new List<(double X, double Z)>(whole.ReliefClearings);
            result.AddRange(whole.Doors.Select(d => (d.X, d.Z)));
            result.AddRange(whole.Secrets.Select(c => (c.X, c.Z)));
            return result;
        }

        /// <summary>Distance (m) du point (<paramref name="px"/>, <paramref name="pz"/>) au segment de centre, d'axe et de demi-longueur donnés.</summary>
        public static double SegmentDistance(double px, double pz, double x, double z, double ax, double az, double half)
        {
            double t = Math.Max(-half, Math.Min(half, (px - x) * ax + (pz - z) * az));
            double ex = px - (x + ax * t), ez = pz - (z + az * t);
            return Math.Sqrt(ex * ex + ez * ez);
        }

        // --- Toutes les pièces de l'aire -------------------------------------------------------------------------------------------------

        /// <summary>
        /// Toutes les pièces du kit de l'aire entière <paramref name="whole"/> (jamais l'Envers : vide), dans un ordre stable : celles des
        /// obstacles dans l'ordre de l'aire (une arche ou un pont avec le premier de ses deux obstacles), puis le décor sans obstacle
        /// (rails de chaque voie dans le sens du chemin, puis ses wagonnets). Calcul à faire une fois par aire (une centaine de pièces).
        /// </summary>
        public static IReadOnlyList<FortMineProp> Layout(AdventureMap whole, DeviceTier tier = DeviceTier.Full)
        {
            if (whole is null) throw new ArgumentNullException(nameof(whole));
            var result = new List<FortMineProp>();
            if (whole.Envers) return result;
            var boxes = new List<(string Id, double MinX, double MinZ, double MaxX, double MaxZ)>();
            var points = new List<List<(double X, double Z)>>();
            foreach (SpaceObstacle o in whole.Obstacles)
            {
                var pts = o.Points.Select(p => (X: p.X.Raw / 10000.0, Z: p.Z.Raw / 10000.0)).ToList();
                points.Add(pts);
                boxes.Add((o.Id, pts.Min(p => p.X), pts.Min(p => p.Z), pts.Max(p => p.X), pts.Max(p => p.Z)));
            }
            // Groupes numérotés : tentes (tournées vers leur cour), pierres levées (vers le centre du cercle), piliers de l'arche, culées du pont.
            var groups = boxes.Where(b => Grouped(PieceFor(b.Id))).GroupBy(b => GroupOf(b.Id), StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.OrderBy(b => NumberOf(b.Id) ?? 0).ThenBy(b => b.Id, StringComparer.Ordinal).ToList(), StringComparer.Ordinal);
            for (int at = 0; at < boxes.Count; at++)
            {
                var b = boxes[at];
                string id = b.Id;
                double cx = (b.MinX + b.MaxX) / 2, cz = (b.MinZ + b.MaxZ) / 2, dx = b.MaxX - b.MinX, dz = b.MaxZ - b.MinZ;
                if (!(dx > 0) || !(dz > 0)) continue;
                FortMinePiece piece = PieceFor(id);
                switch (piece)
                {
                    case FortMinePiece.MinerHouse:
                    {
                        string model = PlankHouse(id) ? PlankHouseModel : StoneHouseModel;
                        result.Add(Fitted(id, piece, model, b.MinX, b.MinZ, b.MaxX, b.MaxZ, DoorSide(model, b.MinX, b.MinZ, b.MaxX, b.MaxZ, whole.Roads)));
                        break;
                    }
                    case FortMinePiece.MinerChapel:
                    case FortMinePiece.Refuge:
                    case FortMinePiece.TollPost:
                    {
                        string model = ModelsOf(piece)[0];
                        result.Add(Fitted(id, piece, model, b.MinX, b.MinZ, b.MaxX, b.MaxZ, DoorSide(model, b.MinX, b.MinZ, b.MaxX, b.MaxZ, whole.Roads)));
                        break;
                    }
                    case FortMinePiece.Winch:
                    case FortMinePiece.Keep:
                    case FortMinePiece.Cage:
                    case FortMinePiece.WatchTower:
                    case FortMinePiece.CornerTower:
                        // L'avant (la porte du donjon, celle de la cage, l'échelle d'une tour) vers la route ou le chemin le plus proche.
                        result.Add(Fitted(id, piece, ModelsOf(piece)[0], b.MinX, b.MinZ, b.MaxX, b.MaxZ, TownRules.Facing(b.MinX, b.MinZ, b.MaxX, b.MaxZ, whole.Roads)));
                        break;
                    case FortMinePiece.Tent:
                    {
                        // Ronde : elle tient dans le petit côté de son emprise, son entrée vers le milieu des tentes de son groupe (la cour).
                        var group = groups[GroupOf(id)];
                        double gx = group.Average(g => (g.MinX + g.MaxX) / 2), gz = group.Average(g => (g.MinZ + g.MaxZ) / 2);
                        var sheet = SizeOf(TentModel);
                        double side = Math.Min(dx, dz), k = side / Math.Max(sheet.Width, sheet.Depth);
                        double yaw = group.Count > 1 ? Turn(Math.Atan2(gx - cx, gz - cz) * 180.0 / Math.PI) : 90.0 * StyleRules.Variant(id + "/lacet", 4);
                        result.Add(new FortMineProp(id, id, piece, TentModel, cx, cz, sheet.Width * k, sheet.Depth * k, sheet.Height * k, yaw, 0.0));
                        break;
                    }
                    case FortMinePiece.StandingStone:
                    {
                        var group = groups[GroupOf(id)];
                        double gx = group.Average(g => (g.MinX + g.MaxX) / 2), gz = group.Average(g => (g.MinZ + g.MaxZ) / 2);
                        string model = SplitStone(id) ? SplitStoneModel : StoneModel;
                        var sheet = SizeOf(model);
                        // Une face vers le centre du cercle ; la pierre déborde à peine de son emprise (StoneOverhang).
                        double k = 1.0 - StoneJitter + 2 * StoneJitter * StyleRules.Variant(id + "/haut", 101) / 100.0;
                        k = Math.Min(k, Math.Min(Math.Max(dx, dz) * StoneOverhang / sheet.Width, Math.Min(dx, dz) * StoneOverhang / sheet.Depth));
                        double yaw = group.Count > 1 ? Turn(Math.Atan2(gx - cx, gz - cz) * 180.0 / Math.PI) : 90.0 * StyleRules.Variant(id + "/lacet", 4);
                        result.Add(new FortMineProp(id, id, piece, model, cx, cz, sheet.Width * k, sheet.Depth * k, sheet.Height * k, yaw, 0.15));
                        break;
                    }
                    case FortMinePiece.Shard:
                    {
                        var sheet = SizeOf(ShardModel);
                        double side = Math.Min(dx, dz) * ShardSpread, k = side / Math.Max(sheet.Width, sheet.Depth);
                        double height = sheet.Height * k * (1.0 - ShardJitter + 2 * ShardJitter * StyleRules.Variant(id + "/haut", 101) / 100.0);
                        result.Add(new FortMineProp(id, id, piece, ShardModel, cx, cz, sheet.Width * k, sheet.Depth * k, height, StyleRules.Variant(id + "/lacet", 360), 0.1));
                        break;
                    }
                    case FortMinePiece.Rift:
                        result.AddRange(RiftModules(id, points[at], tier));
                        break;
                    case FortMinePiece.Arch:
                    case FortMinePiece.Bridge:
                    {
                        // Une seule pièce pour les deux obstacles du groupe, posée avec le premier.
                        var group = groups[GroupOf(id)];
                        if (group.Count < 2 || group[0].Id != id) break;
                        var first = group[0];
                        var last = group[group.Count - 1];
                        double ax = (first.MinX + first.MaxX) / 2, az = (first.MinZ + first.MaxZ) / 2, bx = (last.MinX + last.MaxX) / 2, bz = (last.MinZ + last.MaxZ) / 2;
                        if (piece == FortMinePiece.Arch)
                        {
                            result.Add(ArchFor(GroupOf(id), ax, az, bx, bz));
                            break;
                        }
                        bool alongZ = Math.Abs(bz - az) >= Math.Abs(bx - ax);
                        (int ox, int oz) = GorgeSide((ax + bx) / 2, (az + bz) / 2, alongZ, boxes, whole.Roads);
                        result.Add(BridgeFor(GroupOf(id), (first.MinX, first.MinZ, first.MaxX, first.MaxZ), (last.MinX, last.MinZ, last.MaxX, last.MaxZ), ox, oz));
                        break;
                    }
                }
            }
            Tracks(result, whole, boxes, tier);
            return result;
        }

        private static bool Grouped(FortMinePiece piece) =>
            piece == FortMinePiece.Tent || piece == FortMinePiece.StandingStone || piece == FortMinePiece.Arch || piece == FortMinePiece.Bridge;

        /// <summary>
        /// Les voies de la mine : le long de chaque chemin à voie (<see cref="RailRoad"/>), à <see cref="RailRoadGap"/> de son bord, des
        /// tronçons de rails bout à bout sur chaque portion droite du chemin (au pas le plus proche de la fiche : ils la remplissent
        /// exactement). Un tronçon n'est pas posé s'il touche un obstacle (ravins et gorges compris : relecture indépendante de la PR #357,
        /// une voie ne franchit pas un creux), s'approche à moins de <see cref="ClearGap"/> d'une place à
        /// garder dégagée ou d'une autre route. Puis les wagonnets (<see cref="Carts"/>) : le premier au bout de la voie (près de la
        /// bouche), les suivants vers son milieu, sur un tronçon posé, à <see cref="ClearGap"/> de toute route et de toute place.
        /// </summary>
        private static void Tracks(List<FortMineProp> result, AdventureMap whole, List<(string Id, double MinX, double MinZ, double MaxX, double MaxZ)> boxes, DeviceTier tier)
        {
            var clear = KeepClear(whole);
            var rails = SizeOf(RailsModel);
            var cart = SizeOf(CartModel);
            foreach (StyleRoad road in whole.Roads)
            {
                if (!RailRoad(road.Id)) continue;
                var others = whole.Roads.Where(r => !ReferenceEquals(r, road)).ToList();
                bool Free(double x, double z, double ax, double az, double half, double radius, IReadOnlyList<StyleRoad> keepOff)
                {
                    foreach ((double px, double pz) in clear)
                        if (SegmentDistance(px, pz, x, z, ax, az, half) < ClearGap + radius) return false;
                    for (int s = -1; s <= 1; s++)
                    {
                        double sx = x + ax * half * s, sz = z + az * half * s;
                        if (keepOff.Count > 0 && TownRules.RoadAt(sx, sz, keepOff).Edge < ClearGap + radius) return false;
                        foreach (var b in boxes)
                            if (sx > b.MinX - ObstacleGap - radius && sx < b.MaxX + ObstacleGap + radius
                                && sz > b.MinZ - ObstacleGap - radius && sz < b.MaxZ + ObstacleGap + radius) return false;
                    }
                    return true;
                }
                var laid = new List<FortMineProp>();
                int rank = 0;
                for (int leg = 0; leg + 1 < road.Points.Count; leg++)
                {
                    (double x0, double z0) = road.Points[leg];
                    (double x1, double z1) = road.Points[leg + 1];
                    double lx = x1 - x0, lz = z1 - z0, length = Math.Sqrt(lx * lx + lz * lz);
                    if (length < 1e-6) continue;
                    double ax = lx / length, az = lz / length, off = road.Width / 2 + RailRoadGap;
                    double ox = -az * off, oz = ax * off;   // à gauche du sens du chemin
                    int n = (int)Math.Max(1, Math.Round(length / (rails.Width * Pitch(tier)), MidpointRounding.AwayFromZero));
                    double piece = length / n;
                    for (int i = 0; i < n; i++, rank++)
                    {
                        double x = x0 + ax * piece * (i + 0.5) + ox, z = z0 + az * piece * (i + 0.5) + oz;
                        if (!Free(x, z, ax, az, piece / 2, rails.Depth / 2, others)) continue;
                        laid.Add(new FortMineProp(road.Id + "/rail/" + rank.ToString(CultureInfo.InvariantCulture), null, FortMinePiece.Rails, RailsModel, x, z, piece,
                            rails.Depth, rails.Height, YawOf(ax, az), 0.0));
                    }
                }
                result.AddRange(laid);
                // Wagonnets : du bout de la voie vers son début, à des places espacées ; chacun sur un tronçon posé.
                int wanted = Math.Min(Carts(tier), laid.Count), placed = 0, next = laid.Count - 1;
                int gap = Math.Max(1, laid.Count / (Carts(tier) + 1));
                while (placed < wanted && next >= 0)
                {
                    FortMineProp under = laid[next];
                    (double ax, double az) = AxisOf(under.Yaw);
                    if (Free(under.X, under.Z, ax, az, cart.Width / 2, cart.Depth / 2, whole.Roads))
                    {
                        bool flip = StyleRules.Variant(under.Id + "/wagonnet", 2) == 1;
                        result.Add(new FortMineProp(road.Id + "/wagonnet/" + (placed + 1).ToString(CultureInfo.InvariantCulture), null, FortMinePiece.Cart, CartModel,
                            under.X, under.Z, cart.Width, cart.Depth, cart.Height, Turn(under.Yaw + (flip ? 180.0 : 0.0)), -rails.Height * RailTop));
                        placed++;
                        next -= gap;
                    }
                    else next--;
                }
            }
        }

        /// <summary>
        /// Points du sol (m) sous une pièce : elle est posée sur le plus bas des trois (son pied ne flotte jamais). Le pont : le sol de la
        /// rive, à son bout intact (la gorge sous lui est plus basse) ; l'arche : ses deux piliers et son milieu ; toute autre : son centre
        /// et les deux bouts de son axe x.
        /// </summary>
        public static ((double X, double Z) A, (double X, double Z) B, (double X, double Z) C) GroundSpots(FortMineProp prop)
        {
            (double ax, double az) = AxisOf(prop.Yaw);
            if (prop.Piece == FortMinePiece.Bridge)
            {
                double back = Math.Max(0.0, prop.Width / 2 - 1.0);
                var bank = (prop.X - ax * back, prop.Z - az * back);
                return (bank, bank, bank);
            }
            double half = prop.Width / 2 * (prop.Piece == FortMinePiece.Arch ? ArchPillarShare : 1.0);
            return ((prop.X, prop.Z), (prop.X - ax * half, prop.Z - az * half), (prop.X + ax * half, prop.Z + az * half));
        }

        // --- Partage entre la zone et les cases --------------------------------------------------------------------------------------------

        /// <summary>Le centre de la pièce est-il dans le rectangle donné (bords compris) ? La zone pose celles de sa fenêtre, les cases les autres.</summary>
        public static bool Inside(FortMineProp prop, (double MinX, double MinZ, double MaxX, double MaxZ) rect) =>
            prop.X >= rect.MinX && prop.X <= rect.MaxX && prop.Z >= rect.MinZ && prop.Z <= rect.MaxZ;

        /// <summary>
        /// Les pièces de <paramref name="layout"/> que pose la vue de la zone : celles dont le centre est sous sa fenêtre peinte
        /// (<paramref name="covered"/> : la fenêtre de la session et sa marge, <c>SpaceView.Covered</c>) ; toutes sans fenêtre (null : l'aire
        /// est dessinée d'un bloc, il n'y a pas de cases). La session ne reçoit que les obstacles qui touchent sa fenêtre sans marge
        /// (<see cref="AdventureMap.WindowOf"/>) : la zone pose donc aussi, d'après l'aire entière, les pièces des obstacles absents de la
        /// session et les pièces posées à part (<see cref="Beyond"/>).
        /// </summary>
        public static IEnumerable<FortMineProp> ForZone(IEnumerable<FortMineProp> layout, (double MinX, double MinZ, double MaxX, double MaxZ)? covered)
        {
            if (layout is null) throw new ArgumentNullException(nameof(layout));
            return covered is (double, double, double, double) rect ? layout.Where(p => Inside(p, rect)) : layout;
        }

        /// <summary>
        /// Parmi les pièces de la zone (<see cref="ForZone"/>), celles qui ne sont pas posées avec un obstacle de la session
        /// (<paramref name="session"/>) : les pièces posées à part (<see cref="Loose"/>), et celles des obstacles de l'aire entière absents
        /// de la session.
        /// </summary>
        public static IEnumerable<FortMineProp> Beyond(IEnumerable<FortMineProp> layout, IEnumerable<SpaceObstacle> session,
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
        public static IEnumerable<FortMineProp> ForCell(IEnumerable<FortMineProp> layout, double x0, double z0, double x1, double z1,
            (double MinX, double MinZ, double MaxX, double MaxZ)? hole)
        {
            if (layout is null) throw new ArgumentNullException(nameof(layout));
            return layout.Where(p => p.X >= x0 && p.X < x1 && p.Z >= z0 && p.Z < z1 && !(hole is (double, double, double, double) rect && Inside(p, rect)));
        }

        // --- Géométrie -------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Repère d'une bande : sens de son grand axe (celui du plus long côté du polygone ; x croissant, sinon z croissant), perpendiculaire
        /// (vers les x ou les z croissants), étendue le long de l'axe (de <c>A0</c>, sur <c>Length</c>), milieu et épaisseur en travers.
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

        /// <summary>Lacet (degrés, sens de Unity) qui met l'axe x d'un modèle le long de (<paramref name="dx"/>, <paramref name="dz"/>).</summary>
        public static double YawOf(double dx, double dz) => Turn(-Math.Atan2(dz, dx) * 180.0 / Math.PI);

        /// <summary>Lacet (degrés, sens de Unity) qui tourne l'avant d'un modèle (+z) vers le côté (<paramref name="x"/>, <paramref name="z"/>).</summary>
        public static double FacingYaw(int x, int z) => x > 0 ? 90.0 : x < 0 ? 270.0 : z < 0 ? 180.0 : 0.0;

        /// <summary>Le sens de l'axe x d'une pièce posée (vecteur unitaire au sol), d'après son lacet.</summary>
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
