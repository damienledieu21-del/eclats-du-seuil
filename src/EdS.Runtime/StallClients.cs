using System;
using System.Collections.Generic;
using EdS.Data.Stalls;
using EdS.Domain.Space;

namespace EdS.Runtime
{
    /// <summary>
    /// Étals d'artisan (V3.24.6e) : un client d'une vente en personne, choisi comme un habitant (<see cref="VillageLife.ModelOf"/>,
    /// <see cref="VillageLife.CharacterOf"/>) : le modèle du kit des villageois, sinon le personnage du catalogue de son métier.
    /// </summary>
    public sealed class StallClient
    {
        internal StallClient(string id, VillagerTrade trade, int lane, int side)
        {
            Id = id;
            Trade = trade;
            Lane = lane;
            Side = side;
        }

        /// <summary>Identifiant d'affichage (« client/boulangerie/1234 ») : il décide de son aspect, toujours le même pour une vente.</summary>
        public string Id { get; }

        public VillagerTrade Trade { get; }

        /// <summary>Place devant la table : −1, 0 ou 1.</summary>
        public int Lane { get; }

        /// <summary>Côté d'où il vient (−1 ou 1) ; il repart de l'autre.</summary>
        public int Side { get; }

        /// <summary>Modèle du kit des villageois (<see cref="VillagerKit.Of"/>).</summary>
        public string Model => VillageLife.ModelOf(Trade, Id);

        /// <summary>Personnage du catalogue qui le remplace sans ce modèle.</summary>
        public string Character => VillageLife.CharacterOf(Trade, Id);

        /// <summary>Tenue de métier (ses gestes), comme un habitant (<see cref="VillagerKit.OutfitOf"/>).</summary>
        public HumanOutfit Outfit => HumanLooks.OutfitOf(StyleRules.CharacterOf(Id), StyleRules.CharacterOf(Character));

        /// <summary>Taille et allure, comme un habitant : un ancien est un peu plus petit et va doucement.</summary>
        public double Scale => Trade == VillagerTrade.Elder ? 0.96 : 1.0;

        public double Pace => Trade == VillagerTrade.Elder ? 0.75 : 1.0;
    }

    /// <summary>
    /// D'où viennent et où repartent les clients d'un étal, de chaque côté (repère de l'étal, m) : le plus loin que le décor laisse aller tout
    /// droit (<see cref="StallClients.Paths"/>).
    /// </summary>
    public readonly struct StallPaths
    {
        public StallPaths(double leftX, double leftZ, double rightX, double rightZ)
        {
            LeftX = leftX;
            LeftZ = leftZ;
            RightX = rightX;
            RightZ = rightZ;
        }

        public double LeftX { get; }
        public double LeftZ { get; }
        public double RightX { get; }
        public double RightZ { get; }

        /// <summary>Le bout du chemin du côté <paramref name="side"/> (−1 ou 1).</summary>
        public (double X, double Z) Of(int side) => side < 0 ? (LeftX, LeftZ) : (RightX, RightZ);
    }

    /// <summary>Où est un client, dans le repère de l'étal (z vers la place) ; lacet en degrés dans ce repère.</summary>
    public readonly struct StallClientPose
    {
        public StallClientPose(double x, double z, double yaw, bool moving, bool shown)
        {
            X = x;
            Z = z;
            Yaw = yaw;
            Moving = moving;
            Shown = shown;
        }

        public double X { get; }
        public double Z { get; }
        public double Yaw { get; }
        public bool Moving { get; }
        public bool Shown { get; }
    }

    /// <summary>
    /// Étals d'artisan : la visite d'un client après une vente en personne. Il arrive de la place à pied, s'arrête devant la table, tourné vers
    /// elle, puis repart de l'autre côté. Pur et déterministe (échoppe et tick de la vente) ; affichage seulement : la vente est déjà faite, le
    /// moteur ne le connaît pas et il n'arrête personne.
    /// </summary>
    public static class StallClients
    {
        /// <summary>Allure (m/s), celle des habitants, et secondes d'arrêt devant la table.</summary>
        public const double Speed = 1.1, StaySeconds = 5;

        /// <summary>Place devant la table (devant la pancarte, à 1,02 m), écart entre deux clients, distance (m) gardée des obstacles et des autres étals.</summary>
        public const double StandZ = 1.45, LaneWidth = 0.75, Clearance = 0.6;

        /// <summary>Longueurs de chemin essayées (m, la plus longue d'abord) et leurs angles (degrés depuis l'axe de l'étal).</summary>
        private static readonly double[] Lengths = { 9, 7.5, 6, 5, 4, 3, 2 }, Angles = { 45, 60, 30, 72, 82 };

        /// <summary>
        /// Les deux chemins de l'étal <paramref name="stall"/> : tout droit, le plus long qui ne passe ni dans un obstacle ni dans un autre étal, pour
        /// les trois places devant la table (à défaut, deux pas de côté).
        /// </summary>
        public static StallPaths Paths(ArtisanStall stall, IEnumerable<SpaceObstacle> obstacles, IEnumerable<ArtisanStall> stalls)
        {
            if (stall is null) throw new ArgumentNullException(nameof(stall));
            if (obstacles is null) throw new ArgumentNullException(nameof(obstacles));
            if (stalls is null) throw new ArgumentNullException(nameof(stalls));
            double ax = stall.At.X.Raw / 10000.0, az = stall.At.Z.Raw / 10000.0;
            var boxes = new List<(double X0, double Z0, double X1, double Z1)>();
            void Box(double x0, double z0, double x1, double z1)
            {
                if (StyleRules.RectDistance(ax, az, x0, z0, x1, z1) < Lengths[0] + 3) boxes.Add((x0, z0, x1, z1));
            }
            foreach (SpaceObstacle o in obstacles)
            {
                double x0 = double.MaxValue, z0 = double.MaxValue, x1 = double.MinValue, z1 = double.MinValue;
                foreach (GroundVector p in o.Points)
                {
                    double x = p.X.Raw / 10000.0, z = p.Z.Raw / 10000.0;
                    x0 = Math.Min(x0, x);
                    z0 = Math.Min(z0, z);
                    x1 = Math.Max(x1, x);
                    z1 = Math.Max(z1, z);
                }
                Box(x0, z0, x1, z1);
            }
            foreach (ArtisanStall s in stalls)
                if (s.Id != stall.Id && s.Zone == stall.Zone)
                {
                    double x = s.At.X.Raw / 10000.0, z = s.At.Z.Raw / 10000.0;
                    Box(x - 2, z - 2, x + 2, z + 2);
                }
            bool Free(double fromX, double fromZ)
            {
                for (int lane = -1; lane <= 1; lane++)
                    for (int i = 0; i <= 40; i++)
                    {
                        double t = i / 40.0;
                        (double x, double z) = World(stall, fromX + (lane * LaneWidth - fromX) * t, fromZ + (StandZ - fromZ) * t);
                        foreach ((double x0, double z0, double x1, double z1) in boxes)
                            if (StyleRules.RectDistance(x, z, x0, z0, x1, z1) < Clearance) return false;
                    }
                return true;
            }
            (double, double) Side(int side)
            {
                foreach (double length in Lengths)
                    foreach (double angle in Angles)
                    {
                        double x = side * length * Math.Sin(angle * Math.PI / 180), z = StandZ + length * Math.Cos(angle * Math.PI / 180);
                        if (Free(x, z)) return (x, z);
                    }
                return (side * 1.6, StandZ + 0.4);
            }
            (double lx, double lz) = Side(-1);
            (double rx, double rz) = Side(1);
            return new StallPaths(lx, lz, rx, rz);
        }

        /// <summary>Du repère de l'étal (x à droite du marchand, z vers la place) au monde.</summary>
        public static (double X, double Z) World(ArtisanStall stall, double x, double z)
        {
            if (stall is null) throw new ArgumentNullException(nameof(stall));
            double fx = stall.Facing.X.Raw / 10000.0, fz = stall.Facing.Z.Raw / 10000.0;
            return (stall.At.X.Raw / 10000.0 + x * fz + z * fx, stall.At.Z.Raw / 10000.0 - x * fx + z * fz);
        }

        /// <summary>Ce que regarde sa tête, au milieu des pièces en vente (repère de l'étal).</summary>
        public const double WatchY = 0.98, WatchZ = 0.1;

        private static readonly VillagerTrade[] Trades =
            { VillagerTrade.Laborer, VillagerTrade.Farmer, VillagerTrade.Washer, VillagerTrade.Elder, VillagerTrade.Laborer, VillagerTrade.Merchant, VillagerTrade.Farmer };

        /// <summary>Le client de la vente faite à l'échoppe <paramref name="stall"/> au tick <paramref name="tick"/> du monde.</summary>
        public static StallClient Of(string stall, long tick)
        {
            string id = "client/" + (stall ?? string.Empty) + "/" + tick.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return new StallClient(id, Trades[StyleRules.Variant(id + "/metier", Trades.Length)], StyleRules.Variant(id + "/place", 3) - 1,
                StyleRules.Variant(id + "/cote", 2) == 0 ? -1 : 1);
        }

        /// <summary>
        /// Le même client, à une place libre devant la table : la sienne, sinon la suivante qui n'est pas dans <paramref name="taken"/> (deux
        /// ventes rapprochées ne mettent pas deux clients l'un dans l'autre) ; la sienne si toutes sont prises.
        /// </summary>
        public static StallClient Seat(StallClient client, ICollection<int> taken)
        {
            if (client is null) throw new ArgumentNullException(nameof(client));
            if (taken is null) throw new ArgumentNullException(nameof(taken));
            for (int i = 0; i < 3; i++)
            {
                int lane = (client.Lane + 1 + i) % 3 - 1;
                if (!taken.Contains(lane)) return new StallClient(client.Id, client.Trade, lane, client.Side);
            }
            return client;
        }

        /// <summary>Durée (s) de la marche d'un client jusqu'à la table, puis de la table au bout de l'autre chemin.</summary>
        public static (double In, double Out) Walks(StallClient client, StallPaths paths)
        {
            if (client is null) throw new ArgumentNullException(nameof(client));
            double x = client.Lane * LaneWidth, speed = Speed * client.Pace;
            (double ix, double iz) = paths.Of(client.Side);
            (double ox, double oz) = paths.Of(-client.Side);
            return (Distance(ix, iz, x, StandZ) / speed, Distance(x, StandZ, ox, oz) / speed);
        }

        /// <summary>Durée (s) de toute la visite.</summary>
        public static double Duration(StallClient client, StallPaths paths)
        {
            (double walkIn, double walkOut) = Walks(client, paths);
            return walkIn + StaySeconds + walkOut;
        }

        /// <summary>Où est <paramref name="client"/> <paramref name="seconds"/> secondes après la vente ; pas montré avant ni après sa visite.</summary>
        public static StallClientPose At(StallClient client, StallPaths paths, double seconds)
        {
            (double walkIn, double walkOut) = Walks(client, paths);
            double x = client.Lane * LaneWidth;
            (double ix, double iz) = paths.Of(client.Side);
            (double ox, double oz) = paths.Of(-client.Side);
            if (!(seconds >= 0) || seconds >= walkIn + StaySeconds + walkOut) return new StallClientPose(ix, iz, 180, false, false);
            if (seconds < walkIn) return Walk(ix, iz, x, StandZ, seconds / walkIn);
            if (seconds < walkIn + StaySeconds) return new StallClientPose(x, StandZ, 180, false, true);   // tourné vers la table
            return Walk(x, StandZ, ox, oz, (seconds - walkIn - StaySeconds) / walkOut);
        }

        private static StallClientPose Walk(double x0, double z0, double x1, double z1, double t) =>
            new StallClientPose(x0 + (x1 - x0) * t, z0 + (z1 - z0) * t, StyleRules.FaceYaw(x0, z0, x1, z1), true, true);

        private static double Distance(double x0, double z0, double x1, double z1) => Math.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0));

        /// <summary>
        /// Clients montrés en même temps au plus, tous étals confondus : 3 sur PC, 2 sur PC modeste, 1 sur téléphone. Ils comptent dans le plafond
        /// des habitants (<see cref="VillageLife.Cap"/>) : pas plus de corps à l'écran qu'avant, à la seconde près où ce plafond se relit.
        /// </summary>
        public static int Cap(DeviceTier tier) => tier == DeviceTier.Phone ? 1 : tier == DeviceTier.Modest ? 2 : 3;

        /// <summary>Habitants permis quand <paramref name="clients"/> clients ont un corps.</summary>
        public static int ResidentsLeft(DeviceTier tier, bool light, int clients) => Math.Max(0, VillageLife.Cap(tier, light) - Math.Max(0, clients));
    }
}
