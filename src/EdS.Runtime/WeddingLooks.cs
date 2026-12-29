using System;
using System.Collections.Generic;
using System.Linq;

namespace EdS.Runtime
{
    /// <summary>V3.25.5 : où en est la noce à l'écran, d'après la fête d'occasion, le fait « mariés » et la réplique ouverte chez frère Anselme.</summary>
    public enum WeddingMoment
    {
        /// <summary>Les invités attendent (de 10 h aux vœux, ou une cérémonie interrompue).</summary>
        Morning,

        /// <summary>Dame Brunehilde s'avance depuis la guilde.</summary>
        Entrance,

        /// <summary>Elle rejoint le capitaine devant la chapelle.</summary>
        Walk,

        /// <summary>Les discours, les alliances, les vœux et le mot du héros.</summary>
        Vows,

        /// <summary>« Vous voilà mariés » : le baiser, la cloche ou la marmite, les fleurs.</summary>
        Kiss,

        /// <summary>Le banquet et le bal, jusqu'à minuit.</summary>
        Party,
    }

    /// <summary>V3.25.5 : ce que la noce change à la journée des habitants du décor (<see cref="VillageContext.Wedding"/>).</summary>
    public enum WeddingCrowd
    {
        None,

        /// <summary>Avant les vœux : on regarde, personne ne danse.</summary>
        Before,

        /// <summary>Le bal ordinaire d'une fête.</summary>
        Ball,

        /// <summary>Les élixirs sont offerts : tous dansent, jusqu'à minuit.</summary>
        LivelyBall,
    }

    /// <summary>V3.25.5 : la noce telle qu'elle se montre ; immuable, refaite seulement quand l'histoire change. Rien n'est sauvegardé.</summary>
    public sealed class WeddingScene
    {
        /// <param name="knows">Faits du personnage.</param>
        /// <param name="bell">La corde est rendue à la chapelle.</param>
        /// <param name="cakeHeld">Le dialogue de Firmin est ouvert : la pièce montée reste entière jusqu'à la fin de sa réplique.</param>
        public WeddingScene(WeddingMoment moment, string node, Func<string, bool> knows, bool bell, bool cakeHeld)
        {
            if (knows is null) throw new ArgumentNullException(nameof(knows));
            bool Has(string piece) => knows(WeddingLooks.Fact + piece);
            Moment = moment;
            Node = node;
            Bell = bell;
            Witness = Has("temoin.aldric") ? WeddingLooks.Aldric : Has("temoin.thibaut") ? WeddingLooks.Thibaut : null;
            Benches = Has("bancs");
            BenchesByHand = Has("bancs.main");
            Cake = Has("piece_montee");
            CakeByHand = Has("piece_montee.main");
            CakeEaten = Has("fete.gateau") && !cakeHeld;
            Horseshoes = Has("fers");
            Elixirs = Has("elixirs");
            CopperLanterns = Has("lanternes");
            BuffetRelieved = Has("fete.buffet");
            // « Il y avait six poissons fumés. J'en ai compté cinq. » (Aldric, une fois la fête commencée.)
            Fish = !Has("poissons") ? 0 : moment == WeddingMoment.Party ? WeddingLooks.FishServed - 1 : WeddingLooks.FishServed;
            DecorKey = string.Concat(Benches ? BenchesByHand ? "B" : "b" : "-", Horseshoes ? "f" : "-", CopperLanterns ? "l" : "-", Bell ? "c" : "m");
            TableKey = string.Concat(!Cake ? "-" : CakeEaten ? "0" : CakeByHand ? "G" : "g", Elixirs ? "e" : "-", Fish.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        public WeddingMoment Moment { get; }

        /// <summary>Réplique ouverte chez frère Anselme pendant la cérémonie, ou une chaîne vide.</summary>
        public string Node { get; }

        /// <summary>La corde est rendue à la chapelle : la cloche sonne ; sinon Lison tape sur une marmite.</summary>
        public bool Bell { get; }

        /// <summary>Le témoin (identifiant du PNJ), ou null.</summary>
        public string? Witness { get; }

        // Ce qui a été livré, et rien d'autre : une pièce qui manque ne se montre pas.
        public bool Benches { get; }
        public bool BenchesByHand { get; }
        public bool Cake { get; }
        public bool CakeByHand { get; }

        /// <summary>Le gâteau est coupé et mangé (« Il n'en reste rien ») : un plat et des miettes.</summary>
        public bool CakeEaten { get; }
        public bool Horseshoes { get; }
        public bool Elixirs { get; }
        public bool CopperLanterns { get; }
        public bool BuffetRelieved { get; }
        public int Fish { get; }

        /// <summary>La cérémonie se joue (la réplique ouverte est celle des vœux).</summary>
        public bool Ceremony => Moment != WeddingMoment.Morning && Moment != WeddingMoment.Party;

        public WeddingCrowd Crowd => Moment != WeddingMoment.Party ? WeddingCrowd.Before : Elixirs ? WeddingCrowd.LivelyBall : WeddingCrowd.Ball;

        /// <summary>Le recueillement : ni musique ni bal pendant les vœux, jusqu'à « vous voilà mariés ».</summary>
        public bool Quiet => Moment == WeddingMoment.Entrance || Moment == WeddingMoment.Walk || Moment == WeddingMoment.Vows;

        /// <summary>Ce que montre le décor fixe, puis la table : chacun n'est refait que si sa clé change.</summary>
        public string DecorKey { get; }
        public string TableKey { get; }
    }

    /// <summary>Ce que regarde un invité (<see cref="WeddingPose"/>).</summary>
    public enum WeddingGaze
    {
        Point,
        Bride,
        Groom,
        Couple,
        Hero,
    }

    /// <summary>
    /// V3.25.5 : ce que l'affichage fait d'un invité : où il se tient (la place du monde, sauf pendant la cérémonie), ce qu'il regarde, son geste.
    /// Le cœur ne change pas : on lui parle toujours à la place du monde.
    /// </summary>
    public readonly struct WeddingPose : IEquatable<WeddingPose>
    {
        public WeddingPose(double x, double z, WeddingGaze gaze, double lookX = 0, double lookZ = 0, VillagerActivity? play = null, bool firm = false, bool eyesDown = false, double pace = 1, bool reach = false, double open = 0)
        {
            X = x;
            Z = z;
            Gaze = gaze;
            LookX = lookX;
            LookZ = lookZ;
            Play = play;
            Firm = firm;
            EyesDown = eyesDown;
            Pace = pace;
            Reach = reach;
            Open = open;
        }

        public double X { get; }
        public double Z { get; }
        public WeddingGaze Gaze { get; }
        public double LookX { get; }
        public double LookZ { get; }

        /// <summary>Geste en boucle une fois arrivé (danse, salut) ; null : il attend.</summary>
        public VillagerActivity? Play { get; }

        /// <summary>Il ne se tourne pas vers le héros qui passe (cérémonie, danse).</summary>
        public bool Firm { get; }

        /// <summary>« Aldric regarde ses pieds. »</summary>
        public bool EyesDown { get; }

        /// <summary>Allure de marche (1 : le pas ordinaire des PNJ).</summary>
        public double Pace { get; }

        /// <summary>V3.25.7 : le bras tendu vers le banc, debout (<see cref="WeddingLooks.PlacesNode"/>).</summary>
        public bool Reach { get; }

        /// <summary>V3.25.7 : le corps s'ouvre de cet angle (degrés) à côté de ce que la tête regarde.</summary>
        public double Open { get; }

        public bool Equals(WeddingPose o) => X == o.X && Z == o.Z && Gaze == o.Gaze && LookX == o.LookX && LookZ == o.LookZ && Play == o.Play && Firm == o.Firm && EyesDown == o.EyesDown && Pace == o.Pace && Reach == o.Reach && Open == o.Open;
        public override bool Equals(object? o) => o is WeddingPose p && Equals(p);
        public override int GetHashCode() => X.GetHashCode() * 31 + Z.GetHashCode();
    }

    /// <summary>Un objet du décor de la noce au sol : son milieu, son orientation (degrés), sa largeur et sa profondeur (m).</summary>
    public readonly struct WeddingPiece
    {
        public WeddingPiece(string id, double x, double z, double yaw, double width, double depth)
        {
            Id = id;
            X = x;
            Z = z;
            Yaw = yaw;
            Width = width;
            Depth = depth;
        }

        public string Id { get; }
        public double X { get; }
        public double Z { get; }
        public double Yaw { get; }
        public double Width { get; }
        public double Depth { get; }

        /// <summary>Distance (m) du point à l'emprise ; 0 dedans.</summary>
        public double Distance(double x, double z)
        {
            double a = Yaw * Math.PI / 180, dx = x - X, dz = z - Z, c = Math.Cos(a), s = Math.Sin(a);
            double u = Math.Max(0, Math.Abs(dx * c - dz * s) - Width / 2), v = Math.Max(0, Math.Abs(dx * s + dz * c) - Depth / 2);
            return Math.Sqrt(u * u + v * v);
        }
    }

    /// <summary>
    /// V3.25.5 (« Des noces au Bourg », docs/PLAN_MARIAGE.md) : la mise en scène des noces sur le parvis, sans Unity : moments, places du décor, places
    /// et regards des invités pendant la cérémonie, habitants du décor, sons faits par le code. Affichage seulement : aucune règle, aucun obstacle, aucun
    /// texte, rien de sauvegardé. Les places des PNJ restent celles de <c>story.json</c>, sauf celles des mariés le temps des vœux.
    /// </summary>
    public static class WeddingLooks
    {
        public const string Feast = "festival.noces_du_bourg", Fact = "fact.v325.noces.", Married = Fact + "maries", BellQuest = "quest.cloches_de_la_chapelle";
        public const string Priest = "npc.pretre", Groom = "npc.capitaine", Bride = "npc.maitresse_guilde", Aldric = "npc.archer_garde", Thibaut = "npc.thibaut", Lison = "npc.lison",
            Baker = "npc.boulanger", Innkeeper = "npc.aubergiste";

        /// <summary>Activité (<c>story.json</c>) d'un invité qui danse.</summary>
        public const string DanceActivity = "danse";

        public const int FishServed = 6;

        /// <summary>« Trente-deux places assises. J'ai recompté : trente-deux. » (Aubin) : quatre par banc.</summary>
        public const int SeatsPerBench = 4;

        // --- Moments -------------------------------------------------------------------------------------------------------------------

        /// <summary>Répliques de la cérémonie chez frère Anselme (<c>story.json</c>, vérifiées par les tests), dans l'ordre.</summary>
        public const string EntranceNode = "v3254_cortege", ArmNode = "v3254_bras", WaitNode = "v3254_attendre", PlacesNode = "v3254_places", SpeechNode = "v3254_discours",
            RingsNode = "v3254_alliances", HisNode = "v3254_lui", HersNode = "v3254_elle", WordNode = "v3254_mot", AfterPrefix = "v3254_apres_", EndNode = "v3254_fin";

        /// <summary>Le moment montré ; <paramref name="node"/> : réplique ouverte chez frère Anselme, ou null.</summary>
        public static WeddingMoment MomentOf(bool married, string? node)
        {
            if (node == EndNode) return WeddingMoment.Kiss;
            if (married) return WeddingMoment.Party;
            switch (node)
            {
                case EntranceNode: return WeddingMoment.Entrance;
                case ArmNode:
                case WaitNode: return WeddingMoment.Walk;
                case PlacesNode:
                case SpeechNode:
                case RingsNode:
                case HisNode:
                case HersNode:
                case WordNode: return WeddingMoment.Vows;
                default: return node != null && node.StartsWith(AfterPrefix, StringComparison.Ordinal) ? WeddingMoment.Vows : WeddingMoment.Morning;
            }
        }

        // --- Décor ---------------------------------------------------------------------------------------------------------------------

        /// <summary>Milieu de la fête : au-delà de <see cref="Reach"/> m, plus rien n'est dessiné.</summary>
        public const double CenterX = -1097, CenterZ = -39, Reach = 75;

        public const double ArchX = -1103.8, ArchZ = -38.0, TableX = -1094.9, TableZ = -36.05, TableLength = 3.4, TableDepth = 0.86, TableTop = 0.86;
        public const double PoleX = -1089.4, PoleZ = -43.4, BarrelX = -1094.3, BarrelZ = -32.5, PotX = -1099.95, PotZ = -38.5;
        public const double BenchLength = 2.4, BenchDepth = 0.38, BenchHeight = 0.46;

        /// <summary>Linteau des fers : au-dessus de la porte de la guilde (−1 123 ; −40), contre sa façade (z = −41).</summary>
        public const double GuildX = -1123, GuildZ = -40.86, GuildY = 2.78;

        /// <summary>Les deux places vides du premier rang, pour Hubert et Basile, au bout du banc où se tient Thibaut.</summary>
        public static readonly IReadOnlyList<(double X, double Z)> EmptySeats = new[] { (-1105.35, -33.85), (-1104.65, -33.85) };

        /// <summary>Où se tient Thibaut pour poser la main sur le banc : debout devant lui, à côté des deux places vides.</summary>
        public const double BenchX = -1103.95, BenchZ = -34.4;

        /// <summary>Les bancs : les deux premiers (ceux que le héros a livrés) font le premier rang ; les autres viennent du bourg.</summary>
        public static readonly IReadOnlyList<WeddingPiece> Benches = new[]
        {
            Bench("rang1_gauche", -1104.55, -33.85, 0), Bench("rang1_droite", -1101.05, -33.85, 0), Bench("rang1_bout", -1098.4, -33.85, 0),
            Bench("rang2_gauche", -1104.1, -32.0, 0), Bench("rang2_droite", -1099.2, -32.0, 0),
            Bench("table", -1094.9, -34.85, 0), Bench("bal_est", -1084.6, -43.2, 90), Bench("bal_sud", -1089.6, -46.6, 0),
        };

        private static WeddingPiece Bench(string id, double x, double z, double yaw) => new WeddingPiece("banc_" + id, x, z, yaw, BenchLength, BenchDepth);

        /// <summary>Les mâts fleuris qui portent les guirlandes et les lanternes, autour du parvis et du bal.</summary>
        public static readonly IReadOnlyList<(double X, double Z)> Posts = new[]
        {
            (-1106.7, -32.6), (-1096.9, -31.1), (-1092.3, -32.6), (-1092.2, -37.8), (-1085.1, -41.0), (-1085.1, -46.0), (-1094.4, -47.6), (-1098.2, -39.9),
        };

        /// <summary>Guirlandes d'un mât à l'autre (rangs dans <see cref="Posts"/>) ; <see cref="ToPole"/> : jusqu'à la couronne du mât des danses.</summary>
        public const int ToPole = -1;
        public static readonly IReadOnlyList<(int From, int To)> Garlands = new[] { (0, 1), (1, 2), (2, 3), (3, 4), (7, 3), (3, ToPole), (4, ToPole), (5, ToPole), (6, ToPole) };

        /// <summary>Lanternes ordinaires : ces mâts-là. Avec le cuivre offert, une lanterne de cuivre à chaque mât et sous chaque guirlande.</summary>
        public static readonly IReadOnlyList<int> PlainLanterns = new[] { 0, 3, 5 };

        /// <summary>Ce qui se pose au sol, avec son emprise (tests, habitants du décor) ; <paramref name="bell"/> : pas de marmite.</summary>
        public static IReadOnlyList<WeddingPiece> Pieces(bool bell)
        {
            var list = new List<WeddingPiece>(Benches)
            {
                new WeddingPiece("arche_gauche", ArchX - 1.3, ArchZ, 0, 0.55, 0.6),
                new WeddingPiece("arche_droite", ArchX + 1.3, ArchZ, 0, 0.55, 0.6),
                new WeddingPiece("table", TableX, TableZ, 0, TableLength, TableDepth),
                new WeddingPiece("mat_des_danses", PoleX, PoleZ, 0, 0.9, 0.9),
                new WeddingPiece("tonneau", BarrelX, BarrelZ, 0, 1.0, 0.75),
            };
            foreach (double sx in new[] { -1.0, 1.0 })
                foreach (double sz in new[] { -1.0, 1.0 })
                    list.Add(new WeddingPiece("dais", TableX + sx * DaisHalfLength, TableZ + sz * DaisHalfDepth, 0, 0.08, 0.08));
            for (int i = 0; i < Posts.Count; i++) list.Add(new WeddingPiece("mat_" + i, Posts[i].X, Posts[i].Z, 0, 0.36, 0.36));
            if (!bell) list.Add(new WeddingPiece("marmite", PotX, PotZ, 0, 0.44, 0.44));
            return list;
        }

        /// <summary>Demi-longueur et demi-profondeur (m) entre les poteaux du dais qui abrite le banquet.</summary>
        public const double DaisHalfLength = 1.9, DaisHalfDepth = 0.74, DaisEave = 2.42, DaisRidge = 2.86, DaisOver = 0.24;

        /// <summary>Le dais vu de la neige qui tombe : aucun flocon ne le traverse pour tomber sur le gâteau (<see cref="SnowShelter"/>).</summary>
        public static readonly (string Id, IReadOnlyList<(double X, double Z)> Points) Cover = (SnowfallLooks.StallRoof + "noces", new[]
        {
            (TableX - DaisHalfLength - DaisOver, TableZ - DaisHalfDepth - DaisOver), (TableX + DaisHalfLength + DaisOver, TableZ - DaisHalfDepth - DaisOver),
            (TableX + DaisHalfLength + DaisOver, TableZ + DaisHalfDepth + DaisOver), (TableX - DaisHalfLength - DaisOver, TableZ + DaisHalfDepth + DaisOver),
        });

        /// <summary>Modèles des fêtes déjà dans le dépôt : l'arche aux rubans, la bannière aux deux boucles, le mât des danses.</summary>
        public const string ArchModel = "F02_D02", BannerModel = "F02_D01", PoleModel = "F06_D03";

        /// <summary>Hauteur (m) du bas des deux bannières, pendues aux mâts, et de la couronne du mât des danses, où montent les guirlandes.</summary>
        public const double BannerY = 1.05, PoleTop = 3.3, PostTop = 2.95;

        /// <summary>Mâts qui portent une bannière.</summary>
        public static readonly IReadOnlyList<int> BannerPosts = new[] { 0, 7 };

        // --- Machine --------------------------------------------------------------------------------------------------------------------

        /// <summary>Lumières allumées en même temps le soir (les vitres brillent toujours) : la table, le bal, puis le parvis et les mariés.</summary>
        public static int Lights(DeviceTier tier) => tier == DeviceTier.Phone ? 0 : tier == DeviceTier.Modest ? 2 : 4;

        /// <summary>Places des lumières (x, y, z), dans l'ordre où le budget les donne.</summary>
        public static readonly IReadOnlyList<(double X, double Y, double Z)> LightSpots = new[]
        {
            (TableX, 2.2, TableZ + 0.2), (PoleX, 2.9, PoleZ + 1.4), (-1102.4, 2.7, -35.6), (-1092.2, 2.6, -38.6),
        };

        /// <summary>Pétales en l'air au plus.</summary>
        public static int Petals(DeviceTier tier) => tier == DeviceTier.Phone ? 24 : tier == DeviceTier.Modest ? 60 : 110;

        /// <summary>
        /// Habitants du décor permis quand la noce est en vue : seize invités ont un corps, ce sont donc eux qui cèdent la place, jamais les invités. Avec
        /// les élixirs offerts, un peu plus de monde au bal.
        /// </summary>
        public static int ResidentCap(int cap, bool elixirs) => Math.Max(0, cap) * (elixirs ? 8 : 6) / 10;

        /// <summary>Distance (m) au milieu de la fête où ce plafond s'applique.</summary>
        public const double CrowdReach = 60;

        /// <summary>
        /// La noce est assez près pour ce plafond ; <paramref name="already"/> : il s'applique déjà (la même marge que le décor : on n'ajoute ni ne retire
        /// des habitants à chaque pas autour de la limite).
        /// </summary>
        public static bool CrowdNear(double x, double z, bool already) => Within(x, z, CrowdReach, already);

        /// <summary>Le décor se dessine d'ici ; <paramref name="already"/> : il est déjà montré.</summary>
        public static bool InReach(double x, double z, bool already) => Within(x, z, Reach, already);

        /// <summary>Marge (m) pour cesser, au-delà de la distance où l'on commence.</summary>
        public const double ReachMargin = 5;

        private static bool Within(double x, double z, double reach, bool already)
        {
            double dx = x - CenterX, dz = z - CenterZ, most = reach + (already ? ReachMargin : 0);
            return dx * dx + dz * dz < most * most;
        }

        /// <summary>
        /// Place d'un habitant du décor ce jour-là : le côté ouest du puits est pris par le banquet et les invités ; qui devait s'y tenir passe à l'est du
        /// puits, en face. Les autres places ne changent pas.
        /// </summary>
        public static (double X, double Z, double Yaw) ResidentSpot(double x, double z, double yaw)
        {
            if (x > -1092.2 || x < -1107 || z > -30.9 || z < -41.2) return (x, z, yaw);
            const double well = -1090;
            double mirrored = 2 * well - x;
            // Trop loin en face (devant les maisons de l'est) : au plus près du puits.
            return (Math.Min(mirrored, -1083.2), z, -yaw);
        }

        /// <summary>Une place de la journée d'un habitant, le jour des noces : déplacée si la noce la prend, et son geste sur la place.</summary>
        public static LifeSpot ResidentAt(WeddingCrowd crowd, LifeSpot spot)
        {
            if (crowd == WeddingCrowd.None || spot.Indoors) return spot;
            (double x, double z, double yaw) = ResidentSpot(spot.X, spot.Z, spot.Yaw);
            VillagerActivity activity = spot.Place != LifePlace.Feast ? spot.Activity : crowd == WeddingCrowd.LivelyBall ? VillagerActivity.Dance
                : crowd == WeddingCrowd.Before && spot.Activity == VillagerActivity.Dance ? VillagerActivity.Look : spot.Activity;
            return new LifeSpot(x, z, yaw, spot.Place, activity, false);
        }

        /// <summary>Le passage laissé au nord, le long de l'auberge : là marchent les habitants qui traversent la place.</summary>
        public const double LaneZ = -30.45;

        private const double WestX = -1107.2, EastX = -1092.4, SouthZ = -41.2, NorthZ = -30.9, WestTurn = -1107.6, EastTurn = -1091.65;

        /// <summary>
        /// Un trajet d'habitant qui passerait entre les mariés et le banquet (la rue traverse le parvis) longe l'auberge à la place : de là où il entre dans la
        /// noce à là où il en sort. Rend <paramref name="path"/> lui-même s'il n'y entre pas.
        /// </summary>
        public static IReadOnlyList<(double X, double Z)> Around(IReadOnlyList<(double X, double Z)> path)
        {
            if (path is null) throw new ArgumentNullException(nameof(path));
            path = Lane(path);
            foreach (WeddingPiece p in Pieces(true))
            {
                if (p.X > WestX && p.X < EastX && p.Z > SouthZ && p.Z < NorthZ) continue;   // dans la noce : déjà contourné
                bool across = Math.Abs(p.Yaw - 90) < 1;
                path = Skirt(path, p.X, p.Z, (across ? p.Depth : p.Width) / 2, (across ? p.Width : p.Depth) / 2);
            }
            return path;
        }

        /// <summary>Contourne un objet posé hors du parvis (mâts, bancs du bal, mât des danses) par le côté le plus court ; le même trajet s'il est loin.</summary>
        private static IReadOnlyList<(double X, double Z)> Skirt(IReadOnlyList<(double X, double Z)> path, double cx, double cz, double halfX, double halfZ)
        {
            const double near = 0.3, corner = 0.38;
            if (!Cross(path, cx - halfX - near, cx + halfX + near, cz - halfZ - near, cz + halfZ + near, out int first, out int last, out (double X, double Z) enter, out (double X, double Z) leave)) return path;
            // Côtés dans l'ordre ouest, nord, est, sud ; le coin i est entre le côté i et le suivant.
            double w = cx - halfX - corner, e = cx + halfX + corner, s = cz - halfZ - corner, n = cz + halfZ + corner;
            (double X, double Z)[] corners = { (w, n), (e, n), (e, s), (w, s) };
            int Side((double X, double Z) p)
            {
                double[] gaps = { p.X - w, n - p.Z, e - p.X, p.Z - s };
                int best = 0;
                for (int i = 1; i < 4; i++) if (gaps[i] < gaps[best]) best = i;
                return best;
            }
            int from = Side(enter), to = Side(leave);
            // Entré et sorti par le même côté : droit de l'un à l'autre, le long de ce côté.
            var one = new List<(double X, double Z)> { enter };
            for (int i = from; i != to; i = (i + 1) % 4) one.Add(corners[i]);
            one.Add(leave);
            var other = new List<(double X, double Z)> { enter };
            for (int i = from; i != to; i = (i + 3) % 4) other.Add(corners[(i + 3) % 4]);
            other.Add(leave);
            var around = new List<(double X, double Z)>();
            for (int i = 0; i <= first; i++) around.Add(path[i]);
            around.AddRange(VillageRoads.Length(one) <= VillageRoads.Length(other) ? one : other);
            for (int i = last + 1; i < path.Count; i++) around.Add(path[i]);
            return around;
        }

        /// <summary>Le trajet passe par un rectangle : son premier et son dernier segment dedans, où il entre et où il sort.</summary>
        private static bool Cross(IReadOnlyList<(double X, double Z)> path, double minX, double maxX, double minZ, double maxZ, out int first, out int last, out (double X, double Z) enter,
            out (double X, double Z) leave)
        {
            first = last = -1;
            enter = leave = default;
            for (int i = 0; i + 1 < path.Count; i++)
                if (Clip(path[i], path[i + 1], minX, maxX, minZ, maxZ, out double from, out double to))
                {
                    (double ax, double az) = path[i];
                    double dx = path[i + 1].X - ax, dz = path[i + 1].Z - az;
                    if (first < 0)
                    {
                        first = i;
                        enter = (ax + dx * from, az + dz * from);
                    }
                    last = i;
                    leave = (ax + dx * to, az + dz * to);
                }
            return first >= 0;
        }

        /// <summary>Le parvis lui-même : par le passage du nord.</summary>
        private static IReadOnlyList<(double X, double Z)> Lane(IReadOnlyList<(double X, double Z)> path)
        {
            if (!Cross(path, WestX, EastX, SouthZ, NorthZ, out int first, out int last, out (double X, double Z) enter, out (double X, double Z) leave)) return path;
            var around = new List<(double X, double Z)>();
            for (int i = 0; i <= first; i++) around.Add(path[i]);
            around.Add(enter);
            Corner(around, enter, false);
            Corner(around, leave, true);
            around.Add(leave);
            for (int i = last + 1; i < path.Count; i++) around.Add(path[i]);
            return around;
        }

        /// <summary>Du bord de la noce au passage (<paramref name="back"/> : l'inverse), par le côté le plus proche ; du nord, tout droit.</summary>
        private static void Corner(List<(double X, double Z)> path, (double X, double Z) edge, bool back)
        {
            if (edge.Z > NorthZ - 0.01)
            {
                path.Add((edge.X, LaneZ));
                return;
            }
            double x = edge.X < (WestX + EastX) / 2 ? WestTurn : EastTurn;
            path.Add(back ? (x, LaneZ) : (x, edge.Z));
            path.Add(back ? (x, edge.Z) : (x, LaneZ));
        }

        /// <summary>Part du segment (de 0 à 1) dans un rectangle ; faux s'il n'y passe pas.</summary>
        private static bool Clip((double X, double Z) a, (double X, double Z) b, double minX, double maxX, double minZ, double maxZ, out double from, out double to)
        {
            double lo = 0, hi = 1;
            bool Side(double start, double way, double min, double max)
            {
                if (Math.Abs(way) < 1e-9) return start > min && start < max;
                double p = (min - start) / way, q = (max - start) / way;
                lo = Math.Max(lo, Math.Min(p, q));
                hi = Math.Min(hi, Math.Max(p, q));
                return lo < hi;
            }
            bool inside = Side(a.X, b.X - a.X, minX, maxX) && Side(a.Z, b.Z - a.Z, minZ, maxZ);
            from = lo;
            to = hi;
            return inside && hi - lo > 1e-9;
        }

        /// <summary>Le banquet dîne en grande musique (« King's Feast »), puis le bal prend le soir (« Minstrel Dance »).</summary>
        public const int BallMinute = 19 * 60;

        public static bool Banquet(WeddingScene scene, double minute) => (scene ?? throw new ArgumentNullException(nameof(scene))).Moment == WeddingMoment.Party && minute < BallMinute;

        // --- Mise en scène -------------------------------------------------------------------------------------------------------------

        /// <summary>Places des mariés devant frère Anselme pendant les vœux, puis l'un contre l'autre au baiser.</summary>
        public const double BrideX = -1104.35, GroomX = -1103.25, AltarZ = -36.65, KissBrideX = -1104.0, KissGroomX = -1103.45;

        /// <summary>Pendant leurs vœux, les mariés se regardent, le corps un peu ouvert (degrés) vers frère Anselme, donc vers la caméra.</summary>
        public const double VowsOpen = 20;

        /// <summary>Le chemin du cortège contourne l'étal de l'officine : elle passe par ce point, entre la guilde et la chapelle.</summary>
        public const double TurnX = -1108.4, TurnZ = -39.0;

        /// <summary>
        /// Pose d'un invité. <paramref name="x"/>, <paramref name="z"/> : sa place dans le monde ; <paramref name="heldX"/>, <paramref name="heldZ"/> : celle d'avant
        /// les vœux (tenue jusqu'à la fin du baiser) ; <paramref name="shownX"/> : où son corps est montré ; <paramref name="activity"/> : celle des données.
        /// </summary>
        public static WeddingPose PoseOf(WeddingScene scene, string npc, string? activity, double x, double z, double heldX, double heldZ, double shownX)
        {
            if (scene is null) throw new ArgumentNullException(nameof(scene));
            switch (scene.Moment)
            {
                case WeddingMoment.Morning:
                    if (npc == Bride)
                    {
                        // Cérémonie interrompue : elle revient devant la guilde par le même chemin.
                        bool back = shownX > TurnX + 0.2;
                        return new WeddingPose(back ? TurnX : x, back ? TurnZ : z, WeddingGaze.Groom);
                    }
                    return new WeddingPose(x, z, npc == Groom ? WeddingGaze.Bride : WeddingGaze.Point, ArchX, ArchZ + 0.8);
                case WeddingMoment.Party: return Party(scene, npc, activity, x, z);
            }
            bool walking = scene.Moment == WeddingMoment.Entrance || scene.Moment == WeddingMoment.Walk, kiss = scene.Moment == WeddingMoment.Kiss;
            if (npc == Bride)
            {
                if (kiss) return new WeddingPose(KissBrideX, AltarZ, WeddingGaze.Groom, firm: true);
                // Le tournant d'abord, puis le parvis ; en retard sur les répliques, elle presse le pas (« Elle ne ralentit pas »).
                bool turned = scene.Moment != WeddingMoment.Entrance && shownX > TurnX - 0.3;
                double pace = scene.Moment == WeddingMoment.Vows ? 1.8 : 1.15;
                if (!turned) return new WeddingPose(TurnX, TurnZ, WeddingGaze.Groom, firm: true, pace: pace);
                return new WeddingPose(BrideX, AltarZ, scene.Node == HisNode || scene.Node == HersNode ? WeddingGaze.Groom : scene.Node == RingsNode || scene.Node == WordNode ? WeddingGaze.Hero : WeddingGaze.Point,
                    GroomX, AltarZ - 2, firm: true, pace: pace, open: scene.Node == HisNode || scene.Node == HersNode ? VowsOpen : 0);   // vers frère Anselme, comme le capitaine (V3.25.7 : plus vers la guilde, le dos à la caméra)
            }
            if (npc == Groom)
            {
                if (kiss) return new WeddingPose(KissGroomX, AltarZ, WeddingGaze.Bride, firm: true);
                bool her = walking || scene.Node == HisNode || scene.Node == HersNode;
                return new WeddingPose(GroomX, AltarZ, her ? WeddingGaze.Bride : scene.Node == RingsNode || scene.Node == WordNode ? WeddingGaze.Hero : WeddingGaze.Point, BrideX, AltarZ - 2, firm: true, open: scene.Node == HisNode || scene.Node == HersNode ? -VowsOpen : 0);
            }
            // « Thibaut pose la main sur le banc, un instant. »
            if (npc == Thibaut && scene.Node == PlacesNode) return new WeddingPose(BenchX, BenchZ, WeddingGaze.Point, EmptySeats[1].X - 0.1, EmptySeats[1].Z, firm: true, reach: true);
            if (kiss)
            {
                if (npc == Aldric) return new WeddingPose(heldX, heldZ, WeddingGaze.Couple, firm: true, eyesDown: true);
                if (npc == Lison && !scene.Bell) return new WeddingPose(heldX, heldZ, WeddingGaze.Point, PotX, PotZ, VillagerActivity.Gather, true);
                return new WeddingPose(heldX, heldZ, WeddingGaze.Couple, play: npc == Priest ? (VillagerActivity?)null : VillagerActivity.Wave, firm: true);
            }
            if (walking) return new WeddingPose(heldX, heldZ, WeddingGaze.Bride, firm: true);
            return new WeddingPose(heldX, heldZ, scene.Node == WordNode && npc != Priest ? WeddingGaze.Hero : WeddingGaze.Couple, firm: true);
        }

        private static WeddingPose Party(WeddingScene scene, string npc, string? activity, double x, double z)
        {
            if (activity == DanceActivity) return new WeddingPose(x, z, WeddingGaze.Point, PoleX, PoleZ, VillagerActivity.Dance, true);
            // Firmin et Aldric se tiennent derrière la table, tournés vers qui vient manger.
            if (npc == Baker || (npc == Aldric && !scene.BuffetRelieved)) return new WeddingPose(x, z, WeddingGaze.Point, x, TableZ + 1);
            return npc == Bride || npc == Groom || npc == Thibaut ? new WeddingPose(x, z, WeddingGaze.Point, PoleX, PoleZ) : new WeddingPose(x, z, WeddingGaze.Couple);
        }

        /// <summary>
        /// Où attendent les compagnons du héros pendant la cérémonie, par deux (un héros en a deux au plus) : au bout du premier rang ; derrière frère Anselme, à
        /// l'est ; devant la chapelle, à l'ouest. À chaque plan, la première paire hors du champ (<see cref="AsideFor"/>) ; ils y sont tournés vers les mariés.
        /// </summary>
        public static readonly IReadOnlyList<(double X, double Z)> AsideSpots = new[] { (-1107.75, -33.9), (-1108.0, -32.7), (-1097.2, -40.9), (-1096.9, -39.4), (-1110.0, -43.0), (-1111.0, -44.0) };

        /// <summary>La place du compagnon <paramref name="slot"/> dans la paire <paramref name="pair"/>.</summary>
        public static (double X, double Z) AsideSpot(int pair, int slot) => AsideSpots[Math.Max(0, Math.Min(AsideSpots.Count / 2 - 1, pair)) * 2 + Math.Abs(slot % 2)];

        /// <summary>La première paire que ce plan ne montre pas, bouclier compris ; sinon la plus éloignée de l'axe de la vue.</summary>
        public static int AsideFor(FilmShot shot, double aspect)
        {
            for (int pair = 0; pair < AsideSpots.Count / 2; pair++)
                if (!Seen(AsideSpot(pair, 0)) && !Seen(AsideSpot(pair, 1))) return pair;
            int best = 0;
            double most = -1;
            for (int pair = 0; pair < AsideSpots.Count / 2; pair++)
            {
                (double x, double z) = AsideSpot(pair, 0);
                double off = Math.Abs(Locomotion.Wrap(StyleRules.FaceYaw(shot.X, shot.Z, x, z) - shot.Yaw));
                if (off <= most) continue;
                most = off;
                best = pair;
            }
            return best;
            bool Seen((double X, double Z) at) => WeddingFilm.InField(shot, at.X, at.Z, WeddingFilm.Gear, aspect, double.MaxValue);
        }

        /// <summary>Distance (m) à l'autel sous laquelle un compagnon s'écarte, et son pas (m/s).</summary>
        public const double AsideReach = 14, AsidePace = 1.9;

        /// <summary>
        /// Les disques clairs du sol (point de voyage de la place, seuils) cachés sur le parvis le jour des noces : le nom et la touche d'action restent, le
        /// service ne change pas. Pendant la cérémonie, celui de la guilde aussi : la mariée s'y tient.
        /// </summary>
        public static bool HidesDisc(WeddingScene scene, double x, double z)
        {
            if (scene is null) throw new ArgumentNullException(nameof(scene));
            return (x > -1111 && x < -1083 && z > -49 && z < -28.5) || (scene.Ceremony && Math.Abs(x - GuildX) < 3 && Math.Abs(z + 40) < 3);
        }

        // --- Tenues et passage --------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Une tenue se fixe aux os dans la pose du moment. Elle attend donc que l'animation ait vraiment posé le corps (un corps jamais animé a les bras en
        /// croix) : <paramref name="animated"/> secondes d'animation, même hors champ, et le corps arrêté ; en marche, on finit par l'habiller.
        /// </summary>
        public static bool ReadyToDress(double animated, bool walking) => animated >= 0.4 && (!walking || animated >= 4);

        /// <summary>De quel côté du tournant est montrée la mariée : sa pose (<see cref="PoseOf"/>) ne change que si ce côté change.</summary>
        public static int SideOfTurn(double shownX) => shownX <= TurnX - 0.3 ? 0 : shownX <= TurnX + 0.2 ? 1 : 2;

        // --- Sons faits par le code ------------------------------------------------------------------------------------------------------

        /// <summary>« À toute volée » : durée (s) de la volée ; coups de la marmite de Lison et leur écart (s).</summary>
        public const double PealSeconds = 14, PotGap = 0.42;
        public const int PotStrikes = 16;

        /// <summary>Un coup sur une marmite de fonte, en échantillons mono de −1 à 1 : partiels serrés et discordants, vite éteints. Pur et déterministe.</summary>
        public static float[] PotStrike(int rate = 22050)
        {
            if (rate < 8000 || rate > 96000) throw new ArgumentOutOfRangeException(nameof(rate));
            var data = new float[(int)(0.55 * rate)];
            double[] hertz = { 412, 655, 1130, 1764, 2390, 3180 }, gain = { 0.55, 0.45, 0.4, 0.28, 0.2, 0.12 }, decay = { 9, 11, 14, 19, 26, 34 };
            double peak = 1e-9;
            var raw = new double[data.Length];
            for (int i = 0; i < raw.Length; i++)
            {
                double t = i / (double)rate, v = 0;
                for (int k = 0; k < hertz.Length; k++) v += gain[k] * Math.Exp(-decay[k] * t) * Math.Sin(2 * Math.PI * hertz[k] * t);
                raw[i] = v * Math.Min(1, t * 900) * Math.Min(1, (raw.Length - i) / (0.02 * rate));
                peak = Math.Max(peak, Math.Abs(raw[i]));
            }
            for (int i = 0; i < raw.Length; i++) data[i] = (float)(raw[i] / peak * 0.8);
            return data;
        }
    }
}
