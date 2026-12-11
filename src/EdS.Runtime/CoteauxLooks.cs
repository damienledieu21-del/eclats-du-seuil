using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EdS.Domain.Space;

namespace EdS.Runtime
{
    /// <summary>V3.15.5 : ce que dessine une pièce du kit des coteaux, des hautes collines et de l'autel de l'Aube (<see cref="CoteauxLooks"/>).</summary>
    public enum CoteauxPiece
    {
        /// <summary>Rien de propre au kit.</summary>
        None = 0,

        /// <summary>Château viticole (« maison_chateau…_vignes ») : le corps de logis, sa porte vers l'allée.</summary>
        Chateau = 1,

        /// <summary>Tour du château (« tour_chateau…_vignes… ») : une tour ronde à chaque bout du logis.</summary>
        Tower = 2,

        /// <summary>Pressoir (« grange_pressoir…_vignes ») : la halle ouverte et sa presse à vis.</summary>
        Press = 3,

        /// <summary>Chai (« grange_chai…_vignes ») : le cellier et ses barriques.</summary>
        Cellar = 4,

        /// <summary>Cuve de vendange (décor sans obstacle : cours du pressoir et du chai).</summary>
        Vat = 5,

        /// <summary>Charrette de vendange (décor sans obstacle : cours du pressoir et du chai, bout des rangs de vigne).</summary>
        Cart = 6,

        /// <summary>Bergerie des hautes collines (« grange_bergerie…_bergers »).</summary>
        Sheepfold = 7,

        /// <summary>Mur de l'enclos de pierre (« mur_enclos…_bergers… ») : des pans de pierres sèches bout à bout.</summary>
        PenWall = 8,

        /// <summary>Cairn de la crête (« bloc_cairn…_bergers… »).</summary>
        Cairn = 9,

        /// <summary>Mouton (décor sans obstacle : dans l'enclos et autour de la bergerie ; ce n'est pas une créature du jeu).</summary>
        Sheep = 10,

        /// <summary>Chèvre (décor sans obstacle, comme le mouton).</summary>
        Goat = 11,

        /// <summary>Autel de l'Aube, point sûr de l'Envers (« envers_autel_de_l_aube », <see cref="EnversPiece.DawnAltar"/>) : la seule pièce du kit posée dans l'Envers.</summary>
        Altar = 12,
    }

    /// <summary>
    /// V3.15.5 : une pièce posée du kit : le modèle, son centre au sol (m), la taille qu'il prend (le long de son grand côté, en travers,
    /// en hauteur ; m), son lacet (degrés autour de la verticale, sens de Unity : à 0, le grand côté du modèle suit x et son avant regarde
    /// vers +z) et ce dont il est enfoncé dans le sol (m).
    /// </summary>
    public readonly struct CoteauxProp
    {
        public CoteauxProp(string id, string? obstacle, CoteauxPiece piece, string model, double x, double z, double along, double across, double height,
            double yaw, double sink)
        {
            Id = id;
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

        /// <summary>Nom unique de la pièce (l'identifiant de son obstacle, suivi du rang pour un pan de mur ; un nom de décor sinon).</summary>
        public string Id { get; }

        /// <summary>L'obstacle habillé ; null pour un décor sans obstacle (cuve, charrette, mouton, chèvre).</summary>
        public string? Obstacle { get; }

        public CoteauxPiece Piece { get; }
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
    /// V3.15.5 (décision de Damien du 10 décembre 2026 : « modèles Tripo… des coteaux, des collines… et de l'autel de l'Aube ») : l'habit
    /// des coteaux du château viticole (V2.33), des hautes collines (V2.34) et de l'autel de l'Aube, sans Unity. Chaque obstacle concerné
    /// prend une pièce par son identifiant (<see cref="PieceFor"/>) ; <see cref="Layout"/> donne toutes les pièces de l'aire entière,
    /// toujours les mêmes d'une partie, d'une machine et d'une vue à l'autre : le logis du château, sa porte vers l'allée, une tour ronde à
    /// chacun de ses bouts, le pressoir et le chai tournés vers la cour, la bergerie, son pignon à la porte vers l'enclos, l'enclos en pans de pierres sèches
    /// bout à bout (sans trou ni débord), les cairns de la crête et, sans obstacle, des cuves et des charrettes de vendange (cours du
    /// pressoir et du chai, bout des rangs de vigne), des moutons et des chèvres (dans l'enclos, autour de la bergerie). L'autel de l'Aube
    /// se pose à part, dans l'Envers (<see cref="AltarFor"/>). Douze modèles Tripo (<see cref="Models"/>, cherchés dans
    /// <see cref="AssetFolder"/>). La vue de la zone pose les pièces dont le centre est sous sa fenêtre peinte (<see cref="ForZone"/>), les
    /// cases les autres (<see cref="ForCell"/>) : ni double, ni manque. Si le modèle d'une pièce manque, Unity garde l'habit d'avant
    /// (maison, tour et grange du catalogue, muret de pierres sèches, rocher ; prisme clair ou ancien modèle pour l'autel) et le décor sans
    /// obstacle n'est pas posé. Affichage seulement : aucun obstacle, aucune règle, aucune donnée du moteur ne change ; à part l'autel,
    /// rien dans l'Envers (le reflet des lieux y garde ses propres pièces, <see cref="EnversLieux"/>).
    /// </summary>
    public static class CoteauxLooks
    {
        /// <summary>Dossier des modèles dans Unity (<c>Resources/Coteaux/&lt;nom&gt;</c>).</summary>
        public const string Folder = "Coteaux/";

        /// <summary>Dossier des modèles dans le projet Unity : <c>&lt;nom&gt;.fbx</c>, <c>&lt;nom&gt;_couleur.jpg</c>, <c>&lt;nom&gt;_normale.png</c> à plat.</summary>
        public const string AssetFolder = "Assets/EdS/Modeles/Resources/Coteaux";

        public const string ChateauModel = "chateau_viticole_coteaux", TowerModel = "tour_chateau_coteaux", PressModel = "pressoir_coteaux",
            CellarModel = "chai_coteaux", VatModel = "cuve_coteaux", CartModel = "charrette_vendange_coteaux", SheepfoldModel = "bergerie_collines",
            PenWallModel = "enclos_pierre_collines", CairnModel = "cairn_collines", SheepModel = "mouton_collines", GoatModel = "chevre_collines",
            AltarModel = "autel_aube";

        /// <summary>Les douze modèles du kit, dans l'ordre des fiches de l'atelier (C01 à A12, <c>scripts/atelier/coteaux/modeles.json</c>).</summary>
        public static readonly IReadOnlyList<string> Models = Array.AsReadOnly(new[]
        {
            ChateauModel, TowerModel, PressModel, CellarModel, VatModel, CartModel, SheepfoldModel, PenWallModel, CairnModel, SheepModel, GoatModel,
            AltarModel,
        });

        /// <summary>
        /// Taille de chaque modèle fini (grand côté au sol, petit côté au sol, hauteur ; m), mesurée après la finition de l'atelier
        /// (<c>scripts/atelier/coteaux/mesures.json</c>) : Tripo respecte mal les proportions demandées, la fiche suit donc le modèle reçu.
        /// </summary>
        private static readonly Dictionary<string, (double Long, double Short, double Height)> Sizes = new Dictionary<string, (double, double, double)>
        {
            [ChateauModel] = (24.0, 12.65, 15.0),
            [TowerModel] = (4.24, 4.23, 16.0),
            [PressModel] = (10.0, 7.71, 6.17),
            [CellarModel] = (12.01, 5.16, 3.61),
            [VatModel] = (2.0, 1.52, 2.07),
            [CartModel] = (3.79, 2.29, 2.47),
            [SheepfoldModel] = (9.99, 8.37, 5.86),
            [PenWallModel] = (4.0, 1.22, 1.38),
            [CairnModel] = (1.58, 1.41, 2.8),
            [SheepModel] = (1.25, 0.44, 0.96),
            [GoatModel] = (1.2, 0.43, 1.06),
            [AltarModel] = (2.0, 1.68, 1.65),
        };

        /// <summary>Taille de la fiche du modèle <paramref name="model"/> (grand côté, petit côté, hauteur ; m) ; nulle pour un nom inconnu.</summary>
        public static (double Long, double Short, double Height) SizeOf(string? model) =>
            model != null && Sizes.TryGetValue(model, out var size) ? size : (0.0, 0.0, 0.0);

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

        /// <summary>Étiquettes des lieux (V2.33 : « _vignes » ; V2.34 : « _bergers »).</summary>
        public const string VineLabel = "vignes", ShepherdLabel = "bergers";

        private static readonly (string Prefix, string Label, CoteauxPiece Piece)[] Prefixes =
        {
            ("maison_chateau_", VineLabel, CoteauxPiece.Chateau),
            ("tour_chateau_", VineLabel, CoteauxPiece.Tower),
            ("grange_pressoir_", VineLabel, CoteauxPiece.Press),
            ("grange_chai_", VineLabel, CoteauxPiece.Cellar),
            ("grange_bergerie_", ShepherdLabel, CoteauxPiece.Sheepfold),
            ("mur_enclos_", ShepherdLabel, CoteauxPiece.PenWall),
            ("bloc_cairn_", ShepherdLabel, CoteauxPiece.Cairn),
        };

        /// <summary>
        /// Pièce de l'obstacle <paramref name="id"/> : par le début de son identifiant, s'il porte l'étiquette de son lieu (« …_vignes » ou
        /// « …_vignes_ouest », « …_bergers_3 ») ; <see cref="CoteauxPiece.None"/> pour tout autre (les haies, les rangs de vigne, la maison
        /// du berger, la tour de signal et les granges d'ailleurs gardent leur habit).
        /// </summary>
        public static CoteauxPiece PieceFor(string? id)
        {
            if (string.IsNullOrEmpty(id)) return CoteauxPiece.None;
            string key = id!, padded = "_" + key + "_";
            foreach ((string prefix, string label, CoteauxPiece piece) in Prefixes)
                if (key.StartsWith(prefix, StringComparison.Ordinal) && padded.Contains("_" + label + "_")) return piece;
            return CoteauxPiece.None;
        }

        /// <summary>Le modèle d'une pièce ; null pour <see cref="CoteauxPiece.None"/>.</summary>
        public static string? ModelFor(CoteauxPiece piece) => piece switch
        {
            CoteauxPiece.Chateau => ChateauModel,
            CoteauxPiece.Tower => TowerModel,
            CoteauxPiece.Press => PressModel,
            CoteauxPiece.Cellar => CellarModel,
            CoteauxPiece.Vat => VatModel,
            CoteauxPiece.Cart => CartModel,
            CoteauxPiece.Sheepfold => SheepfoldModel,
            CoteauxPiece.PenWall => PenWallModel,
            CoteauxPiece.Cairn => CairnModel,
            CoteauxPiece.Sheep => SheepModel,
            CoteauxPiece.Goat => GoatModel,
            CoteauxPiece.Altar => AltarModel,
            _ => null,
        };

        /// <summary>Une pièce de plus de 3 m de haut cache le héros : elle est enregistrée comme occulteur (fondue ou coupée comme les murs).</summary>
        public static bool Occludes(CoteauxProp prop) => prop.Height >= OccluderHeight;

        public const double OccluderHeight = 3.0;

        /// <summary>
        /// Modèles posés par dizaines (pans de l'enclos, cairns, cuves, charrettes, moutons, chèvres) : leur matière est instanciée par
        /// l'éditeur, comme celles des pièces du Bourg ; les pièces uniques (château, tours, pressoir, chai, bergerie, autel) non.
        /// </summary>
        public static bool Instanced(string? model) =>
            model == PenWallModel || model == CairnModel || model == VatModel || model == CartModel || model == SheepModel || model == GoatModel;

        // --- Bâtiments ---------------------------------------------------------------------------------------------------------------

        /// <summary>Un bâtiment est étiré au plus de cette part sur chaque côté pour remplir son emprise (au-delà, il reste au centre).</summary>
        public const double BuildingStretch = 1.25;

        /// <summary>Deux grands côtés à moins de cet écart (m) d'une route sont à égalité : c'est alors le côté de la cour qui porte la porte.</summary>
        public const double FacingTie = 0.5;

        /// <summary>
        /// Le côté que regarde la porte d'un bâtiment d'emprise donnée : celui de ses deux grands côtés qui est le plus près d'une route ou
        /// d'un sentier ; à égalité (<see cref="FacingTie"/>) ou sans route, celui qui regarde <paramref name="toward"/> (la cour : le château
        /// pour le pressoir et le chai) ; sinon le sud, ou l'ouest pour une emprise en long sur z.
        /// </summary>
        public static (int X, int Z) Facing(double minX, double minZ, double maxX, double maxZ, IReadOnlyList<StyleRoad>? roads, (double X, double Z)? toward)
        {
            double dx = maxX - minX, dz = maxZ - minZ, cx = (minX + maxX) / 2, cz = (minZ + maxZ) / 2;
            bool alongX = dx >= dz;
            (int X, int Z) first = alongX ? (0, -1) : (-1, 0), second = alongX ? (0, 1) : (1, 0);
            if (roads != null && roads.Count > 0)
            {
                double Edge((int X, int Z) side) => TownRules.RoadAt(cx + side.X * (dx / 2 + 1), cz + side.Z * (dz / 2 + 1), roads).Edge;
                double a = Edge(first), b = Edge(second);
                if (b < a - FacingTie) return second;
                if (a < b - FacingTie) return first;
            }
            if (toward is (double tx, double tz))
            {
                double along = (tx - cx) * second.X + (tz - cz) * second.Z;
                if (along > 1e-9) return second;
            }
            return first;
        }

        /// <summary>
        /// Relecture indépendante de la PR #356 : une emprise vide (largeur ou profondeur nulle) donnerait une pièce d'échelle nulle ; les
        /// pièces d'une seule tenue (<see cref="Building"/>, <see cref="Sheepfold"/>, <see cref="Tower"/>, <see cref="Cairn"/>,
        /// <see cref="AltarFor"/>) la refusent (<see cref="ArgumentOutOfRangeException"/>) et <see cref="Layout"/> saute un tel obstacle.
        /// Le bâtiment de modèle <paramref name="model"/> sur l'emprise donnée : son grand côté suit le grand côté de l'emprise, sa porte
        /// (l'avant du modèle) regarde <see cref="Facing"/>. Le modèle garde ses proportions (échelle unique : il tient dans l'emprise),
        /// puis il est étiré au plus de <see cref="BuildingStretch"/> par côté pour la remplir.
        /// </summary>
        public static CoteauxProp Building(string id, CoteauxPiece piece, string model, double minX, double minZ, double maxX, double maxZ,
            IReadOnlyList<StyleRoad>? roads, (double X, double Z)? toward = null)
        {
            if (!(maxX > minX) || !(maxZ > minZ)) throw new ArgumentOutOfRangeException(nameof(maxX), "emprise vide");
            double dx = maxX - minX, dz = maxZ - minZ, cx = (minX + maxX) / 2, cz = (minZ + maxZ) / 2;
            bool alongX = dx >= dz;
            (int X, int Z) facing = Facing(minX, minZ, maxX, maxZ, roads, toward);
            var sheet = SizeOf(model);
            double spanAlong = alongX ? dx : dz, spanAcross = alongX ? dz : dx;
            double k = Math.Min(spanAlong / sheet.Long, spanAcross / sheet.Short);
            double along = Math.Min(spanAlong, sheet.Long * k * BuildingStretch), across = Math.Min(spanAcross, sheet.Short * k * BuildingStretch);
            return new CoteauxProp(id, id, piece, model, cx, cz, along, across, sheet.Height * k, FacingYaw(facing.X, facing.Z), BuildingSink);
        }

        /// <summary>Un bâtiment est enfoncé d'autant (m) : son soubassement ne flotte pas sur une pente.</summary>
        public const double BuildingSink = 0.12;

        /// <summary>
        /// La bergerie reçue de Tripo est une grange de pierre à la porte en pignon, presque aussi large que longue : son toit déborde
        /// l'emprise de <see cref="SheepfoldOverhang"/> en travers (ses murs restent dedans), et elle est allongée au plus de
        /// <see cref="SheepfoldStretch"/> le long de son faîte pour remplir l'emprise, bien plus longue.
        /// </summary>
        public const double SheepfoldOverhang = 1.12, SheepfoldStretch = 1.5;

        /// <summary>
        /// La bergerie sur l'emprise donnée : son faîte suit le grand côté de l'emprise, et son pignon à la porte (le bout +x du modèle)
        /// regarde l'enclos <paramref name="pen"/> (le centre de l'enclos le plus proche : les bêtes passent de l'un à l'autre) ; sans
        /// enclos, le bout le plus près d'une route ; sinon l'ouest, ou le sud pour une emprise en long sur z.
        /// </summary>
        public static CoteauxProp Sheepfold(string id, double minX, double minZ, double maxX, double maxZ, IReadOnlyList<StyleRoad>? roads, (double X, double Z)? pen)
        {
            if (!(maxX > minX) || !(maxZ > minZ)) throw new ArgumentOutOfRangeException(nameof(maxX), "emprise vide");
            double dx = maxX - minX, dz = maxZ - minZ, cx = (minX + maxX) / 2, cz = (minZ + maxZ) / 2;
            bool alongX = dx >= dz;
            (int X, int Z) low = alongX ? (-1, 0) : (0, -1), high = alongX ? (1, 0) : (0, 1), door = low;
            if (pen is (double px, double pz))
            {
                if ((px - cx) * high.X + (pz - cz) * high.Z > 1e-9) door = high;
            }
            else if (roads != null && roads.Count > 0)
            {
                double Edge((int X, int Z) side) => TownRules.RoadAt(cx + side.X * (dx / 2 + 1), cz + side.Z * (dz / 2 + 1), roads).Edge;
                if (Edge(high) < Edge(low) - FacingTie) door = high;
            }
            var sheet = SizeOf(SheepfoldModel);
            double spanAlong = alongX ? dx : dz, spanAcross = alongX ? dz : dx;
            double k = Math.Min(spanAlong / sheet.Long, spanAcross * SheepfoldOverhang / sheet.Short);
            double along = Math.Min(spanAlong, sheet.Long * k * SheepfoldStretch);
            return new CoteauxProp(id, id, CoteauxPiece.Sheepfold, SheepfoldModel, cx, cz, along, sheet.Short * k, sheet.Height * k, AxisYaw(door.X, door.Z), BuildingSink);
        }

        /// <summary>
        /// Le côté de la porte d'un bâtiment posé : l'avant du modèle (+z), sauf la bergerie, dont la porte est en pignon, au bout +x du
        /// modèle. C'est de ce côté que la vue accroche la lanterne de porte et que se range la cour.
        /// </summary>
        public static (int X, int Z) DoorSide(CoteauxProp prop)
        {
            if (prop.Piece != CoteauxPiece.Sheepfold) return FacingOf(prop.Yaw);
            (double ax, double az) = AxisOf(prop.Yaw);
            return ((int)Math.Round(ax, MidpointRounding.AwayFromZero), (int)Math.Round(az, MidpointRounding.AwayFromZero));
        }

        /// <summary>Une tour est grandie en hauteur au plus de cette part, et jamais abaissée sous cette part, par rapport à sa fiche.</summary>
        public const double TowerMinRise = 0.85, TowerMaxRise = 1.2;

        /// <summary>
        /// La tour d'emprise donnée : elle remplit son emprise, haute comme sa fiche à cette largeur (entre <see cref="TowerMinRise"/> et
        /// <see cref="TowerMaxRise"/>), son avant tourné vers le dehors du logis <paramref name="keep"/> (le long du grand côté du logis :
        /// la tour de l'ouest regarde l'ouest) ; sans logis, un quart de tour tiré de son identifiant.
        /// </summary>
        public static CoteauxProp Tower(string id, double minX, double minZ, double maxX, double maxZ, (double MinX, double MinZ, double MaxX, double MaxZ)? keep)
        {
            if (!(maxX > minX) || !(maxZ > minZ)) throw new ArgumentOutOfRangeException(nameof(maxX), "emprise vide");
            double dx = maxX - minX, dz = maxZ - minZ, cx = (minX + maxX) / 2, cz = (minZ + maxZ) / 2;
            var sheet = SizeOf(TowerModel);
            double rise = Math.Max(TowerMinRise, Math.Min(TowerMaxRise, Math.Sqrt(dx / sheet.Long * (dz / sheet.Short))));
            double yaw = 90.0 * StyleRules.Variant(id + "/lacet", 4);
            if (keep is (double kx0, double kz0, double kx1, double kz1))
            {
                bool alongX = kx1 - kx0 >= kz1 - kz0;
                double side = alongX ? cx - (kx0 + kx1) / 2 : cz - (kz0 + kz1) / 2;
                yaw = alongX ? FacingYaw(side < 0 ? -1 : 1, 0) : FacingYaw(0, side < 0 ? -1 : 1);
            }
            // À un quart de tour, le grand côté du modèle (x) suit z : les deux mesures au sol s'échangent.
            bool turned = (int)Math.Round(yaw / 90.0, MidpointRounding.AwayFromZero) % 2 != 0;
            return new CoteauxProp(id, id, CoteauxPiece.Tower, TowerModel, cx, cz, turned ? dz : dx, turned ? dx : dz, sheet.Height * rise, yaw, BuildingSink);
        }

        // --- Enclos et cairns ----------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Pas des pans le long d'un mur d'enclos, selon la machine : sur un téléphone, chaque pan est allongé d'environ 40 % pour en poser
        /// moins (les pans remplissent ensuite l'emprise exactement) ; le PC modeste et le PC fort gardent la longueur de la fiche.
        /// </summary>
        public static double Pitch(DeviceTier tier) => tier == DeviceTier.Phone ? 1.4 : 1.0;

        /// <summary>Au plus tant de pans par mur (le mur nord de l'enclos, 32 m, en demande 5).</summary>
        public const int MaxWallModules = 48;

        /// <summary>La hauteur d'un pan varie de ± cette part autour de celle de sa fiche (crête irrégulière d'un pan à l'autre).</summary>
        public const double WallJitter = 0.06;

        /// <summary>Un pan d'enclos est enfoncé d'autant (m) : son pied ne flotte pas sur la pente des collines.</summary>
        public const double WallSink = 0.1;

        /// <summary>Un mur d'enclos est dessiné au moins épais de cette part de la fiche de son pan (l'emprise, 0,8 m, est plus mince que le pan reçu).</summary>
        public const double WallMinDepth = 1.0;

        /// <summary>
        /// Un pan est plus long que son pas de cette part : il pénètre ses voisins (les pierres du pan reçu s'arrêtent avant ses bouts, où
        /// ne dépassent que des touffes d'herbe : bout à bout, on verrait un jour entre deux pans) ; les pans des deux bouts restent dans l'emprise.
        /// </summary>
        public const double WallOverlap = 1.14;

        /// <summary>
        /// Les pans du mur d'enclos <paramref name="id"/> d'emprise donnée (m), dans l'ordre de leur rang : le mur est découpé le long de son
        /// grand axe en pans égaux, au plus près de la longueur de la fiche (arrondi de la longueur sur le pas, au moins 1, au plus
        /// <see cref="MaxWallModules"/>) : ils couvrent toute la longueur de l'emprise, sans trou ni débord aux bouts, chacun pénétrant ses
        /// voisins (<see cref="WallOverlap"/>).
        /// Sens (un demi-tour tiré de l'identifiant et du rang) et hauteur (± <see cref="WallJitter"/>) de chaque pan sont les mêmes partout.
        /// </summary>
        public static IReadOnlyList<CoteauxProp> WallModules(string id, double minX, double minZ, double maxX, double maxZ, DeviceTier tier = DeviceTier.Full)
        {
            var result = new List<CoteauxProp>();
            double dx = maxX - minX, dz = maxZ - minZ;
            if (!(dx > 0) || !(dz > 0)) return result;
            bool alongX = dx >= dz;
            var sheet = SizeOf(PenWallModel);
            double length = alongX ? dx : dz, depth = Math.Max(alongX ? dz : dx, sheet.Short * WallMinDepth), step = sheet.Long * Pitch(tier);
            int n = (int)Math.Max(1, Math.Min(MaxWallModules, Math.Round(length / step, MidpointRounding.AwayFromZero)));
            double a0 = alongX ? minX : minZ, mid = alongX ? (minZ + maxZ) / 2 : (minX + maxX) / 2;
            double along = n == 1 ? length : Math.Min(length, length / n * WallOverlap);
            for (int i = 0; i < n; i++)
            {
                double u = n == 1 ? a0 + length / 2 : a0 + along / 2 + i * (length - along) / (n - 1);
                double height = sheet.Height * (1.0 - WallJitter + 2 * WallJitter * StyleRules.Variant(id + "/" + i + "/haut", 101) / 100.0);
                double yaw = (alongX ? 0.0 : 90.0) + (StyleRules.Variant(id + "/" + i + "/sens", 2) == 1 ? 180.0 : 0.0);
                result.Add(new CoteauxProp(id + "/" + i, id, CoteauxPiece.PenWall, PenWallModel, alongX ? u : mid, alongX ? mid : u, along, depth, height,
                    Turn(yaw), WallSink));
            }
            return result;
        }

        /// <summary>La hauteur d'un cairn varie de ± cette part, d'après son identifiant, autour de celle de sa fiche grandie de <see cref="CairnRise"/>.</summary>
        public const double CairnJitter = 0.1, CairnRise = 1.1;

        /// <summary>
        /// Le cairn d'emprise donnée : son pied remplit le petit côté de son emprise (le cairn reçu est une flèche étroite : il est élargi
        /// plus qu'il n'est grandi, <see cref="CairnRise"/>), tourné d'un huitième de tour tiré de son identifiant.
        /// </summary>
        public static CoteauxProp Cairn(string id, double minX, double minZ, double maxX, double maxZ)
        {
            if (!(maxX > minX) || !(maxZ > minZ)) throw new ArgumentOutOfRangeException(nameof(maxX), "emprise vide");
            var sheet = SizeOf(CairnModel);
            double side = Math.Min(maxX - minX, maxZ - minZ), k = side / sheet.Long;
            double height = sheet.Height * CairnRise * (1.0 - CairnJitter + 2 * CairnJitter * StyleRules.Variant(id + "/haut", 101) / 100.0);
            return new CoteauxProp(id, id, CoteauxPiece.Cairn, CairnModel, (minX + maxX) / 2, (minZ + maxZ) / 2, side, sheet.Short * k, height,
                45.0 * StyleRules.Variant(id + "/lacet", 8), 0.08);
        }

        // --- Autel de l'Aube -----------------------------------------------------------------------------------------------------------

        /// <summary>L'autel regarde la place dégagée la plus proche si elle est à moins de cette distance (m) ; sinon le nord.</summary>
        public const double AltarReach = 30.0;

        /// <summary>
        /// L'autel de l'Aube sur l'emprise donnée (l'obstacle « envers_autel_de_l_aube » de l'Envers) : le modèle garde ses proportions et
        /// tient dans l'emprise ; son avant (le soleil levant gravé) regarde, au quart de tour près, la place la plus proche de
        /// <paramref name="places"/> (les places dégagées de l'aire, <see cref="AdventureMap.ReliefClearings"/> : points sûrs, mais aussi
        /// PNJ, ateliers, nœuds et portes ; la carte ne dit pas lesquelles sont des points sûrs), à <see cref="AltarReach"/> m au plus ;
        /// sinon le nord. Dans les données, la plus proche est bien son point sûr, 7 m au nord (vérifié par le test).
        /// </summary>
        public static CoteauxProp AltarFor(string id, double minX, double minZ, double maxX, double maxZ, IReadOnlyList<(double X, double Z)>? places)
        {
            if (!(maxX > minX) || !(maxZ > minZ)) throw new ArgumentOutOfRangeException(nameof(maxX), "emprise vide");
            double dx = maxX - minX, dz = maxZ - minZ, cx = (minX + maxX) / 2, cz = (minZ + maxZ) / 2;
            var sheet = SizeOf(AltarModel);
            (int X, int Z) facing = (0, 1);
            double best = AltarReach * AltarReach;
            if (places != null)
                foreach ((double px, double pz) in places)
                {
                    double ex = px - cx, ez = pz - cz, d = ex * ex + ez * ez;
                    if (d > best || d < 1e-9) continue;
                    best = d;
                    facing = Math.Abs(ex) > Math.Abs(ez) ? (ex > 0 ? 1 : -1, 0) : (0, ez > 0 ? 1 : -1);
                }
            // Avant vers ±z : le grand côté du modèle suit x ; vers ±x : il suit z.
            double spanAlong = facing.X == 0 ? dx : dz, spanAcross = facing.X == 0 ? dz : dx;
            double k = Math.Min(spanAlong / sheet.Long, spanAcross / sheet.Short);
            return new CoteauxProp(id, id, CoteauxPiece.Altar, AltarModel, cx, cz, sheet.Long * k, sheet.Short * k, sheet.Height * k,
                FacingYaw(facing.X, facing.Z), 0.03);
        }

        // --- Décor sans obstacle : cuves, charrettes, moutons, chèvres -------------------------------------------------------------------

        /// <summary>Écart gardé (m) entre le bord d'une pièce du décor et une route ou un sentier.</summary>
        public const double DecorRoadGap = 2.5;

        /// <summary>Écart gardé (m) entre le bord d'une pièce du décor et une place à garder dégagée (<see cref="KeepClear"/>).</summary>
        public const double DecorClearGap = 2.5;

        /// <summary>Écart gardé (m) entre le bord d'une pièce du décor et l'emprise d'un obstacle ; aucune pièce n'entre non plus dans un champ cultivé (<see cref="AdventureMap.AreaFields"/>).</summary>
        public const double DecorObstacleGap = 0.4;

        /// <summary>Une place prise est essayée plus loin du centre de sa cour, à ces parts de la distance ; au-delà, la pièce n'est pas posée.</summary>
        private static readonly double[] YardTries = { 1.0, 1.2, 1.4, 1.65 };

        /// <summary>
        /// Les places de l'aire où l'on s'arrête, où une cuve, une charrette ou une bête gênerait : les places dégagées qui ne changent pas
        /// avec l'heure (<see cref="AdventureMap.ReliefClearings"/> : PNJ à leur place de jour, points sûrs, ateliers, nœuds de récolte,
        /// portes), les portes (<see cref="AdventureMap.Doors"/>) et les secrets (coffres, stèles). Les places qui changent avec l'heure n'y
        /// sont pas : la mise en place doit rester la même à toute heure, d'une visite à l'autre.
        /// </summary>
        public static IReadOnlyList<(double X, double Z)> KeepClear(AdventureMap whole)
        {
            if (whole is null) throw new ArgumentNullException(nameof(whole));
            var result = new List<(double X, double Z)>(whole.ReliefClearings);
            result.AddRange(whole.Doors.Select(d => (d.X, d.Z)));
            result.AddRange(whole.Secrets.Select(c => (c.X, c.Z)));
            return result;
        }

        /// <summary>Demi-encombrement (m) d'une pièce du décor de grand côté <paramref name="along"/> et de petit côté <paramref name="across"/> : le rayon du cercle qui la contient.</summary>
        public static double Radius(double along, double across) => Math.Sqrt(along * along + across * across) / 2;

        /// <summary>
        /// Cour du pressoir, dans son repère (à droite de la porte, devant la porte ; m, depuis le centre de l'emprise) : pièce, lacet
        /// ajouté à celui du bâtiment, échelle. Deux cuves au coin de la halle, une charrette qui attend devant ; rien devant la presse.
        /// </summary>
        private static readonly (CoteauxPiece Piece, double Right, double Front, double Turn, double Scale)[] PressYard =
        {
            (CoteauxPiece.Vat, 7.2, 2.6, 30, 1.0),
            (CoteauxPiece.Vat, 7.6, -0.6, 200, 0.9),
            (CoteauxPiece.Cart, -4.6, 7.4, 78, 1.0),
        };

        /// <summary>Cour du chai : une cuve au coin, une charrette de côté.</summary>
        private static readonly (CoteauxPiece Piece, double Right, double Front, double Turn, double Scale)[] CellarYard =
        {
            (CoteauxPiece.Vat, -8.2, 2.4, 110, 1.05),
            (CoteauxPiece.Cart, 4.8, 7.6, 100, 0.95),
        };

        /// <summary>Abords de la bergerie, dans le repère de sa porte (à droite de la porte, vers l'avant de la porte) : quelques bêtes hors de l'enclos, le long de ses murs ; rien devant la porte.</summary>
        private static readonly (CoteauxPiece Piece, double Right, double Front, double Turn, double Scale)[] SheepfoldYard =
        {
            (CoteauxPiece.Goat, 6.8, 4.5, 40, 1.0),
            (CoteauxPiece.Sheep, 7.4, -1.5, 150, 1.05),
            (CoteauxPiece.Sheep, -6.6, -4.0, 250, 0.95),
            (CoteauxPiece.Goat, -7.2, 6.0, 320, 1.1),
        };

        /// <summary>Maille (m) du troupeau dans l'enclos : au plus une bête par maille ; marge (m) gardée au ras des murs.</summary>
        public const double FlockCell = 6.5, FlockMargin = 2.2;

        /// <summary>Dans l'enclos, une bête sur <see cref="FlockGoatOneIn"/> est une chèvre, les autres des moutons.</summary>
        public const int FlockGoatOneIn = 4;

        /// <summary>
        /// Part (sur 100) du troupeau de l'enclos gardée selon la machine : tout sur un PC fort, les trois quarts sur un PC modeste, la
        /// moitié sur un téléphone (les cours et les abords de la bergerie gardent leurs pièces partout).
        /// </summary>
        public static int FlockShare(DeviceTier tier) => tier == DeviceTier.Phone ? 50 : tier == DeviceTier.Modest ? 75 : 100;

        /// <summary>Une charrette attend à cette distance (m) du bout des rangs de vigne, du côté du château.</summary>
        public const double VineCartGap = 4.5;

        /// <summary>
        /// Groupe d'un obstacle : son identifiant jusqu'à l'étiquette de son lieu comprise (« mur_enclos_bergers_est_nord » :
        /// « mur_enclos_bergers »). Relecture indépendante de la PR #356 : les murs d'enclos sont donc groupés par leur étiquette seule ;
        /// deux enclos de même étiquette seraient pris pour un seul (un troupeau sur le rectangle qui les englobe). Les données n'en ont
        /// qu'un (le test les compte) : un second enclos demandera un nom de groupe à lui (« mur_enclos2_bergers_… »).
        /// </summary>
        public static string GroupOf(string id, string label)
        {
            if (id is null) throw new ArgumentNullException(nameof(id));
            int at = ("_" + id + "_").IndexOf("_" + label + "_", StringComparison.Ordinal);
            return at < 0 ? id : id.Substring(0, at + label.Length);
        }

        // --- Toutes les pièces de l'aire -------------------------------------------------------------------------------------------------

        /// <summary>
        /// Toutes les pièces du kit de l'aire entière <paramref name="whole"/> (jamais l'Envers : vide ; l'autel de l'Aube vient de
        /// <see cref="AltarFor"/>), dans un ordre stable : celles des obstacles dans l'ordre de l'aire (château, tours, pressoir, chai,
        /// bergerie, enclos en pans, cairns), puis le décor sans obstacle (cours du pressoir et du chai, abords de la bergerie, charrettes
        /// au bout des rangs de vigne, troupeau des enclos). Calcul à faire une fois par aire (quelques dizaines de pièces).
        /// </summary>
        public static IReadOnlyList<CoteauxProp> Layout(AdventureMap whole, DeviceTier tier = DeviceTier.Full)
        {
            if (whole is null) throw new ArgumentNullException(nameof(whole));
            var result = new List<CoteauxProp>();
            if (whole.Envers) return result;
            var boxes = new List<(string Id, List<(double X, double Z)> Points, double MinX, double MinZ, double MaxX, double MaxZ)>();
            foreach (SpaceObstacle o in whole.Obstacles)
            {
                if (o.Points.Count == 0) continue;
                var pts = o.Points.Select(p => (X: p.X.Raw / 10000.0, Z: p.Z.Raw / 10000.0)).ToList();
                boxes.Add((o.Id, pts, pts.Min(p => p.X), pts.Min(p => p.Z), pts.Max(p => p.X), pts.Max(p => p.Z)));
            }
            // Relecture indépendante de la PR #356 : une aire sans aucune pièce du kit ni rang de vigne (un intérieur, un dessous, une autre
            // région) n'a rien à mettre en place : ni places à garder dégagées, ni champs à relire.
            if (!boxes.Any(b => PieceFor(b.Id) != CoteauxPiece.None || VineLook.IsRow(b.Id))) return result;
            var keeps = boxes.Where(b => PieceFor(b.Id) == CoteauxPiece.Chateau).ToList();
            (double MinX, double MinZ, double MaxX, double MaxZ)? NearestKeep(double x, double z)
            {
                (double, double, double, double)? best = null;
                double bestD = double.MaxValue;
                foreach (var k in keeps)
                {
                    double ex = (k.MinX + k.MaxX) / 2 - x, ez = (k.MinZ + k.MaxZ) / 2 - z, d = ex * ex + ez * ez;
                    if (d < bestD) { bestD = d; best = (k.MinX, k.MinZ, k.MaxX, k.MaxZ); }
                }
                return best;
            }
            var pens = boxes.Where(b => PieceFor(b.Id) == CoteauxPiece.PenWall).GroupBy(b => GroupOf(b.Id, ShepherdLabel), StringComparer.Ordinal)
                .OrderBy(g => g.Key, StringComparer.Ordinal)
                .Select(g => (Id: g.Key, MinX: g.Min(b => b.MinX), MinZ: g.Min(b => b.MinZ), MaxX: g.Max(b => b.MaxX), MaxZ: g.Max(b => b.MaxZ))).ToList();
            (double X, double Z)? NearestPen(double x, double z)
            {
                (double, double)? best = null;
                double bestD = double.MaxValue;
                foreach (var p in pens)
                {
                    double ex = (p.MinX + p.MaxX) / 2 - x, ez = (p.MinZ + p.MaxZ) / 2 - z, d = ex * ex + ez * ez;
                    if (d < bestD) { bestD = d; best = ((p.MinX + p.MaxX) / 2, (p.MinZ + p.MaxZ) / 2); }
                }
                return best;
            }
            var yards = new List<(string Id, double X, double Z, (int X, int Z) Facing, (CoteauxPiece, double, double, double, double)[] Spots)>();
            foreach (var b in boxes)
            {
                double cx = (b.MinX + b.MaxX) / 2, cz = (b.MinZ + b.MaxZ) / 2;
                if (!(b.MaxX > b.MinX) || !(b.MaxZ > b.MinZ)) continue;   // emprise vide : aucune pièce
                switch (PieceFor(b.Id))
                {
                    case CoteauxPiece.Chateau:
                        result.Add(Building(b.Id, CoteauxPiece.Chateau, ChateauModel, b.MinX, b.MinZ, b.MaxX, b.MaxZ, whole.Roads));
                        break;
                    case CoteauxPiece.Tower:
                        result.Add(Tower(b.Id, b.MinX, b.MinZ, b.MaxX, b.MaxZ, NearestKeep(cx, cz)));
                        break;
                    case CoteauxPiece.Press:
                    case CoteauxPiece.Cellar:
                    {
                        CoteauxPiece piece = PieceFor(b.Id);
                        (double, double)? court = NearestKeep(cx, cz) is (double kx0, double kz0, double kx1, double kz1) ? ((kx0 + kx1) / 2, (kz0 + kz1) / 2) : ((double, double)?)null;
                        CoteauxProp barn = Building(b.Id, piece, ModelFor(piece)!, b.MinX, b.MinZ, b.MaxX, b.MaxZ, whole.Roads, court);
                        result.Add(barn);
                        yards.Add((b.Id, cx, cz, FacingOf(barn.Yaw), piece == CoteauxPiece.Press ? PressYard : CellarYard));
                        break;
                    }
                    case CoteauxPiece.Sheepfold:
                    {
                        CoteauxProp fold = Sheepfold(b.Id, b.MinX, b.MinZ, b.MaxX, b.MaxZ, whole.Roads, NearestPen(cx, cz));
                        result.Add(fold);
                        yards.Add((b.Id, cx, cz, DoorSide(fold), SheepfoldYard));
                        break;
                    }
                    case CoteauxPiece.PenWall:
                        result.AddRange(WallModules(b.Id, b.MinX, b.MinZ, b.MaxX, b.MaxZ, tier));
                        break;
                    case CoteauxPiece.Cairn:
                        result.Add(Cairn(b.Id, b.MinX, b.MinZ, b.MaxX, b.MaxZ));
                        break;
                }
            }

            // Décor sans obstacle : hors de tout obstacle, à l'écart des routes et des places où l'on s'arrête, et sans se toucher.
            var clear = KeepClear(whole);
            // Relecture indépendante de la PR #356 : ni dans un champ cultivé (ses sillons et ses villageois au travail sont posés par la vue).
            IReadOnlyList<StyleField> fields = whole.AreaFields(whole.Roads);
            var placed = new List<(double X, double Z, double Radius)>();
            bool Free(double x, double z, double radius)
            {
                if (whole.Roads.Count > 0 && TownRules.RoadAt(x, z, whole.Roads).Edge < DecorRoadGap + radius) return false;
                double keep = DecorClearGap + radius;
                foreach ((double px, double pz) in clear)
                    if ((px - x) * (px - x) + (pz - z) * (pz - z) < keep * keep) return false;
                foreach (StyleField f in fields)
                    if (x > f.MinX - radius && x < f.MaxX + radius && z > f.MinZ - radius && z < f.MaxZ + radius) return false;
                double gap = DecorObstacleGap + radius;
                // Par la boîte d'abord, puis par le polygone (la falaise de la crête est une bande en biais : sa boîte couvre toute la bergerie).
                foreach (var b in boxes)
                    if (x > b.MinX - gap && x < b.MaxX + gap && z > b.MinZ - gap && z < b.MaxZ + gap && StyleRules.InsideDistance(x, z, b.Points) > -gap) return false;
                foreach ((double qx, double qz, double qr) in placed)
                    if ((qx - x) * (qx - x) + (qz - z) * (qz - z) < (qr + radius) * (qr + radius)) return false;
                return true;
            }
            bool Add(string id, CoteauxPiece piece, double x, double z, double yaw, double scale)
            {
                string model = ModelFor(piece)!;
                var sheet = SizeOf(model);
                double radius = Radius(sheet.Long * scale, sheet.Short * scale);
                if (!Free(x, z, radius)) return false;
                placed.Add((x, z, radius));
                result.Add(new CoteauxProp(id, null, piece, model, x, z, sheet.Long * scale, sheet.Short * scale, sheet.Height * scale, Turn(yaw),
                    piece == CoteauxPiece.Sheep || piece == CoteauxPiece.Goat ? 0.02 : 0.05));
                return true;
            }
            foreach (var (id, x, z, facing, spots) in yards)
                for (int i = 0; i < spots.Length; i++)
                {
                    var (piece, right, front, turn, scale) = spots[i];
                    // À droite de l'avant : pour un avant vers +z (lacet 0), la droite est vers +x.
                    double rx = facing.Z, rz = -facing.X;
                    foreach (double far in YardTries)
                        if (Add(id + "/" + NameOfPiece(piece) + "/" + (i + 1), piece, x + (rx * right + facing.X * front) * far,
                            z + (rz * right + facing.Z * front) * far, FacingYaw(facing.X, facing.Z) + turn, scale)) break;
                }

            // Une charrette au bout de chaque bloc de rangs de vigne, du côté du château le plus proche (sinon au bout des petites coordonnées).
            var rows = boxes.Where(b => VineLook.IsRow(b.Id)).ToList();
            foreach (var block in rows.GroupBy(b => (GroupOf(b.Id, VineLabel), Math.Round(b.MinX, 1), Math.Round(b.MaxX, 1), b.MaxX - b.MinX >= b.MaxZ - b.MinZ))
                
                .Where(g => g.Key.Item4).OrderBy(g => g.Min(b => b.MinX)).ThenBy(g => g.Min(b => b.MinZ)))
            {
                double x0 = block.Min(b => b.MinX), x1 = block.Max(b => b.MaxX), z0 = block.Min(b => b.MinZ), z1 = block.Max(b => b.MaxZ), mz = (z0 + z1) / 2;
                bool east = NearestKeep((x0 + x1) / 2, mz) is (double kx0, double _, double kx1, double _) && (kx0 + kx1) / 2 > (x0 + x1) / 2;
                string name = "charrette_vignes/" + ((long)Math.Round(x0)).ToString(CultureInfo.InvariantCulture) + "/" + ((long)Math.Round(z0)).ToString(CultureInfo.InvariantCulture);
                var sheet = SizeOf(CartModel);
                foreach (double far in YardTries)
                {
                    double gap = (VineCartGap + sheet.Short / 2) * far;
                    if (Add(name, CoteauxPiece.Cart, east ? x1 + gap : x0 - gap, mz + (z1 - z0) * 0.12 * (far - 1.0), 90.0 + 14.0 * (StyleRules.Variant(name, 5) - 2), 1.0)) break;
                }
            }

            // Le troupeau : dans chaque enclos (le rectangle de ses murs, marge retirée), au plus une bête par maille.
            int share = FlockShare(tier);
            foreach (var pen in pens)
            {
                double x0 = pen.MinX + FlockMargin, x1 = pen.MaxX - FlockMargin, z0 = pen.MinZ + FlockMargin, z1 = pen.MaxZ - FlockMargin;
                if (!(x1 > x0) || !(z1 > z0)) continue;
                int columns = (int)Math.Max(1, Math.Floor((x1 - x0) / FlockCell)), lines = (int)Math.Max(1, Math.Floor((z1 - z0) / FlockCell));
                for (int r = 0; r < lines; r++)
                    for (int c = 0; c < columns; c++)
                    {
                        string spot = pen.Id + "/" + c.ToString(CultureInfo.InvariantCulture) + "/" + r.ToString(CultureInfo.InvariantCulture);
                        if (StyleRules.Variant(spot + "/part", 100) >= share) continue;
                        bool goat = StyleRules.Variant(spot + "/bete", FlockGoatOneIn) == 0;
                        double x = x0 + (x1 - x0) * (c + 0.2 + 0.6 * StyleRules.Variant(spot + "/x", 101) / 100.0) / columns;
                        double z = z0 + (z1 - z0) * (r + 0.2 + 0.6 * StyleRules.Variant(spot + "/z", 101) / 100.0) / lines;
                        Add((goat ? "chevre/" : "mouton/") + spot, goat ? CoteauxPiece.Goat : CoteauxPiece.Sheep, x, z, StyleRules.Variant(spot + "/lacet", 360),
                            0.9 + 0.22 * StyleRules.Variant(spot + "/taille", 101) / 100.0);
                    }
            }
            return result;
        }

        private static string NameOfPiece(CoteauxPiece piece) => piece switch
        {
            CoteauxPiece.Vat => "cuve",
            CoteauxPiece.Cart => "charrette",
            CoteauxPiece.Sheep => "mouton",
            CoteauxPiece.Goat => "chevre",
            _ => "piece",
        };

        // --- Partage entre la zone et les cases --------------------------------------------------------------------------------------------

        /// <summary>Le centre de la pièce est-il dans le rectangle donné (bords compris) ? La zone pose celles de sa fenêtre, les cases les autres.</summary>
        public static bool Inside(CoteauxProp prop, (double MinX, double MinZ, double MaxX, double MaxZ) rect) =>
            prop.X >= rect.MinX && prop.X <= rect.MaxX && prop.Z >= rect.MinZ && prop.Z <= rect.MaxZ;

        /// <summary>
        /// Les pièces de <paramref name="layout"/> que pose la vue de la zone : celles dont le centre est sous sa fenêtre peinte
        /// (<paramref name="covered"/> : la fenêtre de la session et sa marge, <c>SpaceView.Covered</c>) ; toutes sans fenêtre (null : l'aire
        /// est dessinée d'un bloc, il n'y a pas de cases). La session ne reçoit que les obstacles qui touchent sa fenêtre sans marge
        /// (<see cref="AdventureMap.WindowOf"/>) : la zone pose donc aussi, d'après l'aire entière, les pièces des obstacles absents de la
        /// session (<see cref="Beyond"/>) et le décor sans obstacle.
        /// </summary>
        public static IEnumerable<CoteauxProp> ForZone(IEnumerable<CoteauxProp> layout, (double MinX, double MinZ, double MaxX, double MaxZ)? covered)
        {
            if (layout is null) throw new ArgumentNullException(nameof(layout));
            return covered is (double, double, double, double) rect ? layout.Where(p => Inside(p, rect)) : layout;
        }

        /// <summary>
        /// Parmi les pièces de la zone (<see cref="ForZone"/>), celles qui ne sont pas posées avec un obstacle de la session
        /// (<paramref name="session"/>) : décor sans obstacle, et pièces des obstacles de l'aire entière absents de la session.
        /// </summary>
        public static IEnumerable<CoteauxProp> Beyond(IEnumerable<CoteauxProp> layout, IEnumerable<SpaceObstacle> session,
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
        public static IEnumerable<CoteauxProp> ForCell(IEnumerable<CoteauxProp> layout, double x0, double z0, double x1, double z1,
            (double MinX, double MinZ, double MaxX, double MaxZ)? hole)
        {
            if (layout is null) throw new ArgumentNullException(nameof(layout));
            return layout.Where(p => p.X >= x0 && p.X < x1 && p.Z >= z0 && p.Z < z1 && !(hole is (double, double, double, double) rect && Inside(p, rect)));
        }

        // --- Géométrie -------------------------------------------------------------------------------------------------------------------

        /// <summary>Lacet (degrés, sens de Unity) qui tourne le bout +x d'un modèle vers le côté (<paramref name="x"/>, <paramref name="z"/>).</summary>
        public static double AxisYaw(int x, int z) => x > 0 ? 0.0 : x < 0 ? 180.0 : z > 0 ? 270.0 : 90.0;

        /// <summary>Lacet (degrés, sens de Unity) qui tourne l'avant d'un modèle (+z) vers le côté (<paramref name="x"/>, <paramref name="z"/>).</summary>
        public static double FacingYaw(int x, int z) => x > 0 ? 90.0 : x < 0 ? 270.0 : z < 0 ? 180.0 : 0.0;

        /// <summary>Côté (vecteur unitaire le long d'un axe) que regarde l'avant d'une pièce de lacet <paramref name="yaw"/> (multiple d'un quart de tour).</summary>
        public static (int X, int Z) FacingOf(double yaw)
        {
            int q = (((int)Math.Round(yaw / 90.0, MidpointRounding.AwayFromZero)) % 4 + 4) % 4;
            return q == 0 ? (0, 1) : q == 1 ? (1, 0) : q == 2 ? (0, -1) : (-1, 0);
        }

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
