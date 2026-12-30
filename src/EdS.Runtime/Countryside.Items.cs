using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>V3.29.2 : ce que la campagne pose dans un carreau du monde.</summary>
    public sealed partial class Countryside
    {
        /// <summary>
        /// Longueur (m) d'un tronçon de haie, de muret ; largeur (m) d'une trouée, au moins (la barrière du champ) : une tous les 30 à 38 m.
        /// </summary>
        public const double HedgePiece = 2, WallPiece = 4, GateWidth = 4;

        /// <summary>
        /// Tout ce que porte le carreau (<paramref name="column"/>, <paramref name="row"/>) de la région, sans les nappes de forêt (<see cref="Forest"/>) : chaque chose
        /// dans un seul carreau (celui de sa place), dans un ordre fixe.
        /// </summary>
        public List<CountryItem> Cell(int column, int row)
        {
            (double x0, double z0, double x1, double z1) = CellBox(column, row);
            var items = new List<CountryItem>();
            Edges(items, x0, z0, x1, z1);
            Roadsides(items, x0, z0, x1, z1);
            Groves(items, x0, z0, x1, z1);
            Lone(items, x0, z0, x1, z1);
            Banks(items, x0, z0, x1, z1);
            Low(items, x0, z0, x1, z1);
            Stacks(items, x0, z0, x1, z1);
            return items;
        }

        /// <summary>
        /// Les arbres des nappes de forêt et des bois du carreau, ceux que les cases posaient en cônes (<see cref="CellDecor"/>, mêmes places) : hors de la fenêtre
        /// <paramref name="hole"/>, et sans ceux que la vue de la zone dessine elle-même (<see cref="CellDecor.ZoneOwns"/>). Vide loin de toute forêt.
        /// </summary>
        public List<CountryItem> Forest(int column, int row, (double MinX, double MinZ, double MaxX, double MaxZ)? hole = null, double zoneForest = -1)
        {
            var items = new List<CountryItem>();
            if (!HasForest(column, row)) return items;
            foreach (CellTree t in CellDecor.For(_map, _grid, new EdS.Data.Zones.RegionCell(column, row), hole).Trees)
                if (!CellDecor.ZoneOwns(t.X, t.Z, hole, zoneForest)) items.Add(ForestTree(t));
            return items;
        }

        /// <summary>Le carreau touche-t-il une forêt ou un bois ?</summary>
        public bool HasForest(int column, int row)
        {
            (double x0, double z0, double x1, double z1) = CellBox(column, row);
            foreach (var f in _forests)
                if (f.X0 < x1 && f.X1 > x0 && f.Z0 < z1 && f.Z1 > z0) return true;
            foreach (var f in _woods)
                if (f.X0 < x1 && f.X1 > x0 && f.Z0 < z1 && f.Z1 > z0) return true;
            return false;
        }

        /// <summary>Colonnes et rangées de carreaux ; coin (m) de la région.</summary>
        public int Columns => _grid.Columns;
        public int Rows => _grid.Rows;
        public double OriginX => _grid.OriginX;
        public double OriginZ => _grid.OriginZ;

        private (double X0, double Z0, double X1, double Z1) CellBox(int column, int row)
        {
            if (column < 0 || column >= _grid.Columns) throw new ArgumentOutOfRangeException(nameof(column));
            if (row < 0 || row >= _grid.Rows) throw new ArgumentOutOfRangeException(nameof(row));
            double x0 = _grid.OriginX + column * (double)CellMeters, z0 = _grid.OriginZ + row * (double)CellMeters;
            return (x0, z0, x0 + CellMeters, z0 + CellMeters);
        }

        private static bool Owns(double x, double z, double x0, double z0, double x1, double z1) => x >= x0 && x < x1 && z >= z0 && z < z1;

        private static CountryItem ForestTree(CellTree t)
        {
            uint seed = Hash((long)Math.Round(t.X * 10), (long)Math.Round(t.Z * 10), 41);
            uint roll = seed % 100u;
            CountrySpecies species = t.Wolves ? (roll < 44 ? CountrySpecies.Spruce : roll < 68 ? CountrySpecies.Pine : roll < 88 ? CountrySpecies.Beech : CountrySpecies.Oak)
                : roll < 40 ? CountrySpecies.Beech : roll < 74 ? CountrySpecies.Oak : roll < 90 ? CountrySpecies.Birch : CountrySpecies.Pine;
            double tall = species == CountrySpecies.Spruce ? 11.5 : species == CountrySpecies.Pine ? 10.5 : 9.2;
            return new CountryItem(CountryKind.Tree, species, t.X, t.Z, (seed >> 8) % 628u / 100.0, tall * t.Scale, species == CountrySpecies.Spruce ? 4.8 * t.Scale : 6.6 * t.Scale, seed, true);
        }

        private CountryItem Tree(CountrySpecies species, double x, double z, uint seed, double size)
        {
            double r = ((seed >> 5) % 1000u) / 1000.0, height, width;
            switch (species)
            {
                case CountrySpecies.Birch: (height, width) = (9.0 + 3.0 * r, 0.52); break;
                case CountrySpecies.Willow: (height, width) = (6.5 + 2.5 * r, 1.05); break;
                case CountrySpecies.Alder: (height, width) = (7.5 + 3.0 * r, 0.62); break;
                case CountrySpecies.Pine: (height, width) = (8.0 + 4.0 * r, 0.66); break;
                case CountrySpecies.Spruce: (height, width) = (9.0 + 5.0 * r, 0.42); break;
                case CountrySpecies.Hawthorn: (height, width) = (3.6 + 1.4 * r, 1.0); break;
                case CountrySpecies.Dead: (height, width) = (5.0 + 3.0 * r, 0.7); break;
                case CountrySpecies.Beech: (height, width) = (9.5 + 4.0 * r, 0.78); break;
                default: (height, width) = (8.5 + 4.0 * r, 0.98); break;
            }
            height *= size;
            return new CountryItem(CountryKind.Tree, species, x, z, (seed >> 16) % 628u / 100.0, height, height * width, seed);
        }

        private CountrySpecies Species(CountryCharacter land, uint seed)
        {
            double r = (seed % 1000u) / 1000.0, q = ((seed >> 10) % 1000u) / 1000.0;
            if (q < land.Grey) return r < 0.8 ? CountrySpecies.Dead : CountrySpecies.Pine;
            if (q < land.Pine) return r < 0.62 ? CountrySpecies.Pine : r < 0.8 ? CountrySpecies.Spruce : CountrySpecies.Birch;
            return r < 0.42 ? CountrySpecies.Oak : r < 0.74 ? CountrySpecies.Beech : r < 0.90 ? CountrySpecies.Birch : CountrySpecies.Hawthorn;
        }

        private void AddTree(List<CountryItem> items, CountrySpecies species, double x, double z, uint seed, double size, double x0, double z0, double x1, double z1)
        {
            if (!Owns(x, z, x0, z0, x1, z1) || !Free(x, z, 1.4, TreeRoadGap)) return;
            items.Add(Tree(species, x, z, seed, size));
        }

        // --- Limites des parcelles : haies, murets, arbres de haie ---------------------------------------------------------------------------------

        private void Edges(List<CountryItem> items, double x0, double z0, double x1, double z1)
        {
            // Les parcelles qui touchent le carreau : la boîte de ses coins dans leur repère, élargie de l'ondulation et du tirage des coins.
            double u0 = double.MaxValue, v0 = double.MaxValue, u1 = double.MinValue, v1 = double.MinValue;
            foreach ((double x, double z) in new[] { (x0, z0), (x1, z0), (x0, z1), (x1, z1) })
            {
                double u = x * Cos + z * Sin, v = z * Cos - x * Sin;
                u0 = Math.Min(u0, u);
                u1 = Math.Max(u1, u);
                v0 = Math.Min(v0, v);
                v1 = Math.Max(v1, v);
            }
            long i0 = (long)Math.Floor((u0 - Wave) / ParcelLong) - 1, i1 = (long)Math.Ceiling((u1 + Wave) / ParcelLong) + 1;
            long j0 = (long)Math.Floor((v0 - Wave) / ParcelWide) - 1, j1 = (long)Math.Ceiling((v1 + Wave) / ParcelWide) + 1;
            for (long j = j0; j <= j1; j++)
                for (long i = i0; i <= i1; i++)
                {
                    Edge(items, i, j, true, x0, z0, x1, z1);
                    Edge(items, i, j, false, x0, z0, x1, z1);
                }
        }

        private void Edge(List<CountryItem> items, long i, long j, bool along, double x0, double z0, double x1, double z1)
        {
            var a = Corner(i, j);
            var b = along ? Corner(i + 1, j) : Corner(i, j + 1);
            uint salt = along ? 101u : 103u;
            double length = Math.Sqrt((b.U - a.U) * (b.U - a.U) + (b.V - a.V) * (b.V - a.V));
            (double mx, double mz) = ToWorld((a.U + b.U) / 2, (a.V + b.V) / 2);
            double far = length / 2 + Wave;
            if (mx < x0 - far || mx > x1 + far || mz < z0 - far || mz > z1 + far || Wooded(mx, mz)) return;
            CountryCharacter land = CharacterAt(mx, mz);
            double roll = Part(i, j, salt);
            bool hedge = roll < land.Hedge, wall = !hedge && roll < land.Hedge + land.Wall;
            // Un bord nu garde parfois ses arbres : un vieux rang de haie.
            bool row = !hedge && !wall && roll < land.Hedge + land.Wall + 0.16 * (1 - land.Heath);
            if (!hedge && !wall && !row) return;
            Line(items, a.U, a.V, b.U, b.V, length, hedge, wall, land, Hash(i, j, salt + 6), x0, z0, x1, z1, true);
        }

        /// <summary>Une haie, un muret ou un rang d'arbres d'un point à l'autre : tronçons, trouées, arbres.</summary>
        private void Line(List<CountryItem> items, double ax, double az, double bx, double bz, double length, bool hedge, bool wall, CountryCharacter land, uint seed,
            double x0, double z0, double x1, double z1, bool parcels)
        {
            double piece = wall ? WallPiece : HedgePiece;
            int n = Math.Max(1, (int)(length / piece));
            // Une trouée d'au moins GateWidth m tous les 30 à 38 m : on passe toujours.
            double every = 30 + 8 * ((seed >> 4) % 100u) / 100.0, first = every * (0.35 + 0.4 * ((seed >> 20) % 100u) / 100.0);
            double height = wall ? 0.62 + 0.24 * ((seed >> 12) % 100u) / 100.0 : 1.25 + 0.55 * ((seed >> 12) % 100u) / 100.0;
            (double px, double pz) = parcels ? ToWorld(ax, az) : (ax, az);
            for (int k = 0; k < n; k++)
            {
                double u = (k + 1.0) / n, along = (k + 0.5) / n * length;
                (double nx, double nz) = parcels ? ToWorld(ax + (bx - ax) * u, az + (bz - az) * u) : (ax + (bx - ax) * u, az + (bz - az) * u);
                double x = (px + nx) / 2, z = (pz + nz) / 2, yaw = Math.Atan2(nz - pz, nx - px);
                px = nx;
                pz = nz;
                if (!Owns(x, z, x0 - 3, z0 - 3, x1 + 3, z1 + 3)) continue;
                uint h = Hash(k, (long)seed, 7);
                bool open = Math.Abs((along - first + 10 * every) % every - every / 2) > (every - GateWidth - piece) / 2;
                // Arbres de haie : un tous les 12 à 20 m, un peu décalés.
                if ((hedge || !wall) && !open && h % (hedge ? 8u : 5u) == 0)
                {
                    double off = ((h >> 9) % 100u) / 100.0 - 0.5;
                    CountrySpecies species = Species(land, h >> 3);
                    AddTree(items, species, x - Math.Sin(yaw) * off, z + Math.Cos(yaw) * off, h, 0.62 + 0.3 * ((h >> 20) % 100u) / 100.0, x0, z0, x1, z1);
                }
                if (open || !hedge && !wall || !Owns(x, z, x0, z0, x1, z1)) continue;
                // Trous : la haie s'éclaircit par places, le muret s'écroule.
                double thin = Noise(x / 17, z / 17, 211);
                if (hedge ? thin < 0.22 : thin < 0.30) continue;
                if (!Free(x, z, wall ? 0.8 : 1.0, RoadGap)) continue;
                double rise = 0.8 + 0.4 * Noise(x / 7, z / 7, 213);
                if (hedge) items.Add(new CountryItem(CountryKind.Hedge, CountrySpecies.Hawthorn, x, z, yaw, Math.Min(HedgeMost, height * rise), 1.3, h));
                else items.Add(new CountryItem(CountryKind.Wall, CountrySpecies.Hawthorn, x, z, yaw, Math.Min(WallMost, height * rise * (thin < 0.38 ? 0.55 : 1)), 0.6, h));
            }
        }

        // --- Bords des chemins -----------------------------------------------------------------------------------------------------------------------

        /// <summary>De longs bouts de haie, de muret ou de rangs d'arbres suivent les chemins, à bonne distance, d'un côté ou de l'autre.</summary>
        private void Roadsides(List<CountryItem> items, double x0, double z0, double x1, double z1)
        {
            const double Stretch = 46;
            for (int s = 0; s < _segments.Count; s++)
            {
                var g = _segments[s];
                if (Math.Max(g.X0, g.X1) < x0 - 12 || Math.Min(g.X0, g.X1) > x1 + 12 || Math.Max(g.Z0, g.Z1) < z0 - 12 || Math.Min(g.Z0, g.Z1) > z1 + 12) continue;
                double dx = g.X1 - g.X0, dz = g.Z1 - g.Z0, length = Math.Sqrt(dx * dx + dz * dz);
                if (length < Stretch) continue;
                dx /= length;
                dz /= length;
                int n = (int)(length / Stretch);
                for (int side = -1; side <= 1; side += 2)
                    for (int k = 0; k < n; k++)
                    {
                        double from = (k + 0.04) * length / n, to = (k + 0.96) * length / n, off = side * (g.Half + RoadGap + 1.9);
                        double ax = g.X0 + dx * from - dz * off, az = g.Z0 + dz * from + dx * off, bx = g.X0 + dx * to - dz * off, bz = g.Z0 + dz * to + dx * off;
                        if (Math.Max(ax, bx) < x0 - 4 || Math.Min(ax, bx) > x1 + 4 || Math.Max(az, bz) < z0 - 4 || Math.Min(az, bz) > z1 + 4) continue;
                        CountryCharacter land = CharacterAt((ax + bx) / 2, (az + bz) / 2);
                        double roll = Part((long)Math.Round(ax * 4), (long)Math.Round(az * 4), 131);
                        bool hedge = roll < land.Hedge * 0.62, wall = !hedge && roll < land.Hedge * 0.62 + land.Wall * 0.7, row = !hedge && !wall && roll > 0.90 && land.Grey < 0.5;
                        if (!hedge && !wall && !row) continue;
                        Line(items, ax, az, bx, bz, to - from, hedge, wall, land, Hash((long)Math.Round(ax * 4), (long)Math.Round(az * 4), 133), x0, z0, x1, z1, false);
                    }
            }
        }

        // --- Bosquets, arbres isolés -------------------------------------------------------------------------------------------------------------------

        private const double GroveGrid = 132, LoneGrid = 56;

        /// <summary>Le bosquet de la maille, s'il y en a un : milieu et rayon (m). Plus probable dans un creux ou sur une crête que sur une pente unie.</summary>
        public (double X, double Z, double Radius)? GroveOf(long i, long j)
        {
            uint h = Hash(i, j, 151);
            double x = (i + 0.2 + 0.6 * ((h >> 3) % 1000u) / 1000.0) * GroveGrid, z = (j + 0.2 + 0.6 * ((h >> 13) % 1000u) / 1000.0) * GroveGrid;
            if (x < _map.MinX || x > _map.MaxX || z < _map.MinZ || z > _map.MaxZ) return null;
            CountryCharacter land = CharacterAt(x, z);
            if (Wooded(x, z)) return null;
            double bend = _bend[Land(x, z)];
            double chance = land.Grove * (0.8 + 0.7 * GroundRelief.Smooth(Math.Abs(bend) / 2.2));
            if (Part(i, j, 153) >= chance) return null;
            return (x, z, 9 + 17 * Part(i, j, 157));
        }

        private void Groves(List<CountryItem> items, double x0, double z0, double x1, double z1)
        {
            const double Step = 5.6;
            for (long j = (long)Math.Floor((z0 - 40) / GroveGrid); j <= (long)Math.Floor((z1 + 40) / GroveGrid); j++)
                for (long i = (long)Math.Floor((x0 - 40) / GroveGrid); i <= (long)Math.Floor((x1 + 40) / GroveGrid); i++)
                {
                    if (!(GroveOf(i, j) is (double gx, double gz, double radius))) continue;
                    if (gx + radius < x0 || gx - radius > x1 || gz + radius < z0 || gz - radius > z1) continue;
                    CountryCharacter land = CharacterAt(gx, gz);
                    // Un bosquet a deux essences : on le reconnaît de loin.
                    uint g = Hash(i, j, 159);
                    CountrySpecies first = Species(land, g), second = Species(land, g >> 4);
                    if (first == CountrySpecies.Hawthorn) first = CountrySpecies.Oak;
                    for (long r = (long)Math.Floor((gz - radius) / Step); r <= (long)Math.Ceiling((gz + radius) / Step); r++)
                        for (long c = (long)Math.Floor((gx - radius) / Step); c <= (long)Math.Ceiling((gx + radius) / Step); c++)
                        {
                            uint h = Hash(c, r, 161);
                            double x = (c + 0.1 + 0.8 * ((h >> 3) % 1000u) / 1000.0) * Step, z = (r + 0.1 + 0.8 * ((h >> 13) % 1000u) / 1000.0) * Step;
                            double d = Math.Sqrt((x - gx) * (x - gx) + (z - gz) * (z - gz)) / (radius * (0.78 + 0.44 * Noise(x / 13, z / 13, 163)));
                            if (d > 1.12) continue;
                            if (d > 0.9)
                            {
                                // La lisière : aubépines et ronces.
                                if (h % 3u != 0 && Owns(x, z, x0, z0, x1, z1) && Free(x, z, 1.0, RoadGap + 0.4)) items.Add(Shrub(CountrySpecies.Hawthorn, x, z, h));
                                continue;
                            }
                            AddTree(items, h % 10u < 7u ? first : second, x, z, h, 0.72 + 0.34 * (1 - d) + 0.1 * ((h >> 22) % 10u) / 10.0, x0, z0, x1, z1);
                        }
                }
        }

        private static CountryItem Shrub(CountrySpecies species, double x, double z, uint seed)
        {
            double r = ((seed >> 7) % 1000u) / 1000.0, height = species == CountrySpecies.Broom ? 0.9 + 0.7 * r : 1.0 + 1.1 * r;
            return new CountryItem(CountryKind.Bush, species, x, z, (seed >> 17) % 628u / 100.0, height, height * (1.2 + 0.4 * r), seed);
        }

        private void Lone(List<CountryItem> items, double x0, double z0, double x1, double z1)
        {
            for (long j = (long)Math.Floor(z0 / LoneGrid) - 1; j <= (long)Math.Floor(z1 / LoneGrid) + 1; j++)
                for (long i = (long)Math.Floor(x0 / LoneGrid) - 1; i <= (long)Math.Floor(x1 / LoneGrid) + 1; i++)
                {
                    uint h = Hash(i, j, 171);
                    double x = (i + (h % 1000u) / 1000.0) * LoneGrid, z = (j + ((h >> 10) % 1000u) / 1000.0) * LoneGrid;
                    if (!Owns(x, z, x0, z0, x1, z1)) continue;
                    CountryCharacter land = CharacterAt(x, z);
                    if (Part(i, j, 173) >= land.Lone * 0.62 || Wooded(x, z)) continue;
                    AddTree(items, Species(land, Hash(i, j, 175)), x, z, h, 0.95 + 0.25 * Part(i, j, 177), x0, z0, x1, z1);
                }
        }

        // --- Rives -----------------------------------------------------------------------------------------------------------------------------------

        /// <summary>Saules, aulnes, buissons et roseaux au bord de l'eau, par paquets : entre eux, la vue reste ouverte.</summary>
        private void Banks(List<CountryItem> items, double x0, double z0, double x1, double z1)
        {
            if (_relief.IsFlat) return;
            const double Step = 5.2;
            // Un carreau loin de toute eau ne compte rien.
            if (_water[Land((x0 + x1) / 2, (z0 + z1) / 2)] > CellMeters * 0.75 + 14 + LandMeters) return;
            for (long r = (long)Math.Floor(z0 / Step); r <= (long)Math.Floor(z1 / Step); r++)
                for (long c = (long)Math.Floor(x0 / Step); c <= (long)Math.Floor(x1 / Step); c++)
                {
                    uint h = Hash(c, r, 181);
                    double x = (c + 0.1 + 0.8 * ((h >> 3) % 1000u) / 1000.0) * Step, z = (r + 0.1 + 0.8 * ((h >> 13) % 1000u) / 1000.0) * Step;
                    if (!Owns(x, z, x0, z0, x1, z1)) continue;
                    if (_water[Land(x, z)] > 13 + LandMeters) continue;
                    double water = _relief.Water(x, z);
                    if (water < WaterGap || water > 13 || Wooded(x, z)) continue;
                    CountryCharacter land = CharacterAt(x, z);
                    if (Noise(x / 34, z / 34, 183) > 0.30 + 0.42 * land.Bank) continue;
                    double roll = (h % 100u) / 100.0;
                    if (water < 5.5 && roll < 0.42)
                    {
                        if (Free(x, z, 0.4, RoadGap + 2, true)) items.Add(new CountryItem(CountryKind.Heath, CountrySpecies.Reed, x, z, (h >> 17) % 628u / 100.0, 0.9 + 0.5 * roll, 1.3, h));
                    }
                    else if (roll < 0.62)
                    {
                        if (Free(x, z, 1.0, RoadGap + 2)) items.Add(Shrub(CountrySpecies.Willow, x, z, h));
                    }
                    else if (roll < 0.76 && water > 4)
                    {
                        if (Free(x, z, 1.4, TreeRoadGap + 3)) items.Add(Tree(land.Grey > 0.5 ? CountrySpecies.Dead : roll < 0.70 ? CountrySpecies.Willow : CountrySpecies.Alder, x, z, h, 0.8 + 0.25 * ((h >> 22) % 10u) / 10.0));
                    }
                }
        }

        // --- Buissons, landes, rochers --------------------------------------------------------------------------------------------------------------------

        private void Low(List<CountryItem> items, double x0, double z0, double x1, double z1)
        {
            const double Step = 6.4;
            for (long r = (long)Math.Floor(z0 / Step); r <= (long)Math.Floor(z1 / Step); r++)
                for (long c = (long)Math.Floor(x0 / Step); c <= (long)Math.Floor(x1 / Step); c++)
                {
                    uint h = Hash(c, r, 191);
                    double x = (c + 0.05 + 0.9 * ((h >> 3) % 1000u) / 1000.0) * Step, z = (r + 0.05 + 0.9 * ((h >> 13) % 1000u) / 1000.0) * Step;
                    if (!Owns(x, z, x0, z0, x1, z1)) continue;
                    CountryCharacter land = CharacterAt(x, z);
                    double roll = Part(c, r, 193);
                    // Rochers et pierraille : par affleurements, sur les pentes raides surtout.
                    double slope = _slope[Land(x, z)], stone = Noise(x / 46, z / 46, 195), steep = GroundRelief.Smooth((slope - 0.16) / 0.3);
                    double rocks = Math.Max(land.Rock * 0.8, steep) * GroundRelief.Smooth((stone - 0.52 + 0.24 * steep) / 0.16);
                    if (roll < rocks * 0.62)
                    {
                        if (!Free(x, z, 0.8, RoadGap, true)) continue;
                        double size = Math.Min(RockMost, 0.26 + 0.5 * Part(c, r, 197) * (0.6 + 0.4 * rocks));
                        items.Add(roll < rocks * 0.2 ? new CountryItem(CountryKind.Scree, CountrySpecies.Dead, x, z, (h >> 17) % 628u / 100.0, 0.16, 3.2, h)
                            : new CountryItem(CountryKind.Rock, CountrySpecies.Dead, x, z, (h >> 17) % 628u / 100.0, size, size * (2.0 + 1.1 * Part(c, r, 199)), h));
                        continue;
                    }
                    if (Wooded(x, z)) continue;
                    // Lande : bruyère et genêts, par grandes nappes.
                    double moor = land.Heath * GroundRelief.Smooth((Noise(x / 58, z / 58, 201) - 0.36) / 0.2);
                    if (roll < 0.74 * moor + rocks * 0.62)
                    {
                        bool broom = land.Grey < 0.5 && Noise(x / 31, z / 31, 203) > 0.62;
                        if (!(broom ? Free(x, z, 1.0, RoadGap + 0.6) : Free(x, z, 0.6, RoadGap - 1, true))) continue;
                        items.Add(broom ? Shrub(CountrySpecies.Broom, x, z, h) : new CountryItem(CountryKind.Heath, CountrySpecies.Heather, x, z, (h >> 17) % 628u / 100.0, 0.40 + 0.20 * Part(c, r, 205), 2.6 + 1.2 * Part(c, r, 209), h));
                        continue;
                    }
                    // Buissons épars, plus serrés par places.
                    if (roll > 1 - land.Bush * 0.16 * GroundRelief.Smooth((Noise(x / 40, z / 40, 207) - 0.3) / 0.3) && Free(x, z, 1.1, RoadGap + 0.6))
                        items.Add(Shrub(land.Grey > 0.5 ? CountrySpecies.Heather : land.Heath > 0.3 && (h & 1) == 0 ? CountrySpecies.Broom : CountrySpecies.Hawthorn, x, z, h));
                }
        }

        // --- Meules ------------------------------------------------------------------------------------------------------------------------------------

        /// <summary>Les meules d'un pré fauché, en rangs, loin de ses bords et des chemins.</summary>
        private void Stacks(List<CountryItem> items, double x0, double z0, double x1, double z1)
        {
            const double Step = 19;
            for (long r = (long)Math.Floor(z0 / Step) - 1; r <= (long)Math.Floor(z1 / Step) + 1; r++)
                for (long c = (long)Math.Floor(x0 / Step) - 1; c <= (long)Math.Floor(x1 / Step) + 1; c++)
                {
                    uint h = Hash(c, r, 221);
                    if (h % 3u == 0) continue;
                    double x = (c + 0.4 + 0.2 * ((h >> 3) % 100u) / 100.0) * Step, z = (r + 0.4 + 0.2 * ((h >> 11) % 100u) / 100.0) * Step;
                    if (!Owns(x, z, x0, z0, x1, z1)) continue;
                    (long i, long j, double edge) = ParcelAt(x, z);
                    if (edge < 8 || CropOf(i, j) != CountryCrop.Hay || !Free(x, z, 1.5, 7)) continue;
                    double size = 1.5 + 0.5 * ((h >> 19) % 100u) / 100.0;
                    items.Add(new CountryItem(CountryKind.Hay, CountrySpecies.Reed, x, z, (h >> 17) % 628u / 100.0, size, size * 1.35, h));
                }
        }
    }
}
