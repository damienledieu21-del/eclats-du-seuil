using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Saves;
using EdS.Data.Stalls;

namespace EdS.Runtime
{
    /// <summary>
    /// Étals d'artisan (essai du 22 décembre 2026 : « leurs étals sont nus ») : ce que montre une pièce en vente. <see cref="Shape"/> : la forme
    /// faite par le code, toujours là ; <see cref="Model"/> : le modèle du jeu (lot C) quand il existe, montré à sa place sur une machine qui le
    /// permet ; <see cref="Width"/> × <see cref="Depth"/> × <see cref="Height"/> : la vraie place d'une pièce sur la table (m ; les meubles en
    /// petit), forme et modèle compris (vérifié sur leurs boîtes ; modèles mesurés dans <c>scripts/atelier/etals/mesures.json</c>).
    /// </summary>
    public sealed class StallGoodLook
    {
        internal StallGoodLook(string item, StallShape shape, double width, double depth, double height, int most, string? model = null, double yaw = 0,
            bool lying = false, (double R, double G, double B)? tint = null)
        {
            Item = item;
            Shape = shape;
            Width = width;
            Depth = depth;
            Height = height;
            Most = most;
            Model = model;
            ModelYaw = yaw;
            Lying = lying;
            Tint = tint ?? (1, 1, 1);
        }

        public string Item { get; }
        public StallShape Shape { get; }
        public double Width { get; }
        public double Depth { get; }
        public double Height { get; }

        /// <summary>Pièces montrées au plus pour une case (au-delà, la case est « pleine »).</summary>
        public int Most { get; }

        /// <summary>Code du modèle du lot C, ou null (la forme sert alors). Les pièces de concours changent de modèle avec leur qualité (<see cref="StallLooks.ModelOf"/>).</summary>
        public string? Model { get; }

        /// <summary>Quart de tour du modèle pour que son avant regarde les clients.</summary>
        public double ModelYaw { get; }

        /// <summary>Le modèle, debout, se couche sur la table (herbes, lamelle).</summary>
        public bool Lying { get; }

        /// <summary>Teinte du modèle (fioles).</summary>
        public (double R, double G, double B) Tint { get; }
    }

    /// <summary>Une pièce ou un outil à sa place, dans le repère de l'étal (x à droite du marchand, z vers les clients, mètres).</summary>
    public readonly struct StallPiece
    {
        public StallPiece(int slot, string? item, StallShape shape, string? model, double x, double y, double z, double yaw, double width, int variant = 0,
            double modelYaw = 0, bool lying = false, (double R, double G, double B)? tint = null, bool outside = false)
        {
            Slot = slot;
            Item = item;
            Shape = shape;
            Model = model;
            X = x;
            Y = y;
            Z = z;
            Yaw = yaw;
            Width = width;
            Variant = variant;
            ModelYaw = modelYaw;
            Lying = lying;
            Tint = tint ?? (1, 1, 1);
            Outside = outside;
        }

        /// <summary>La même pièce, montrée par sa forme du code.</summary>
        public StallPiece WithoutModel() => new StallPiece(Slot, Item, Shape, null, X, Y, Z, Yaw, Width, Variant, 0, false, null, Outside);

        /// <summary>Case de l'étal (−1 : un outil du métier).</summary>
        public int Slot { get; }

        public string? Item { get; }
        public StallShape Shape { get; }
        public string? Model { get; }
        public double X { get; }

        /// <summary>Hauteur de ce qui porte la pièce (son dessous).</summary>
        public double Y { get; }

        public double Z { get; }
        public double Yaw { get; }

        /// <summary>Plus grand côté au sol (m).</summary>
        public double Width { get; }

        public int Variant { get; }
        public double ModelYaw { get; }
        public bool Lying { get; }
        public (double R, double G, double B) Tint { get; }

        /// <summary>Posé dehors, à côté de l'étal : il prend la neige.</summary>
        public bool Outside { get; }
    }

    /// <summary>Ce qu'un étal montre au plus, selon la machine : modèles du lot C (environ 5 700 triangles chacun), distance (m) des pièces, lumières le soir.</summary>
    public readonly struct StallBudget
    {
        public StallBudget(int pieces, int models, double distance, int lights)
        {
            Pieces = pieces;
            Models = models;
            Distance = distance;
            Lights = lights;
        }

        /// <summary>Pièces par case au plus.</summary>
        public int Pieces { get; }

        /// <summary>Modèles du lot C par étal au plus, outils compris (0 : les formes du code seulement).</summary>
        public int Models { get; }

        /// <summary>Au-delà, les pièces et les outils ne sont plus dessinés (la charpente, la toile et la pancarte restent).</summary>
        public double Distance { get; }

        /// <summary>Lumières de lanterne allumées en même temps, tous étals confondus (les vitres brillent toujours).</summary>
        public int Lights { get; }

        public static StallBudget For(DeviceTier tier) => tier switch
        {
            DeviceTier.Phone => new StallBudget(2, 0, 22, 0),
            DeviceTier.Modest => new StallBudget(3, 8, 30, 1),
            _ => new StallBudget(5, 26, 45, 2),
        };
    }

    /// <summary>
    /// Étals d'artisan : quelle pièce se montre comment, et où (places sur la table, outils du métier), sans Unity. Affichage seulement : le
    /// moteur, les prix, les places et les collisions ne dépendent pas de cette table.
    /// </summary>
    public static class StallLooks
    {
        /// <summary>Dessus du plateau (m) ; la rangée du fond est sur une marche.</summary>
        public const double TableTop = 0.89, Step = 0.13;

        /// <summary>Cases montrées au plus (six de front, deux rangs : le plus haut palier du catalogue), et leur taille (m).</summary>
        public const int Columns = 6, Rows = 2;

        public const double SlotWidth = 0.36, SlotDepth = 0.46;

        /// <summary>Bord gauche des cases, et milieu du coin des outils, à droite (m).</summary>
        public const double Left = -1.25, ToolX = 1.1;

        /// <summary>Bas des bouquets de l'officine ; leur ficelle (<see cref="StallBuild.Frame"/>) les pend à la sablière, au-dessus d'eux.</summary>
        public const double HerbY = 1.88;

        private const double Turn = 90;   // modèles du lot C : leur avant est vers −x (LotCModels.YawFor)

        /// <summary>Toutes les pièces vendables des sept échoppes (un test vérifie qu'aucune ne manque).</summary>
        public static IReadOnlyList<StallGoodLook> Goods { get; } = new[]
        {
            // Boulangerie : les pièces de Firmin ont leurs modèles (FirminPastries) ; les autres, les formes du code.
            Good("pain_de_campagne", StallShape.Loaf, 0.24, 0.24, 0.125, 2, "FIR05"),
            Good("miche_de_seigle", StallShape.RyeLoaf, 0.22, 0.22, 0.105, 3, "FIR06"),
            Good("croissant_au_beurre", StallShape.Croissant, 0.16, 0.125, 0.06, 5, "FIR08", Turn),
            Good("chausson_aux_pommes", StallShape.Turnover, 0.16, 0.12, 0.055, 5, "FIR09", Turn),
            Good("brioche_doree", StallShape.Brioche, 0.155, 0.155, 0.16, 4, "FIR10"),
            Good("pain_benit", StallShape.RoundBread, 0.17, 0.17, 0.075, 4),
            Good("galette_des_lanternes", StallShape.Galette, 0.3, 0.3, 0.04, 3),
            Good("tarte_renversee_aux_pommes", StallShape.AppleTart, 0.28, 0.28, 0.05, 2, "FIR02_N3"),
            Good("couronne_des_moissons", StallShape.CreamRing, 0.3, 0.3, 0.1, 1, "FIR01_N3"),
            Good("fouace_des_semailles", StallShape.Fouace, 0.29, 0.29, 0.08, 2, "FIR03_N3"),
            Good("piece_montee", StallShape.TieredCake, 0.32, 0.32, 0.33, 1),

            // Forge-armurerie.
            Good("fer_a_cheval", StallShape.Horseshoe, 0.16, 0.16, 0.02, 4),
            Good("ferrure", StallShape.Strap, 0.33, 0.085, 0.025, 4),
            Good("pointes_de_fleche", StallShape.Arrowheads, 0.17, 0.15, 0.01, 4),
            Good("pierre_a_aiguiser", StallShape.Whetstone, 0.24, 0.09, 0.06, 4),
            Good("anneaux_de_maille", StallShape.MailRings, 0.2, 0.13, 0.025, 3),
            Good("serpe", StallShape.Sickle, 0.23, 0.31, 0.035, 1),
            Good("flux_de_forge", StallShape.Flux, 0.145, 0.15, 0.12, 4),

            // Officine : chaque fiole a sa couleur (le modèle de la fiole du lot C, teinté) ; les herbes, leurs récoltes.
            Good("potion_de_soin", StallShape.RedFlask, 0.11, 0.11, 0.25, 5, "C_IN2_P11", 0, false, (1.35, 0.55, 0.5)),
            Good("tisane_de_sauge", StallShape.HerbTea, 0.11, 0.11, 0.235, 5, "C_IN2_P08", 0, false, (0.85, 1.1, 0.75)),
            Good("febrifuge_de_lune", StallShape.BlueFlask, 0.1, 0.1, 0.23, 5, "C_IN2_P11", 0, false, (0.7, 0.95, 1.3)),
            Good("onguent_des_simples", StallShape.Ointment, 0.13, 0.13, 0.09, 5),
            Good("herbe_de_l_aube", StallShape.DawnHerb, 0.32, 0.2, 0.055, 2),
            Good("elixir_de_vigueur", StallShape.AmberFlask, 0.11, 0.11, 0.25, 5, "C_IN2_P11", 0, false, (1.5, 0.95, 0.45)),
            Good("elixir_de_garde", StallShape.GreyFlask, 0.11, 0.11, 0.25, 5, "C_IN2_P11"),
            Good("remede_de_l_aube", StallShape.GoldFlask, 0.12, 0.12, 0.275, 5, "C_IN2_P11", 0, false, (1.6, 1.35, 0.6)),
            Good("sauge_de_pluie", StallShape.Sage, 0.32, 0.21, 0.055, 2),

            // Menuiserie : les meubles en petit (maquettes de l'artisan).
            Good("planche", StallShape.Planks, 0.34, 0.13, 0.065, 3),
            Good("ecuelle_de_bois", StallShape.Bowl, 0.17, 0.17, 0.065, 4),
            Good("caisse_de_marche", StallShape.Crate, 0.28, 0.245, 0.18, 2, "C_OV_C07_03", Turn),
            Good("cheval_de_bois", StallShape.ToyHorse, 0.24, 0.095, 0.23, 3),
            Good("meuble_banc", StallShape.Bench, 0.32, 0.1, 0.105, 3, "C_IN1_B1_02", Turn),
            Good("meuble_chaise", StallShape.Chair, 0.14, 0.14, 0.28, 3, "C_IN1_A2_04", Turn),
            Good("meuble_etagere", StallShape.Shelf, 0.32, 0.1, 0.325, 1, "C_IN1_B1_07", Turn),
            Good("meuble_table", StallShape.Table, 0.32, 0.18, 0.16, 2, "C_IN1_B1_01", Turn),
            Good("meuble_coffre", StallShape.Chest, 0.24, 0.14, 0.155, 2, "C_IN1_B1_04", Turn),
            Good("roue_de_charrette", StallShape.Wheel, 0.34, 0.34, 0.055, 3),
            Good("meuble_etabli", StallShape.Workbench, 0.33, 0.175, 0.175, 1, "C_OV_A05", Turn),
            Good("meuble_lit", StallShape.Bed, 0.33, 0.25, 0.24, 1, "C_IN1_B1_03"),
            Good("meuble_armoire", StallShape.Wardrobe, 0.22, 0.13, 0.315, 1, "C_IN1_B1_05", Turn),

            // Atelier de lapidaire.
            Good("pierre_taillee", StallShape.CutStone, 0.17, 0.17, 0.105, 4),
            Good("mortier_de_pierre", StallShape.Mortar, 0.17, 0.17, 0.18, 3, "C_IN2_P09"),
            Good("dalle_gravee", StallShape.CarvedSlab, 0.33, 0.165, 0.325, 1),
            Good("pendentif_de_cristal", StallShape.Pendant, 0.17, 0.155, 0.065, 3),
            Good("rune_porte_bonheur", StallShape.Rune, 0.11, 0.13, 0.035, 5),
            Good("alliance_au_cristal", StallShape.CrystalRing, 0.15, 0.135, 0.105, 3),
            Good("meuble_banc_de_pierre", StallShape.StoneBench, 0.34, 0.12, 0.13, 2, "C_OV_C01", Turn),
            Good("meuble_foyer", StallShape.Hearth, 0.22, 0.155, 0.415, 1, "C_IN1_A0_11", Turn),

            // Poissonnerie, sur la glace.
            Good("gardon", StallShape.Roach, 0.22, 0.105, 0.035, 5),
            Good("perche", StallShape.Perch, 0.25, 0.13, 0.04, 4),
            Good("truite", StallShape.Trout, 0.32, 0.115, 0.045, 4),
            Good("poisson_fume", StallShape.SmokedFish, 0.27, 0.145, 0.035, 4),
            Good("brochet", StallShape.Pike, 0.35, 0.12, 0.045, 4),
            Good("lotte", StallShape.Burbot, 0.34, 0.105, 0.06, 4),
            Good("omble_chevalier", StallShape.Char, 0.33, 0.12, 0.045, 4),
            Good("panier_de_la_criee", StallShape.FishBasket, 0.32, 0.32, 0.275, 1),
            Good("carpe_doree", StallShape.GoldenCarp, 0.34, 0.185, 0.07, 2),

            // Comptoir de minerai.
            Good("minerai_de_fer", StallShape.IronOre, 0.16, 0.16, 0.13, 4),
            Good("minerai_de_cuivre", StallShape.CopperOre, 0.16, 0.15, 0.125, 4),
            Good("lingot_de_fer", StallShape.IronIngot, 0.2, 0.09, 0.045, 5),
            Good("cristal_de_roche", StallShape.RockCrystal, 0.17, 0.17, 0.16, 3, "C_RE_MI_C16"),
            Good("lingot_de_cuivre", StallShape.CopperIngot, 0.2, 0.09, 0.045, 5),
            Good("minerai_d_argent", StallShape.SilverOre, 0.16, 0.135, 0.13, 4),
            Good("lamelle_d_eclat", StallShape.Shard, 0.17, 0.095, 0.055, 5, "C_RE_O12_B", Turn, true),
            Good("eclat_brut_du_seuil", StallShape.RawShard, 0.17, 0.165, 0.16, 3),
            Good("lingot_d_argent", StallShape.SilverIngot, 0.2, 0.09, 0.045, 5),
        };

        private static readonly Dictionary<string, StallGoodLook> ByItem = Goods.ToDictionary(g => g.Item, StringComparer.Ordinal);

        /// <summary>Une pièce ajoutée au catalogue sans son dessin : un paquet ficelé, visible, en attendant le sien.</summary>
        private static readonly StallGoodLook Unknown = new StallGoodLook("", StallShape.Parcel, 0.2, 0.16, 0.12, 3);

        private static StallGoodLook Good(string item, StallShape shape, double width, double depth, double height, int most, string? model = null, double yaw = 0,
            bool lying = false, (double, double, double)? tint = null) =>
            new StallGoodLook("item." + item, shape, width, depth, height, most, model, yaw, lying, tint);

        /// <summary>L'objet <paramref name="item"/> a-t-il son propre dessin ?</summary>
        public static bool Has(string? item) => item != null && ByItem.ContainsKey(item);

        /// <summary>Ce que montre l'objet <paramref name="item"/> (un paquet ficelé s'il n'a pas encore de dessin).</summary>
        public static StallGoodLook Of(string? item) => item != null && ByItem.TryGetValue(item, out StallGoodLook? look) ? look : Unknown;

        /// <summary>Modèle de la pièce <paramref name="slot"/> : celui de sa réussite pour une pièce de concours, sinon le sien.</summary>
        public static string? ModelOf(SavedStallSlot slot)
        {
            if (slot is null) throw new ArgumentNullException(nameof(slot));
            // Une pâtisserie de concours change de modèle avec sa réussite, comme partout dans le jeu (FirminPastries.Level).
            return Of(slot.Item).Model is string own ? FirminPastries.Of(slot.Item)?.ModelCode(FirminPastries.Level(slot.Quality, slot.Signed)) ?? own : null;
        }

        /// <summary>Pièces montrées pour <paramref name="count"/> pièces en vente : chacune jusqu'à la case pleine ; jamais zéro tant qu'il en reste.</summary>
        public static int Shown(string item, int count, StallBudget budget) => count <= 0 ? 0 : Math.Min(count, Math.Max(1, Math.Min(Of(item).Most, budget.Pieces)));

        /// <summary>Milieu de la case <paramref name="slot"/> sur la table : (x, dessus, z). Le premier rang est devant, au plus près des clients.</summary>
        public static (double X, double Y, double Z) SlotAt(int slot)
        {
            if (slot < 0 || slot >= Columns * Rows) throw new ArgumentOutOfRangeException(nameof(slot));
            bool back = slot >= Columns;
            // Vu par les clients (qui regardent vers −z), la première case est à gauche : du côté des x positifs. Le coin des outils est à l'autre bout.
            return (-(Left + SlotWidth * (slot % Columns + 0.5)), TableTop + (back ? Step : 0), back ? -0.27 : 0.2);
        }

        /// <summary>
        /// Les pièces posées en vente, chacune à sa place : côte à côte dans leur case, puis empilées ; un peu tournées, toujours de la même
        /// façon. Une case prend les modèles du lot C si toutes ses pièces tiennent dans <paramref name="models"/> (ce qui reste du budget),
        /// sinon les formes du code : la quantité montrée ne dépend pas des modèles. <paramref name="ready"/> : le modèle est-il vraiment au
        /// catalogue du jeu (revue Codex de la PR #424 : sans lui, la forme de secours s'empile à SA hauteur, et le budget reste aux autres) ;
        /// null : tous.
        /// </summary>
        public static IReadOnlyList<StallPiece> Pieces(IReadOnlyList<SavedStallSlot> slots, StallBudget budget, int models, Func<string, bool>? ready = null)
        {
            if (slots is null) throw new ArgumentNullException(nameof(slots));
            var list = new List<StallPiece>();
            for (int s = 0; s < slots.Count && s < Columns * Rows; s++)
            {
                StallGoodLook look = Of(slots[s].Item);
                int shown = Shown(slots[s].Item, slots[s].Count, budget);
                string? model = models >= shown ? ModelOf(slots[s]) : null;
                if (model != null && ready != null && !ready(model)) model = null;
                if (model != null) models -= shown;
                (double x, double y, double z) = SlotAt(s);
                int across = Math.Max(1, (int)(SlotWidth / look.Width + 1e-9)), deep = Math.Max(1, (int)(SlotDepth / look.Depth + 1e-9)), layer = across * deep;
                // Pièces empilées : à la hauteur de ce qui est montré (modèle ou forme), jamais en l'air.
                double storey = shown <= layer ? 0 : model != null ? look.Height : ShapeHeight(look);
                for (int k = 0; k < shown; k++)
                {
                    int level = k / layer, i = k % layer, here = Math.Min(layer, shown - level * layer);
                    int row = i / across, rows = (here + across - 1) / across, inRow = Math.Min(across, here - row * across);
                    double stepX = SlotWidth / across, stepZ = Math.Min(SlotDepth / deep, look.Depth * 1.25);
                    double px = (i % across - (inRow - 1) / 2.0) * stepX, pz = ((rows - 1) / 2.0 - row) * stepZ;
                    // Une pièce qui remplit sa case reste droite ; les autres sont posées à la main.
                    double free = Math.Min(stepX - look.Width, stepZ - look.Depth);
                    double yaw = (StallMesh.Hash(s * 17.3 + k * 5.9) - 0.5) * (free > 0.015 ? 16 : 5);
                    list.Add(new StallPiece(s, slots[s].Item, look.Shape, model, x + px, y + level * storey, z + pz, yaw, Math.Max(look.Width, look.Depth),
                        s * 7 + k, look.ModelYaw, look.Lying, look.Tint));
                }
                // Au bord de la case : un brin vert pour le poisson du jour, un carton au sceau doré pour une pièce de qualité.
                if (slots[s].FreshDay >= 0) list.Add(new StallPiece(s, slots[s].Item, StallShape.Sprig, null, x + 0.15, y + 0.01, z + 0.2, 0, 0.1));
                if (slots[s].Quality != ItemQuality.Normal) list.Add(new StallPiece(s, slots[s].Item, StallShape.FineTag, null, x - 0.14, y, z + 0.215, 0, 0.055));
            }
            return list;
        }

        private static double ShapeHeight(StallGoodLook look)
        {
            StallBox b = StallBuild.Box(look.Shape);
            return b.Height * Math.Max(look.Width, look.Depth) / Math.Max(b.Width, b.Depth);
        }

        /// <summary>
        /// Les outils et le décor du métier <paramref name="profession"/>, sobres : un outil au bout de la table, un décor à côté de l'étal ;
        /// <paramref name="empty"/> : rien en vente, donc des caisses vides et l'ardoise « Rien à vendre ». Aucun obstacle : le joueur passe.
        /// </summary>
        public static IReadOnlyList<StallPiece> Props(string profession, bool empty)
        {
            var list = new List<StallPiece>();
            const double y = TableTop, x = -ToolX, side = -1.85;
            void Tool(StallShape shape, double px, double py, double pz, double yaw, double width, string? model = null, double modelYaw = 0, bool outside = false) =>
                list.Add(new StallPiece(-1, null, shape, model, px, py, pz, yaw, width, 0, modelYaw, false, null, outside));
            switch (profession)
            {
                case "forge":
                    Tool(StallShape.SmallAnvil, x, y, 0.1, 12, 0.32);
                    Tool(StallShape.AnvilOnBlock, side, 0, 0.1, 20, 0.7, "C_OV_A02", 0, true);
                    break;
                case "herboristerie":
                    Tool(StallShape.Mortar, x, y, 0.16, 30, 0.22, "C_IN2_P09");
                    Tool(StallShape.HerbBunch, 0.84, HerbY, 0.66, 0, 0.17, "C_IN2_P10");
                    Tool(StallShape.HerbBunch, 1.06, HerbY, 0.66, 50, 0.17, "C_IN2_P10");
                    Tool(StallShape.HerbJar, side, 0, 0.1, 0, 0.44);
                    break;
                case "bucheronnage":
                    Tool(StallShape.Plane, x, y, 0.16, 68, 0.32);
                    Tool(StallShape.ChoppingBlock, side, 0, 0.15, 15, 0.62, "C_OV_C10", 0, true);
                    break;
                case "taille_de_pierre":
                    Tool(StallShape.Loupe, x, y, 0.14, 0, 0.27);
                    Tool(StallShape.StoneBlocks, side, 0, 0.1, 78, 0.8, null, 0, true);
                    break;
                case "peche":
                    Tool(StallShape.Scales, x, y, 0.16, 80, 0.36);
                    Tool(StallShape.IceCrate, side, 0, 0.1, 82, 0.72);   // la glace et les poissons : la neige ne les recouvre pas
                    break;
                case "minage":
                    Tool(StallShape.Scales, x, y, 0.16, 80, 0.36);
                    Tool(StallShape.Barrow, -2.05, 0, 0.05, 62, 1.35, null, 0, true);
                    break;
                default:   // la boulangerie
                    Tool(StallShape.Scales, x, y, 0.16, 80, 0.36);
                    Tool(StallShape.BreadBasket, side, 0, 0.3, 0, 0.44, null, 0, true);
                    Tool(StallShape.FlourSack, side, 0, -0.24, 0, 0.42, "C_OV_D02_02", 0, true);
                    break;
            }
            if (empty)
            {
                // Devant la marche du fond (z > −0,035) ; l'ardoise entre les deux caisses.
                Tool(StallShape.EmptyCrate, 0.78, y, 0.2, -6, 0.52);
                Tool(StallShape.EmptyCrate, -0.4, y, 0.2, 8, 0.5);
                Tool(StallShape.Slate, 0.2, y, 0.3, 0, 0.42);
            }
            return list;
        }

        /// <summary>
        /// Les outils <paramref name="props"/> dans le budget de <paramref name="models"/> modèles : les premiers gardent le leur, les autres
        /// prennent leur forme, comme ceux dont le modèle n'est pas <paramref name="ready"/> (null : tous le sont) ; <paramref name="left"/> : ce
        /// qui reste pour les pièces en vente.
        /// </summary>
        public static IReadOnlyList<StallPiece> Afford(IReadOnlyList<StallPiece> props, int models, out int left, Func<string, bool>? ready = null)
        {
            if (props is null) throw new ArgumentNullException(nameof(props));
            var list = new List<StallPiece>(props.Count);
            left = Math.Max(0, models);
            foreach (StallPiece p in props)
            {
                if (p.Model != null && (left == 0 || (ready != null && !ready(p.Model)))) list.Add(p.WithoutModel());
                else
                {
                    if (p.Model != null) left--;
                    list.Add(p);
                }
            }
            return list;
        }

        /// <summary>
        /// Les sept échoppes au palier maximal de leur métier, la condition du titre « Maître artisan des Vallons »
        /// (<c>WorldSession.MasterStalls</c>) : les enseignes prennent leur dorure et leur ruban.
        /// </summary>
        public static bool Master(StallsBook? book, SavedStalls? state)
        {
            if (book is null || state is null || book.Stalls.Count == 0) return false;
            foreach (ArtisanStall s in book.Stalls)
                if (!(state.Of(s.Id) is SavedStall st) || s.TierIndex(st.Reputation) != s.Tiers.Count - 1) return false;
            return true;
        }
    }
}
