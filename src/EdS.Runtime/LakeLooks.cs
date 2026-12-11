using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Domain.Space;

namespace EdS.Runtime
{
    /// <summary>V3.15.2 : ce que dessine un obstacle du marais du lac des Aubes (<see cref="LakeLooks.PieceFor"/>).</summary>
    public enum LakePiece
    {
        None = 0,

        /// <summary>Cabane de pêcheur sur pilotis (<c>maison_pilotis_marais_*</c>).</summary>
        Cabin = 1,

        /// <summary>Roselière basse (<c>haie_roseliere_marais_*</c>) : touffes de roseaux et de massettes.</summary>
        Reeds = 2,

        /// <summary>Ruine de l'île des saules dormants (<c>eboulement_ruine_ile_marais</c>).</summary>
        Ruin = 3,
    }

    /// <summary>V3.15.2 : une pièce du décor des pontons (<see cref="LakeLooks.Layout"/>), sans obstacle : affichage seulement.</summary>
    public enum LakeProp
    {
        /// <summary>Tronçon droit de ponton (4 m).</summary>
        Jetty = 0,

        /// <summary>Bout de ponton : plate-forme carrée aux quatre pieux d'amarrage, lanterne.</summary>
        JettyEnd = 1,

        /// <summary>Barque amarrée, à flot.</summary>
        Boat = 2,

        /// <summary>Barque tirée au sec, sur ses cales, sur la rive.</summary>
        BoatAshore = 3,

        /// <summary>Touffe de roseaux les pieds dans l'eau, au pied du ponton.</summary>
        Reeds = 4,

        /// <summary>Séchoir à filets, sur la rive.</summary>
        NetRack = 5,
    }

    /// <summary>V3.15.2 : un ponton du lac, décrit par son point d'attache (le lieu qu'il sert) ; sa place vient de la rive (<see cref="LakeLooks.Layout"/>).</summary>
    public sealed class LakeJetty
    {
        public LakeJetty(string id, double anchorX, double anchorZ, string water, int modules, bool end, int branch, int boats, bool ashore, bool rack, int reeds)
        {
            Id = id;
            AnchorX = anchorX;
            AnchorZ = anchorZ;
            Water = water;
            Modules = modules;
            End = end;
            Branch = branch;
            Boats = boats;
            Ashore = ashore;
            Rack = rack;
            Reeds = reeds;
        }

        public string Id { get; }

        /// <summary>Le lieu servi (bout du chemin, cabane, poste de pêche) : le ponton part du point de la rive le plus proche.</summary>
        public double AnchorX { get; }

        public double AnchorZ { get; }

        /// <summary>Début de l'identifiant des obstacles d'eau où il s'avance (« riviere_grand_lac », « riviere_lac »).</summary>
        public string Water { get; }

        /// <summary>Tronçons droits, de la rive vers le large.</summary>
        public int Modules { get; }

        /// <summary>Plate-forme au bout.</summary>
        public bool End { get; }

        /// <summary>Tronçons de la branche en L, à partir de la plate-forme (0 : aucune).</summary>
        public int Branch { get; }

        public int Boats { get; }

        /// <summary>Une barque au sec sur la rive.</summary>
        public bool Ashore { get; }

        /// <summary>Un séchoir à filets sur la rive.</summary>
        public bool Rack { get; }

        /// <summary>Touffes de roseaux les pieds dans l'eau, de part et d'autre du pied du ponton.</summary>
        public int Reeds { get; }
    }

    /// <summary>V3.15.2 : une pièce posée du décor des pontons : centre au sol (m), lacet (degrés, sens de Unity), échelle.</summary>
    public readonly struct LakePlacement
    {
        public LakePlacement(string id, string jetty, LakeProp prop, double x, double z, double yaw, double scale)
        {
            Id = id;
            Jetty = jetty;
            Prop = prop;
            X = x;
            Z = z;
            Yaw = yaw;
            Scale = scale;
        }

        public string Id { get; }

        /// <summary>Le ponton dont elle fait partie (<see cref="LakeJetty.Id"/>).</summary>
        public string Jetty { get; }

        public LakeProp Prop { get; }

        public double X { get; }

        public double Z { get; }

        /// <summary>Lacet (degrés autour de la verticale, sens de Unity) : le grand côté du modèle (son axe X) suit la direction voulue.</summary>
        public double Yaw { get; }

        public double Scale { get; }
    }

    /// <summary>
    /// V3.15.2 (essai complet du 10 décembre 2026, défaut 9 : « Pontons du lac : aucun ponton ni barque ») : calculs purs du décor du lac des
    /// Aubes et de ses marais, testés sans Unity. Pièces des obstacles du marais (<see cref="PieceFor"/> : cabanes sur pilotis, roselières,
    /// ruine de l'île), et pontons, barques, séchoirs et roseaux posés au bord de l'eau (<see cref="Layout"/>) : leur place est calculée de la
    /// rive (le point du bord de l'eau le plus proche du lieu servi, la direction du large), jamais tirée au hasard. Modèles du kit pris dans
    /// <c>Resources/Lac/&lt;nom&gt;</c> (<see cref="Models"/>, repli sur l'habit d'avant). Affichage seulement : aucun obstacle, aucune donnée
    /// ni règle du moteur ne change ; rien dans l'Envers.
    /// </summary>
    public static class LakeLooks
    {
        /// <summary>Dossier des modèles dans Unity (<c>Resources/Lac/&lt;nom&gt;</c>).</summary>
        public const string Folder = "Lac/";

        /// <summary>Dossier des modèles dans le projet Unity : <c>&lt;nom&gt;.fbx</c>, <c>&lt;nom&gt;_couleur.jpg</c>, <c>&lt;nom&gt;_normale.png</c> à plat.</summary>
        public const string AssetFolder = "Assets/EdS/Modeles/Resources/Lac";

        public const string JettyModel = "ponton_lac", JettyEndModel = "ponton_bout_lac", BoatModel = "barque_lac", BoatAshoreModel = "barque_au_sec_lac",
            CabinModel = "cabane_pilotis_lac", ReedsModel = "roseliere_lac", RuinModel = "ruine_ile_lac", NetRackModel = "sechoir_filets_lac",
            CampfireModel = "feu_de_camp_lac";

        /// <summary>Les 9 modèles du kit (fiches : <c>scripts/atelier/lac/modeles.json</c>), dans l'ordre des fiches.</summary>
        public static readonly IReadOnlyList<string> Models = new[]
        {
            JettyModel, JettyEndModel, BoatModel, BoatAshoreModel, CabinModel, ReedsModel, RuinModel, CampfireModel, NetRackModel,
        };

        /// <summary>
        /// Tailles mesurées des modèles finis (<c>scripts/atelier/lac/mesures.json</c>) : grand côté au sol, petit côté au sol, hauteur (m).
        /// La pose remet le modèle à cette longueur d'après ses bornes réelles, quelle que soit l'échelle d'import.
        /// </summary>
        public static (double Long, double Short, double Height) SizeOf(string model)
        {
            switch (model)
            {
                case JettyModel: return (4.0, 1.93, 1.6);
                case JettyEndModel: return (3.2, 2.95, 3.42);
                case BoatModel: return (3.8, 2.13, 1.05);
                case BoatAshoreModel: return (3.8, 1.82, 1.38);
                case CabinModel: return (6.0, 4.71, 6.29);
                case ReedsModel: return (3.5, 3.03, 2.59);
                case RuinModel: return (6.0, 5.7, 3.87);
                case NetRackModel: return (3.0, 1.16, 2.62);
                case CampfireModel: return (1.9, 1.87, 1.43);
                default: return (0, 0, 0);
            }
        }

        /// <summary>
        /// Nom du modèle du kit (<see cref="Models"/>) du fichier <paramref name="path"/>, ou null : autre dossier, sous-dossier, autre extension
        /// que .fbx (casse ignorée) ou nom inconnu.
        /// </summary>
        public static string? NameOf(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            string p = path.Replace('\\', '/');
            if (!p.StartsWith(AssetFolder + "/", StringComparison.OrdinalIgnoreCase) || !p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) return null;
            string name = p.Substring(AssetFolder.Length + 1, p.Length - AssetFolder.Length - 5);
            return Models.Contains(name) ? name : null;
        }

        // --- Obstacles du marais ---------------------------------------------------------------------------------------------------

        private static readonly (string Prefix, LakePiece Piece)[] Prefixes =
        {
            ("maison_pilotis_marais", LakePiece.Cabin), ("haie_roseliere_marais", LakePiece.Reeds), ("eboulement_ruine_ile_marais", LakePiece.Ruin),
        };

        /// <summary>Ce que dessine l'obstacle <paramref name="obstacleId"/> (identifiant exact ou suivi de « _… »), <see cref="LakePiece.None"/> sinon.</summary>
        public static LakePiece PieceFor(string obstacleId)
        {
            if (string.IsNullOrEmpty(obstacleId)) return LakePiece.None;
            foreach ((string prefix, LakePiece piece) in Prefixes)
                if (obstacleId == prefix || obstacleId.StartsWith(prefix + "_", StringComparison.Ordinal)) return piece;
            return LakePiece.None;
        }

        /// <summary>Nom du modèle de <paramref name="piece"/> ; null pour <see cref="LakePiece.None"/>.</summary>
        public static string? ModelFor(LakePiece piece) => piece switch
        {
            LakePiece.Cabin => CabinModel,
            LakePiece.Reeds => ReedsModel,
            LakePiece.Ruin => RuinModel,
            _ => null,
        };

        /// <summary>La cabane et la ruine, hautes, cachent le personnage (occulteurs) ; les roseaux non.</summary>
        public static bool Occludes(LakePiece piece) => piece == LakePiece.Cabin || piece == LakePiece.Ruin;

        /// <summary>Étirement le plus fort d'un axe du sol par rapport à l'autre, pour remplir une emprise (comme les kits des dessous).</summary>
        public const double MaxStretch = 1.2;

        /// <summary>
        /// Échelles d'un modèle de <paramref name="modelAlong"/> × <paramref name="modelAcross"/> m posé sur une emprise de
        /// <paramref name="boxAlong"/> × <paramref name="boxAcross"/> m (mêmes axes) : il tient dans l'emprise (jamais de débord où l'on
        /// marche), et un axe est étiré d'au plus <see cref="MaxStretch"/> fois l'autre pour la remplir ; la hauteur suit la moyenne.
        /// </summary>
        public static (double Along, double Across, double Up) Fit(double modelAlong, double modelAcross, double boxAlong, double boxAcross)
        {
            if (!(modelAlong > 0) || !(modelAcross > 0) || !(boxAlong > 0) || !(boxAcross > 0)) return (1, 1, 1);
            double a = boxAlong / modelAlong, c = boxAcross / modelAcross, u = Math.Min(a, c);
            a = Math.Min(a, u * MaxStretch);
            c = Math.Min(c, u * MaxStretch);
            return (a, c, (a + c) / 2);
        }

        /// <summary>
        /// Lacet (degrés, Unity) d'une cabane d'emprise [x0, x1] × [z0, z1] : son porche (l'avant du modèle, +Z) regarde le lac, vers le point
        /// du bord de l'eau le plus proche, ramené à l'un des quatre côtés de l'emprise. Sans eau : 180 (le sud, côté du lac des Aubes).
        /// </summary>
        public static double CabinYaw(double x0, double z0, double x1, double z1, IReadOnlyList<SpaceObstacle> obstacles)
        {
            double cx = (x0 + x1) / 2, cz = (z0 + z1) / 2;
            var waters = Waters(obstacles);
            if (!Shore(waters, "riviere", cx, cz, out double sx, out double sz, out _, out _)) return 180;
            double dx = sx - cx, dz = sz - cz;
            if (Math.Abs(dx) > Math.Abs(dz)) return dx > 0 ? 90 : 270;
            return dz > 0 ? 0 : 180;
        }

        /// <summary>Longueur (m) visée d'une touffe de roselière le long de son obstacle (celle du modèle).</summary>
        public const double ReedTuft = 3.5;

        /// <summary>
        /// Les touffes d'une roselière d'emprise [x0, x1] × [z0, z1] : une tous les <see cref="ReedTuft"/> m environ le long du grand côté,
        /// chacune tournée (un demi-tour sur deux, quelques degrés de travers) et grandie d'après son rang et l'identifiant : la même à chaque
        /// fois, sans hasard.
        /// </summary>
        public static List<LakePlacement> ReedTufts(string id, double x0, double z0, double x1, double z1)
        {
            var result = new List<LakePlacement>();
            double w = x1 - x0, d = z1 - z0;
            if (!(w > 0) || !(d > 0)) return result;
            bool alongX = w >= d;
            double length = alongX ? w : d;
            int n = Math.Max(1, (int)Math.Round(length / ReedTuft));
            double step = length / n;
            for (int i = 0; i < n; i++)
            {
                string tuft = id + "/touffe" + (i + 1);
                double along = (i + 0.5) * step, across = (Unit(tuft + "/travers") - 0.5) * 0.5;
                double x = alongX ? x0 + along : (x0 + x1) / 2 + across, z = alongX ? (z0 + z1) / 2 + across : z0 + along;
                double yaw = (alongX ? 0 : 90) + (StyleRules.Variant(tuft, 2) == 0 ? 0 : 180) + (Unit(tuft + "/lacet") - 0.5) * 24;
                double scale = step / ReedTuft * (0.92 + 0.2 * Unit(tuft + "/taille"));
                result.Add(new LakePlacement(tuft, id, LakeProp.Reeds, x, z, Wrap(yaw), scale));
            }
            return result;
        }

        // --- Pontons, barques, séchoirs --------------------------------------------------------------------------------------------

        /// <summary>Eau du grand lac (cinq obstacles depuis V2.36) et du petit lac du village.</summary>
        public const string GrandLac = "riviere_grand_lac", PetitLac = "riviere_lac";

        /// <summary>
        /// Les pontons : celui du bout du chemin des pontons (le lieu « Pontons du lac » : cinq tronçons, plate-forme, branche en L, deux
        /// barques, une barque au sec, un séchoir), un petit devant chacune des trois cabanes sur pilotis, et celui du poste de pêche « ponton
        /// de l'ouest » du petit lac du village. Les points d'attache sont ceux des données (bout de <c>chemin_des_pontons</c>, centre des
        /// cabanes, poste <c>ponton_ouest</c>) : un test les relit.
        /// </summary>
        public static readonly IReadOnlyList<LakeJetty> Jetties = new[]
        {
            new LakeJetty("ponton_du_chemin", 3.55, -873.3, GrandLac, 5, true, 2, 2, true, true, 4),
            new LakeJetty("ponton_cabane_1", -90, -884, GrandLac, 2, false, 0, 1, false, false, 2),
            new LakeJetty("ponton_cabane_2", 40, -856, GrandLac, 3, true, 0, 1, true, true, 2),
            new LakeJetty("ponton_cabane_3", 300, -840, GrandLac, 2, false, 0, 1, true, false, 2),
            new LakeJetty("ponton_de_peche", -9, -54, PetitLac, 2, false, 0, 1, false, false, 2),
        };

        /// <summary>Longueur (m) d'un tronçon de ponton et côté de la plate-forme du bout : ceux des modèles, posés bout à bout.</summary>
        public const double ModuleLength = 4.0, EndLength = 3.2;

        /// <summary>Le ponton commence à cette distance (m) en retrait de la rive, sur la terre : on y monte du chemin.</summary>
        public const double Inland = 0.6;

        /// <summary>Écart (m) entre l'axe d'un ponton et le centre d'une barque amarrée le long de lui.</summary>
        public const double BoatAside = 2.3;

        /// <summary>Rayon (m) dégagé autour d'une pièce posée sur la rive (barque au sec, séchoir) : hors des obstacles et des chemins.</summary>
        public const double AshoreClearance = 2.2;

        /// <summary>Hauteur (m) du dessus du tablier au-dessus du sol de la rive (0) ; l'eau est à <see cref="StyleRules.WaterLevel"/>.</summary>
        public const double DeckTop = 0.15;

        /// <summary>Hauteur (m) du tablier au-dessus du pied des pieux, mesurée sur les modèles (tronçon, bout).</summary>
        public const double JettyDeck = 1.38, JettyEndDeck = 1.46;

        /// <summary>Tirant d'eau (m) d'une barque à flot, du pied du modèle à la ligne d'eau.</summary>
        public const double BoatDraft = 0.3;

        /// <summary>Profondeur (m) du pied d'une touffe de roseaux sous l'eau.</summary>
        public const double ReedsSunk = 0.25;

        /// <summary>
        /// Hauteur (m) du pied d'une pièce posée sur l'eau (tablier à <see cref="DeckTop"/>, barque à sa ligne d'eau, roseaux les pieds dans
        /// l'eau), d'après le niveau de l'eau <paramref name="water"/> et le sol de la rive <paramref name="shore"/> ; les pièces de la rive
        /// (barque au sec, séchoir) sont posées sur leur sol : <paramref name="shore"/>.
        /// </summary>
        public static double BaseHeight(LakeProp prop, double water, double shore)
        {
            switch (prop)
            {
                case LakeProp.Jetty: return shore + DeckTop - JettyDeck;
                case LakeProp.JettyEnd: return shore + DeckTop - JettyEndDeck;
                case LakeProp.Boat: return water - BoatDraft;
                case LakeProp.Reeds: return water - ReedsSunk;
                default: return shore;
            }
        }

        /// <summary>Nom du modèle d'une pièce des pontons.</summary>
        public static string ModelFor(LakeProp prop) => prop switch
        {
            LakeProp.Jetty => JettyModel,
            LakeProp.JettyEnd => JettyEndModel,
            LakeProp.Boat => BoatModel,
            LakeProp.BoatAshore => BoatAshoreModel,
            LakeProp.Reeds => ReedsModel,
            _ => NetRackModel,
        };

        /// <summary>Une barque à flot : elle se balance (roulis et tangage légers, <see cref="Bob"/>).</summary>
        public static bool Afloat(LakeProp prop) => prop == LakeProp.Boat;

        /// <summary>Amplitudes du balancement d'une barque : hauteur (m), roulis et tangage (degrés).</summary>
        public const double BobHeight = 0.025, BobRoll = 2.2, BobPitch = 0.9;

        /// <summary>
        /// Balancement d'une barque amarrée à l'instant <paramref name="seconds"/> (temps de l'image : décor seulement), décalé d'après son
        /// identifiant pour que deux barques ne bougent pas ensemble : hauteur (m), roulis et tangage (degrés), bornés par les amplitudes.
        /// </summary>
        public static (double Height, double Roll, double Pitch) Bob(string id, double seconds) => Bob(BobPhase(id), seconds);

        /// <summary>
        /// Phase de la houle de la barque <paramref name="id"/> (radians, fixée par son identifiant). Relecture indépendante de la PR #352 :
        /// calculée une fois à la pose (<c>BoatBob.Begin</c>), pas à chaque image (une chaîne et un hachage par barque et par image).
        /// </summary>
        public static double BobPhase(string id) => Unit(id + "/houle") * Math.PI * 2;

        /// <summary>Balancement d'une barque de phase <paramref name="phase"/> (<see cref="BobPhase"/>) à l'instant <paramref name="seconds"/>.</summary>
        public static (double Height, double Roll, double Pitch) Bob(double phase, double seconds)
        {
            return (BobHeight * Math.Sin(seconds * 1.1 + phase), BobRoll * Math.Sin(seconds * 0.8 + phase * 1.7), BobPitch * Math.Sin(seconds * 0.63 + phase * 0.6));
        }

        /// <summary>
        /// Les pièces des pontons de <see cref="Jetties"/> pour les obstacles <paramref name="obstacles"/> : chaque ponton part du point du bord
        /// de son eau le plus proche de son lieu, perpendiculaire à la rive, vers le large. Un ponton dont l'eau manque (autre zone) n'est pas
        /// posé ; il est raccourci tant qu'un tronçon sortirait de l'eau ou toucherait la bande de glace praticable (le chemin d'hiver reste
        /// libre). Une barque ou des roseaux hors de l'eau, une pièce de rive sur un obstacle ou sur un chemin (<paramref name="roads"/>) ne
        /// sont pas posés. Aucun hasard : même liste à chaque appel.
        /// </summary>
        public static List<LakePlacement> Layout(IReadOnlyList<SpaceObstacle> obstacles, IReadOnlyList<StyleRoad>? roads = null)
        {
            var result = new List<LakePlacement>();
            if (obstacles == null) return result;
            var waters = Waters(obstacles);
            if (waters.Count == 0) return result;
            var solids = obstacles.Where(o => !o.Id.StartsWith("riviere", StringComparison.Ordinal)).Select(Points).ToList();
            foreach (LakeJetty jetty in Jetties)
            {
                if (!Shore(waters, jetty.Water, jetty.AnchorX, jetty.AnchorZ, out double sx, out double sz, out double dx, out double dz)) continue;
                double px = -dz, pz = dx;   // travers du ponton (à l'est pour un ponton qui part vers le sud)
                double yaw = YawAlong(dx, dz), across = YawAlong(px, pz);
                int modules = jetty.Modules;
                bool end = jetty.End;
                // Raccourci tant que son bout sort de l'eau libre.
                while (modules > 0 && !Open(waters, sx + dx * (modules * ModuleLength - Inland + (end ? EndLength : 0)), sz + dz * (modules * ModuleLength - Inland + (end ? EndLength : 0))))
                {
                    if (end) end = false;
                    else modules--;
                }
                if (modules == 0) continue;
                for (int i = 0; i < modules; i++)
                {
                    double t = -Inland + ModuleLength / 2 + i * ModuleLength;
                    result.Add(new LakePlacement(jetty.Id + "/troncon" + (i + 1), jetty.Id, LakeProp.Jetty, sx + dx * t, sz + dz * t, yaw, 1));
                }
                double ex = sx + dx * (-Inland + modules * ModuleLength + EndLength / 2), ez = sz + dz * (-Inland + modules * ModuleLength + EndLength / 2);
                int branch = 0;
                if (end)
                {
                    result.Add(new LakePlacement(jetty.Id + "/bout", jetty.Id, LakeProp.JettyEnd, ex, ez, yaw, 1));
                    for (int j = 0; j < jetty.Branch; j++)
                    {
                        double t = EndLength / 2 + ModuleLength / 2 + j * ModuleLength;
                        if (!Open(waters, ex + px * (t + ModuleLength / 2), ez + pz * (t + ModuleLength / 2))) break;
                        result.Add(new LakePlacement(jetty.Id + "/branche" + (j + 1), jetty.Id, LakeProp.Jetty, ex + px * t, ez + pz * t, across, 1));
                        branch++;
                    }
                }
                // Barques : la première le long du dernier tronçon droit (du côté sans branche), la suivante le long de la branche, côté large.
                for (int b = 0; b < jetty.Boats; b++)
                {
                    string id = jetty.Id + "/barque" + (b + 1);
                    double bx, bz, along;
                    if (b == 1 && branch > 0)
                    {
                        double t = EndLength / 2 + ModuleLength / 2 + (branch - 1) * ModuleLength;
                        bx = ex + px * t + dx * BoatAside;
                        bz = ez + pz * t + dz * BoatAside;
                        along = across;
                    }
                    else
                    {
                        int module = Math.Max(0, modules - 1 - b / 2 * 2);
                        double t = -Inland + ModuleLength / 2 + module * ModuleLength, side = b == 0 ? -1 : 1;
                        bx = sx + dx * t + px * side * BoatAside;
                        bz = sz + dz * t + pz * side * BoatAside;
                        along = yaw;
                    }
                    if (!Open(waters, bx, bz, 1.6)) continue;
                    result.Add(new LakePlacement(id, jetty.Id, LakeProp.Boat, bx, bz, Wrap(along + (StyleRules.Variant(id, 2) == 0 ? 0 : 180) + (Unit(id + "/lacet") - 0.5) * 14), 1));
                }
                // Roseaux les pieds dans l'eau, de part et d'autre du pied du ponton.
                for (int r = 0; r < jetty.Reeds; r++)
                {
                    string id = jetty.Id + "/roseaux" + (r + 1);
                    double side = r % 2 == 0 ? -1 : 1, aside = 3.0 + (r / 2) * 3.2 + Unit(id + "/travers") * 0.6, off = 1.7 + Unit(id + "/large") * 0.5;
                    double rx = sx + dx * off + px * side * aside, rz = sz + dz * off + pz * side * aside;
                    if (!Open(waters, rx, rz, 0.8)) continue;
                    result.Add(new LakePlacement(id, jetty.Id, LakeProp.Reeds, rx, rz, Wrap(across + Unit(id + "/lacet") * 360), 0.8 + 0.3 * Unit(id + "/taille")));
                }
                // Sur la rive : une barque au sec d'un côté, le séchoir à filets de l'autre, le long de l'eau.
                if (jetty.Ashore)
                    Ashore(result, jetty, LakeProp.BoatAshore, "/barque_au_sec", sx - dx * 2.8 - px * 5.2, sz - dz * 2.8 - pz * 5.2, across, 30, waters, solids, roads);
                if (jetty.Rack)
                    Ashore(result, jetty, LakeProp.NetRack, "/sechoir", sx - dx * 3.0 + px * 5.6, sz - dz * 3.0 + pz * 5.6, across, 16, waters, solids, roads);
            }
            return result;
        }

        private static void Ashore(List<LakePlacement> result, LakeJetty jetty, LakeProp prop, string suffix, double x, double z, double yaw, double sway,
            List<(string Id, (double X, double Z)[] Points)> waters, List<(string Id, (double X, double Z)[] Points)> solids, IReadOnlyList<StyleRoad>? roads)
        {
            if (!Clear(x, z, AshoreClearance, waters, solids, roads)) return;
            string id = jetty.Id + suffix;
            result.Add(new LakePlacement(id, jetty.Id, prop, x, z, Wrap(yaw + (Unit(id + "/lacet") - 0.5) * sway), 1));
        }

        /// <summary>
        /// Le disque de rayon <paramref name="radius"/> autour de (<paramref name="x"/>, <paramref name="z"/>) est-il sur la terre libre : hors
        /// de l'eau, hors de tout obstacle, et à l'écart des chemins (leur demi-largeur en plus) ?
        /// </summary>
        public static bool Clear(double x, double z, double radius, IReadOnlyList<SpaceObstacle> obstacles, IReadOnlyList<StyleRoad>? roads)
        {
            if (obstacles == null) return true;
            return Clear(x, z, radius, Waters(obstacles), obstacles.Where(o => !o.Id.StartsWith("riviere", StringComparison.Ordinal)).Select(Points).ToList(), roads);
        }

        private static bool Clear(double x, double z, double radius, List<(string Id, (double X, double Z)[] Points)> waters,
            List<(string Id, (double X, double Z)[] Points)> solids, IReadOnlyList<StyleRoad>? roads)
        {
            foreach (var group in new[] { waters, solids })
                foreach (var o in group)
                    if (Inside(o.Points, x, z) || EdgeDistance(o.Points, x, z) < radius) return false;
            if (roads != null)
                foreach (StyleRoad road in roads)
                    for (int i = 0; i + 1 < road.Points.Count; i++)
                        if (SegmentDistance(x, z, road.Points[i].X, road.Points[i].Z, road.Points[i + 1].X, road.Points[i + 1].Z, out _, out _) < radius + road.Width / 2) return false;
            return true;
        }

        // --- Géométrie -------------------------------------------------------------------------------------------------------------

        private static (string Id, (double X, double Z)[] Points) Points(SpaceObstacle o) =>
            (o.Id, o.Points.Select(p => (p.X.Raw / 10000.0, p.Z.Raw / 10000.0)).ToArray());

        private static List<(string Id, (double X, double Z)[] Points)> Waters(IReadOnlyList<SpaceObstacle> obstacles) =>
            obstacles == null ? new List<(string, (double, double)[])>()
                : obstacles.Where(o => o.Id.StartsWith("riviere", StringComparison.Ordinal) && o.Points.Count >= 3).Select(Points).ToList();

        /// <summary>Le point est-il dans l'eau libre (pas la bande de glace praticable), à <paramref name="margin"/> m au moins de tout bord de terre ?</summary>
        private static bool Open(List<(string Id, (double X, double Z)[] Points)> waters, double x, double z, double margin = 0)
        {
            bool inside = false;
            foreach (var w in waters)
            {
                if (!Inside(w.Points, x, z)) continue;
                if (WinterLook.IceWater(w.Id)) return false;
                inside = true;
            }
            if (!inside) return false;
            if (margin <= 0) return true;
            // Assez loin de la terre : les quatre points à la marge sont aussi dans l'eau (une eau voisine compte).
            foreach ((double ox, double oz) in new[] { (margin, 0.0), (-margin, 0.0), (0.0, margin), (0.0, -margin) })
                if (!waters.Any(w => Inside(w.Points, x + ox, z + oz))) return false;
            return true;
        }

        /// <summary>
        /// Le point de la rive le plus proche de (<paramref name="ax"/>, <paramref name="az"/>) sur les eaux dont l'identifiant commence par
        /// <paramref name="prefix"/> (la bande de glace praticable exceptée), et la direction du large (unitaire, perpendiculaire au bord). Un
        /// bord commun à deux eaux (le grand lac est en cinq morceaux) n'est pas une rive : de la terre doit se trouver derrière.
        /// </summary>
        private static bool Shore(List<(string Id, (double X, double Z)[] Points)> waters, string prefix, double ax, double az,
            out double sx, out double sz, out double dx, out double dz)
        {
            sx = sz = dx = dz = 0;
            double best = double.MaxValue;
            foreach (var w in waters)
            {
                if (!w.Id.StartsWith(prefix, StringComparison.Ordinal) || WinterLook.IceWater(w.Id)) continue;
                // « riviere_lac » ne prend pas « riviere_lac_… » d'une autre eau : identifiant exact ou suivi de « _ ».
                if (w.Id.Length > prefix.Length && w.Id[prefix.Length] != '_') continue;
                for (int i = 0; i < w.Points.Length; i++)
                {
                    var a = w.Points[i];
                    var b = w.Points[(i + 1) % w.Points.Length];
                    double length = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Z - a.Z) * (b.Z - a.Z));
                    if (length < 1e-6) continue;
                    double d = SegmentDistance(ax, az, a.X, a.Z, b.X, b.Z, out double qx, out double qz);
                    if (d >= best) continue;
                    double nx = -(b.Z - a.Z) / length, nz = (b.X - a.X) / length;
                    if (!Inside(w.Points, qx + nx * 0.5, qz + nz * 0.5))
                    {
                        nx = -nx;
                        nz = -nz;
                    }
                    if (!Inside(w.Points, qx + nx * 0.5, qz + nz * 0.5)) continue;   // coin trop aigu : pas de large net
                    if (waters.Any(o => Inside(o.Points, qx - nx * 0.5, qz - nz * 0.5))) continue;   // une autre eau derrière : pas une rive
                    best = d;
                    sx = qx;
                    sz = qz;
                    dx = nx;
                    dz = nz;
                }
            }
            return best < double.MaxValue;
        }

        private static double SegmentDistance(double x, double z, double ax, double az, double bx, double bz, out double qx, out double qz)
        {
            double vx = bx - ax, vz = bz - az, l2 = vx * vx + vz * vz;
            double t = l2 < 1e-12 ? 0 : Math.Max(0, Math.Min(1, ((x - ax) * vx + (z - az) * vz) / l2));
            qx = ax + vx * t;
            qz = az + vz * t;
            return Math.Sqrt((x - qx) * (x - qx) + (z - qz) * (z - qz));
        }

        private static double EdgeDistance((double X, double Z)[] polygon, double x, double z)
        {
            double best = double.MaxValue;
            for (int i = 0; i < polygon.Length; i++)
            {
                var a = polygon[i];
                var b = polygon[(i + 1) % polygon.Length];
                best = Math.Min(best, SegmentDistance(x, z, a.X, a.Z, b.X, b.Z, out _, out _));
            }
            return best;
        }

        private static bool Inside((double X, double Z)[] polygon, double x, double z)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
            {
                var a = polygon[i];
                var b = polygon[j];
                if ((a.Z > z) != (b.Z > z) && x < (b.X - a.X) * (z - a.Z) / (b.Z - a.Z) + a.X) inside = !inside;
            }
            return inside;
        }

        /// <summary>Lacet (degrés, Unity) qui met l'axe X d'un modèle le long de la direction (<paramref name="dx"/>, <paramref name="dz"/>).</summary>
        public static double YawAlong(double dx, double dz) => Wrap(Math.Atan2(-dz, dx) * 180 / Math.PI);

        private static double Wrap(double degrees)
        {
            degrees %= 360;
            return degrees < 0 ? degrees + 360 : degrees + 0.0;   // + 0.0 : jamais « -0 »
        }

        /// <summary>Nombre stable de [0, 1[ tiré de <paramref name="key"/> (empreinte FNV-1a, comme <see cref="StyleRules.Variant"/>) : sans hasard.</summary>
        private static double Unit(string key) => StyleRules.Variant(key, 10007) / 10007.0;

        // --- Feu de camp de Gaspard ------------------------------------------------------------------------------------------------

        /// <summary>L'atelier « feu de camp » (lieu <c>feu_de_camp</c> des Vallons, recettes de cuisine de <c>crafting.json</c>).</summary>
        public const string CampfireWorkshop = "feu_de_camp";

        /// <summary>Hauteur (m) des braises au-dessus du pied du modèle (le lit de cendres, dans le cercle de pierres) : les flammes en partent.</summary>
        public const double CampfireEmbers = 0.16;

        /// <summary>Hauteur (m) des flammes : elles lèchent le fond de la marmite pendue au trépied (0,8 m), sans la dépasser.</summary>
        public const double CampfireFlame = 0.62;

        /// <summary>Rayon (m) du foyer d'où partent les flammes (les bûches en cône, au milieu du cercle de 1,3 m).</summary>
        public const double CampfireRadius = 0.2;

        /// <summary>Lueur chaude du feu (couleur, intensité de base, portée en m, hauteur au-dessus du pied en m).</summary>
        public static readonly (double R, double G, double B) CampfireColor = (1.0, 0.56, 0.22);

        public const double CampfireIntensity = 2.6, CampfireRange = 7.0, CampfireLightHeight = 0.55;

        /// <summary>
        /// Budget des particules du feu d'après la machine : flammes, étincelles (0 : aucune), cadence des flammes (par seconde).
        /// <paramref name="mobile"/> : téléphone (le plus léger) ; sinon <paramref name="particles"/> est le facteur de la classe de machine
        /// (<c>DeviceQuality.Scene.Particles</c> : 1 sur un bon PC, moins sur un PC modeste). Bornés : jamais plus de 28 flammes et 12 étincelles.
        /// </summary>
        public static (int Flames, int Sparks, double Rate) CampfireBudget(bool mobile, double particles)
        {
            if (mobile) return (10, 0, 9);
            double k = double.IsNaN(particles) ? 1 : Math.Max(0.4, Math.Min(1, particles));   // relecture de la PR #352 : NaN → plein
            return ((int)Math.Round(28 * k), (int)Math.Round(12 * k), Math.Round(26 * k));
        }

        /// <summary>
        /// Vacillement de la lueur du feu à l'instant <paramref name="seconds"/> : facteur de son intensité, entre 0,8 et 1,1 (deux battements
        /// mêlés, lents et rapides ; décor seulement).
        /// </summary>
        public static double CampfireFlicker(double seconds) =>
            0.95 + 0.1 * Math.Sin(seconds * 7.3) * Math.Sin(seconds * 2.9 + 1.3) + 0.05 * Math.Sin(seconds * 17.1 + 0.4);
    }
}
