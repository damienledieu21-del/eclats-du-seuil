using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>V3.29.2 : réglages de la campagne selon la machine (<see cref="CountryStream"/>).</summary>
    public sealed class CountryProfile
    {
        /// <summary>Le shader de la campagne, et le matériau qui l'emporte dans le jeu construit.</summary>
        public const string ShaderName = "EdS/Campagne", MaterialName = "EdsCampagne";

        /// <summary>Carreaux par côté d'un bloc lointain (2 : 256 m).</summary>
        public const int FarCells = 2;

        private CountryProfile(double relay, double far, double detail, double shadows)
        {
            Relay = relay;
            Far = far;
            Detail = detail;
            Shadows = shadows;
        }

        /// <summary>Distance (m) où les arbres de près laissent la place à ceux de loin.</summary>
        public double Relay { get; }

        /// <summary>Portée (m) des blocs lointains : au-delà de la fin de la brume du jour (620 m), rien n'y apparaît.</summary>
        public double Far { get; }

        /// <summary>Part des rameaux de près.</summary>
        public double Detail { get; }

        /// <summary>Les carreaux à moins de (m) portent des ombres ; 0 : aucun.</summary>
        public double Shadows { get; }

        /// <summary>Réglages d'une machine ; null sur téléphone (pas de campagne).</summary>
        public static CountryProfile? For(DeviceTier tier) => tier switch
        {
            DeviceTier.Phone => null,
            DeviceTier.Modest => new CountryProfile(105, 690, 0.8, 52),
            _ => new CountryProfile(140, 760, 1.0, 95),
        };
    }

    /// <summary>
    /// V3.29.2 : ce que la campagne garde chargé autour de la caméra, sans Unity : des carreaux de 128 m de près, des blocs de 256 m de loin. Les blocs lointains portent
    /// tout, partout ; de près, le shader les replie carte par carte au profit des carreaux (<c>CampagneTaille</c>). La distance du relais ne dépasse jamais le carreau
    /// proche qui manque encore : rien ne disparaît avant que son remplaçant soit là.
    /// </summary>
    public sealed class CountryStream
    {
        /// <summary>Un morceau : de près (un carreau) ou de loin (un bloc), à sa colonne et sa rangée.</summary>
        public readonly struct Piece : IEquatable<Piece>
        {
            public Piece(bool far, int column, int row)
            {
                Far = far;
                Column = column;
                Row = row;
            }

            public bool Far { get; }
            public int Column { get; }
            public int Row { get; }
            public bool Equals(Piece other) => Far == other.Far && Column == other.Column && Row == other.Row;
            public override bool Equals(object? obj) => obj is Piece p && Equals(p);
            public override int GetHashCode() => (Row * 4096 + Column) * 2 + (Far ? 1 : 0);
        }

        /// <summary>Marge (m) avant de rendre un morceau quitté : pas d'aller-retour au bord.</summary>
        public const double Keep = 48;

        private readonly double _x0, _z0;
        private readonly int _columns, _rows;
        private readonly HashSet<Piece> _built = new HashSet<Piece>();

        public CountryStream(double originX, double originZ, int columns, int rows, CountryProfile profile)
        {
            _x0 = originX;
            _z0 = originZ;
            _columns = columns;
            _rows = rows;
            Profile = profile ?? throw new ArgumentNullException(nameof(profile));
        }

        public CountryProfile Profile { get; }

        /// <summary>Morceaux montrés.</summary>
        public IReadOnlyCollection<Piece> Built => _built;

        /// <summary>Côté (m) d'un morceau.</summary>
        public static double Side(bool far) => Countryside.CellMeters * (far ? CountryProfile.FarCells : 1);

        /// <summary>Distance (m) de (<paramref name="x"/>, <paramref name="z"/>) au carré du morceau (0 dedans).</summary>
        public double Distance(Piece p, double x, double z)
        {
            double side = Side(p.Far), px = _x0 + p.Column * side, pz = _z0 + p.Row * side;
            double dx = Math.Max(0, Math.Max(px - x, x - px - side)), dz = Math.Max(0, Math.Max(pz - z, z - pz - side));
            return Math.Sqrt(dx * dx + dz * dz);
        }

        private double Reach(bool far) => far ? Profile.Far : Profile.Relay + 6;

        /// <summary>Le morceau le plus utile à construire autour de (<paramref name="x"/>, <paramref name="z"/>) ; null si tout est là. Sans allocation.</summary>
        public Piece? Next(double x, double z)
        {
            Piece? best = null;
            double least = double.MaxValue;
            for (int pass = 0; pass < 2; pass++)
            {
                bool far = pass == 1;
                double side = Side(far), reach = Reach(far);
                int columns = far ? (_columns + CountryProfile.FarCells - 1) / CountryProfile.FarCells : _columns, rows = far ? (_rows + CountryProfile.FarCells - 1) / CountryProfile.FarCells : _rows;
                int c0 = Math.Max(0, (int)Math.Floor((x - reach - _x0) / side)), c1 = Math.Min(columns - 1, (int)Math.Floor((x + reach - _x0) / side));
                int r0 = Math.Max(0, (int)Math.Floor((z - reach - _z0) / side)), r1 = Math.Min(rows - 1, (int)Math.Floor((z + reach - _z0) / side));
                for (int r = r0; r <= r1; r++)
                    for (int c = c0; c <= c1; c++)
                    {
                        var p = new Piece(far, c, r);
                        if (_built.Contains(p)) continue;
                        double d = Distance(p, x, z);
                        if (d > reach) continue;
                        // Les blocs lointains d'abord tant que le paysage est nu : un bloc couvre quatre carreaux, et vite.
                        double rank = far ? d * 0.5 : d + 40;
                        if (rank >= least) continue;
                        least = rank;
                        best = p;
                    }
            }
            return best;
        }

        public void Complete(Piece p) => _built.Add(p);

        public void Forget(Piece p) => _built.Remove(p);

        /// <summary>Un morceau que la caméra a laissé loin derrière, à rendre ; null : aucun.</summary>
        public Piece? Left(double x, double z)
        {
            foreach (Piece p in _built)
                if (Distance(p, x, z) > Reach(p.Far) + Keep) return p;
            return null;
        }

        /// <summary>Distance (m) jusqu'où le relais peut aller : celle de la machine, ou celle du carreau proche qui manque le plus près.</summary>
        public double RelayAt(double x, double z)
        {
            double relay = Profile.Relay, side = Side(false);
            int c0 = Math.Max(0, (int)Math.Floor((x - relay - _x0) / side)), c1 = Math.Min(_columns - 1, (int)Math.Floor((x + relay - _x0) / side));
            int r0 = Math.Max(0, (int)Math.Floor((z - relay - _z0) / side)), r1 = Math.Min(_rows - 1, (int)Math.Floor((z + relay - _z0) / side));
            for (int r = r0; r <= r1; r++)
                for (int c = c0; c <= c1; c++)
                {
                    var p = new Piece(false, c, r);
                    if (!_built.Contains(p)) relay = Math.Min(relay, Distance(p, x, z));
                }
            return relay;
        }
    }
}
