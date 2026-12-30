using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using EdS.Data.Zones;
using EdS.Domain.Space;

namespace EdS.Runtime
{
    /// <summary>V3.29.2 : ce que la rase campagne pose (<see cref="Countryside"/>).</summary>
    public enum CountryKind : byte
    {
        Tree,
        Bush,

        /// <summary>Deux mètres de haie vive.</summary>
        Hedge,

        /// <summary>Quatre mètres de muret de pierre sèche.</summary>
        Wall,

        /// <summary>Un rocher bas (au plus <see cref="Countryside.RockMost"/> m).</summary>
        Rock,

        /// <summary>Une plaque de pierraille.</summary>
        Scree,

        /// <summary>Une meule de foin.</summary>
        Hay,

        /// <summary>Une touffe de bruyère, de genêts ou de roseaux.</summary>
        Heath,
    }

    /// <summary>V3.29.2 : les essences de la campagne ; leur rang est celui des couleurs lues par « EdS/Campagne » (<see cref="CountryPalette"/>).</summary>
    public enum CountrySpecies : byte { Oak, Beech, Birch, Willow, Alder, Hawthorn, Pine, Spruce, Broom, Heather, Dead, Reed, Straw }

    /// <summary>V3.29.2 : une chose posée de la campagne : place, lacet (radians), hauteur, largeur et tirage (toujours les mêmes à la même place).</summary>
    public readonly struct CountryItem
    {
        public CountryItem(CountryKind kind, CountrySpecies species, double x, double z, double yaw, double height, double width, uint seed, bool forest = false)
        {
            Kind = kind;
            Species = species;
            X = x;
            Z = z;
            Yaw = yaw;
            Height = height;
            Width = width;
            Seed = seed;
            Forest = forest;
        }

        public CountryKind Kind { get; }
        public CountrySpecies Species { get; }
        public double X { get; }
        public double Z { get; }

        /// <summary>Haie et muret : le sens de leur longueur, (cos, sin) dans le plan (x, z).</summary>
        public double Yaw { get; }
        public double Height { get; }
        public double Width { get; }
        public uint Seed { get; }

        /// <summary>Arbre d'une nappe de forêt (<see cref="CellDecor"/>) : dessiné plus simplement.</summary>
        public bool Forest { get; }
    }

    /// <summary>V3.29.2 : ce qui se cultive dans une parcelle.</summary>
    public enum CountryCrop : byte { Meadow, Stubble, Fallow, Hay, Plough, Clover, Moor }

    /// <summary>
    /// V3.29.2 : le caractère d'un pays (parts de 0 à 1) : haies et murets le long des parcelles, bosquets, arbres isolés, buissons, lande, rochers, cultures, bords de
    /// l'eau, et la grisaille des terres du Seuil. Entre deux pays, tout se fond sur <see cref="Countryside.Blend"/> m.
    /// </summary>
    public readonly struct CountryCharacter
    {
        public CountryCharacter(double hedge, double wall, double grove, double lone, double bush, double heath, double rock, double farm, double bank, double grey = 0, double pine = 0)
        {
            Hedge = hedge;
            Wall = wall;
            Grove = grove;
            Lone = lone;
            Bush = bush;
            Heath = heath;
            Rock = rock;
            Farm = farm;
            Bank = bank;
            Grey = grey;
            Pine = pine;
        }

        public double Hedge { get; }
        public double Wall { get; }
        public double Grove { get; }
        public double Lone { get; }
        public double Bush { get; }
        public double Heath { get; }
        public double Rock { get; }
        public double Farm { get; }
        public double Bank { get; }
        public double Grey { get; }

        /// <summary>Part des pins et des épicéas parmi les arbres.</summary>
        public double Pine { get; }

        internal static CountryCharacter Mix(CountryCharacter a, CountryCharacter b, double t)
        {
            double L(double u, double v) => u + (v - u) * t;
            return new CountryCharacter(L(a.Hedge, b.Hedge), L(a.Wall, b.Wall), L(a.Grove, b.Grove), L(a.Lone, b.Lone), L(a.Bush, b.Bush), L(a.Heath, b.Heath), L(a.Rock, b.Rock),
                L(a.Farm, b.Farm), L(a.Bank, b.Bank), L(a.Grey, b.Grey), L(a.Pine, b.Pine));
        }
    }

    /// <summary>
    /// V3.29.2 (mission « collines » du 30 décembre 2026 : « les collines sont vides ») : la rase campagne des Vallons, un pays de bocage calculé sans fichier de
    /// données ni hasard : la même à chaque lancement et sur chaque machine. Un parcellaire irrégulier fixé au monde (<see cref="ParcelAt"/>) porte les haies, les murets
    /// et les cultures ; des grilles fixées au monde portent bosquets, arbres isolés, buissons, rochers, landes et rives ; chaque pays garde son caractère
    /// (<see cref="CharacterAt"/>). <b>Un décor sans collision</b>, comme les arbres des nappes de forêt : tout s'écarte largement des routes, des obstacles, des
    /// lieux bâtis, des créatures, des récoltes, des portes et des découvertes (<see cref="AdventureMap.KeepClear"/>) ; les murets sont bas et rompus, les haies
    /// ajourées et trouées, les rochers assez bas pour s'enjamber. Affichage seulement : ni le moteur, ni les PNJ, ni les sauvegardes ne le connaissent. Sans Unity ;
    /// peut servir sur un fil de calcul (rien n'y change une fois construit).
    /// </summary>
    public sealed partial class Countryside
    {
        /// <summary>Côté (m) d'un carreau de la campagne : celui des cases du sol.</summary>
        public const int CellMeters = RegionGrid.CellMeters;

        /// <summary>Hauteur (m) la plus grande d'un rocher, d'un muret : on les traverse, ils ne doivent pas ressembler à un mur.</summary>
        public const double RockMost = 0.7, WallMost = 0.95, HedgeMost = 2.1;

        /// <summary>
        /// Écarts gardés (m) : au bord d'une route (haie ou muret, arbre), à un obstacle, à un lieu bâti, à l'eau ; <see cref="AdventureMap.KeepClear"/> donne les siens.
        /// </summary>
        public const double RoadGap = 2.6, TreeRoadGap = 3.6, ObstacleGap = 3.5, BuiltGap = 7, WaterGap = 2.6;

        /// <summary>Fondu (m) d'un pays à l'autre.</summary>
        public const double Blend = 90;

        /// <summary>Parcelle moyenne (m) ; penchée d'autant (radians) sur les axes du monde ; ondulation (m) de ses bords, sur autant de mètres.</summary>
        private const double ParcelLong = 112, ParcelWide = 82, Turn = 0.31, Wave = 15, WaveLength = 230;

        private static readonly double Cos = Math.Cos(Turn), Sin = Math.Sin(Turn);

        /// <summary>Un lieu où la campagne ne pose rien : un mot de son identifiant.</summary>
        private static readonly string[] Built =
        {
            "village", "moulin", "ruines", "carriere_", "seuil", "forge", "bourg", "champs", "vergers", "hameau", "camp_", "tour", "ville", "marche", "eglise", "enceinte", "domaine", "vignes",
            "pressoir", "chai", "bergerie", "abbaye", "nef", "cloitre", "dortoir", "jardin", "cabane", "cercle", "arbre_millenaire", "taniere", "pont", "passerelle", "feu", "four",
            "carreau", "gradins", "cascade", "porte", "poste", "ile_", "col_des",
        };

        private static readonly CountryCharacter Plain = new CountryCharacter(0.58, 0.12, 0.52, 0.50, 0.36, 0.02, 0.08, 1.0, 0.55);

        /// <summary>Les pays : un mot de l'identifiant du lieu, et son caractère.</summary>
        private static readonly (string Word, CountryCharacter Character)[] Lands =
        {
            ("plaine_de_l_ouest", new CountryCharacter(0.74, 0.08, 0.50, 0.50, 0.36, 0, 0.05, 1.0, 0.6)),
            ("plaine_de_l_est", new CountryCharacter(0.46, 0.06, 0.48, 0.66, 0.26, 0, 0.05, 1.15, 0.5)),
            ("champs_du_sud", new CountryCharacter(0.54, 0.08, 0.42, 0.54, 0.24, 0, 0.04, 1.5, 0.6)),
            ("vergers_du_sud", new CountryCharacter(0.62, 0.05, 0.12, 0.30, 0.20, 0, 0.03, 1.3, 0.5)),
            ("rives_du_lac", new CountryCharacter(0.34, 0.03, 0.52, 0.42, 0.50, 0, 0.05, 0.7, 0.8)),
            ("vallee_de_la_riviere", new CountryCharacter(0.60, 0.14, 0.52, 0.46, 0.40, 0.03, 0.14, 0.9, 0.85)),
            ("route_du_fort", new CountryCharacter(0.16, 0.36, 0.52, 0.30, 0.42, 0.34, 0.40, 0.35, 0.5, 0, 0.55)),
            ("grande_carriere", new CountryCharacter(0.42, 0.32, 0.60, 0.58, 0.46, 0.22, 0.40, 0.8, 0.5, 0, 0.35)),
            ("epaulement_est", new CountryCharacter(0.12, 0.34, 0.44, 0.30, 0.40, 0.46, 0.50, 0.3, 0.5, 0, 0.6)),
            ("route_du_col", new CountryCharacter(0.02, 0.20, 0.30, 0.20, 0.36, 0.62, 0.66, 0.05, 0.4, 0, 0.85)),
            ("hautes_collines", new CountryCharacter(0.05, 0.46, 0.34, 0.30, 0.40, 0.72, 0.55, 0.12, 0.4, 0, 0.6)),
            ("coteaux_du_chateau", new CountryCharacter(0.52, 0.40, 0.36, 0.40, 0.30, 0.08, 0.16, 1.1, 0.5)),
            ("gorge_du_pont", new CountryCharacter(0.12, 0.16, 0.56, 0.36, 0.50, 0.24, 0.55, 0.2, 0.6, 0, 0.4)),
            ("abbaye_en_ruine", new CountryCharacter(0.20, 0.42, 0.40, 0.36, 0.40, 0.20, 0.26, 0.4, 0.5)),
            ("landes_du_seuil", new CountryCharacter(0, 0.14, 0.05, 0.16, 0.20, 0.72, 0.46, 0, 0.15, 1)),
            ("terres_corrompues", new CountryCharacter(0, 0.09, 0.03, 0.13, 0.14, 0.40, 0.42, 0, 0.1, 1)),
        };

        private readonly AdventureMap _map;
        private readonly GroundRelief _relief;
        private readonly RegionGrid _grid;
        private readonly List<(double X0, double Z0, double X1, double Z1)> _built = new List<(double, double, double, double)>();
        private readonly List<(double X0, double Z0, double X1, double Z1, CountryCharacter Character)> _lands = new List<(double, double, double, double, CountryCharacter)>();
        private readonly List<(double X0, double Z0, double X1, double Z1)> _forests = new List<(double, double, double, double)>();
        private readonly List<(double X, double Z, double Radius)> _farms = new List<(double, double, double)>();

        // Obstacles, places dégagées et tronçons de route rangés par carreaux de BucketMeters m : une place ne regarde que ses voisins.
        private const double BucketMeters = 32, Reach = 20;
        private readonly double _x0, _z0;
        private readonly int _columns, _rows;
        private readonly List<int>?[] _obstacleBuckets, _clearBuckets, _roadBuckets;
        private readonly List<(double X, double Z)[]> _polygons = new List<(double X, double Z)[]>();
        private readonly List<(double X, double Z, double Radius)> _clear = new List<(double, double, double)>();
        private readonly List<(double X0, double Z0, double X1, double Z1, double Half)> _segments = new List<(double, double, double, double, double)>();

        /// <summary>La campagne de la carte de l'aire entière <paramref name="map"/>, sur le sol <paramref name="relief"/> ; null sans région, dans l'Envers ou à l'abri.</summary>
        public static Countryside? For(AdventureMap map, GroundRelief relief)
        {
            if (map is null) throw new ArgumentNullException(nameof(map));
            if (relief is null) throw new ArgumentNullException(nameof(relief));
            AdventureMap whole = map.Whole;
            return whole.Region is null || whole.Envers || whole.Indoor || whole.Underground ? null : new Countryside(whole, relief);
        }

        /// <summary>
        /// Ce qui décide de la campagne d'une carte : son aire, sa région, ses lieux et ses routes. Ni les PNJ, ni les portes ouvertes (leur obstacle disparaît) : la
        /// campagne ne se refait pas en pleine partie.
        /// </summary>
        public static string KeyOf(AdventureMap map)
        {
            if (map is null) throw new ArgumentNullException(nameof(map));
            AdventureMap whole = map.Whole;
            var key = new System.Text.StringBuilder(whole.Envers ? "envers:" : string.Empty);
            key.Append(FormattableString.Invariant($"{whole.MinX}/{whole.MinZ}/{whole.MaxX}/{whole.MaxZ}"));
            if (whole.Region is RegionGrid g) key.Append(FormattableString.Invariant($"#{g.OriginX}/{g.OriginZ}/{g.Columns}/{g.Rows}"));
            foreach (MapPlace p in whole.Places) key.Append(FormattableString.Invariant($"@{p.Id}:{p.MinX},{p.MinZ},{p.MaxX},{p.MaxZ}"));
            foreach (StyleRoad r in whole.Roads) key.Append(FormattableString.Invariant($"/{r.Id}:{r.Width}:{r.Points.Count}"));
            return key.ToString();
        }

        private Countryside(AdventureMap map, GroundRelief relief)
        {
            _map = map;
            _relief = relief;
            _grid = map.Region!;
            Task<IReadOnlyList<TreeSpot>> planted = Task.Run(() => Planted(map));   // le plus long, pendant que le reste se calcule
            _x0 = _grid.OriginX - Reach;
            _z0 = _grid.OriginZ - Reach;
            _columns = (int)Math.Ceiling((_grid.Columns * (double)CellMeters + 2 * Reach) / BucketMeters);
            _rows = (int)Math.Ceiling((_grid.Rows * (double)CellMeters + 2 * Reach) / BucketMeters);
            _obstacleBuckets = new List<int>?[_columns * _rows];
            _clearBuckets = new List<int>?[_columns * _rows];
            _roadBuckets = new List<int>?[_columns * _rows];
            foreach (MapPlace p in map.Places)
            {
                string key = p.Id;
                bool land = false;
                foreach ((string word, CountryCharacter character) in Lands)
                    if (key == word)
                    {
                        _lands.Add((p.MinX, p.MinZ, p.MaxX, p.MaxZ, character));
                        land = true;
                    }
                if (key.StartsWith("foret", StringComparison.Ordinal)) _forests.Add((p.MinX, p.MinZ, p.MaxX, p.MaxZ));
                if (land || key.StartsWith("foret", StringComparison.Ordinal) || key.StartsWith("route", StringComparison.Ordinal)) continue;
                foreach (string word in Built)
                    if ((key + "_").Contains(word))
                    {
                        _built.Add((p.MinX, p.MinZ, p.MaxX, p.MaxZ));
                        break;
                    }
                // Les cultures se serrent autour des lieux habités.
                if (key.StartsWith("village", StringComparison.Ordinal) || key.StartsWith("hameau", StringComparison.Ordinal) || key == "bourg" || key.StartsWith("ville_", StringComparison.Ordinal)
                    || key.StartsWith("cabanes", StringComparison.Ordinal) || key.StartsWith("domaine", StringComparison.Ordinal) || key.StartsWith("moulin", StringComparison.Ordinal))
                    _farms.Add((p.CenterX, p.CenterZ, Math.Max(p.MaxX - p.MinX, p.MaxZ - p.MinZ) / 2));
            }
            foreach (SpaceObstacle o in map.Obstacles)
            {
                Polygon(o);
                if (TownRules.BuildingFor(o.Id) == StyleBuilding.Woods) _woods.Add(BoxOf(_polygons[_polygons.Count - 1]));
            }
            foreach (SpaceObstacle o in map.Gates) Polygon(o);
            foreach ((double x, double z, double radius) in map.KeepClear) Clear(x, z, radius);
            // Sans l'aventure (un outil, un test) : au moins les places dégagées de la carte. Avec elle, rien ne dépend de l'heure ni de l'histoire.
            if (map.KeepClear.Count == 0)
                foreach ((double x, double z) in map.ReliefClearings) Clear(x, z, 8);
            foreach (MapSecret s in map.Secrets) Clear(s.X, s.Z, 9);
            // Ce que les autres décors posent déjà sans obstacle : arbres des berges et des vergers, charrettes, bêtes, souches…
            foreach (ValleyProp p in ValleyLooks.Layout(map)) if (p.Obstacle is null) Clear(p.X, p.Z, Math.Max(p.Along, p.Across) / 2 + 2.5);
            foreach (CoteauxProp p in CoteauxLooks.Layout(map)) if (p.Obstacle is null) Clear(p.X, p.Z, Math.Max(p.Along, p.Across) / 2 + 2.5);
            foreach (FortMineProp p in FortMineLooks.Layout(map)) if (p.Obstacle is null) Clear(p.X, p.Z, Math.Max(p.Width, p.Depth) / 2 + 2.5);
            foreach (StyleRoad road in map.Roads)
                for (int i = 0; i + 1 < road.Points.Count; i++)
                {
                    var a = road.Points[i];
                    var b = road.Points[i + 1];
                    Put(_roadBuckets, _segments.Count, Math.Min(a.X, b.X), Math.Min(a.Z, b.Z), Math.Max(a.X, b.X), Math.Max(a.Z, b.Z), Reach, (x, z) => SegmentDistance(x, z, a.X, a.Z, b.X, b.Z));
                    _segments.Add((a.X, a.Z, b.X, b.Z, road.Width / 2));
                }
            // Le caractère du pays, la pente et la courbure, une fois pour toutes, tous les LandMeters m : le reste ne fait que les lire.
            _landColumns = (int)(_grid.Columns * (double)CellMeters / LandMeters) + 1;
            _landRows = (int)(_grid.Rows * (double)CellMeters / LandMeters) + 1;
            _land = new CountryCharacter[_landColumns * _landRows];
            _slope = new float[_landColumns * _landRows];
            _bend = new float[_landColumns * _landRows];
            _water = new float[_landColumns * _landRows];
            var heights = new float[_landColumns * _landRows];
            for (int r = 0; r < _landRows; r++)
                for (int c = 0; c < _landColumns; c++)
                {
                    double x = _grid.OriginX + c * LandMeters, z = _grid.OriginZ + r * LandMeters;
                    _land[r * _landColumns + c] = Character(x, z);
                    heights[r * _landColumns + c] = (float)relief.Height(x, z);
                    _water[r * _landColumns + c] = relief.IsFlat ? float.MaxValue : (float)relief.Water(x, z);
                }
            float H(int c, int r) => heights[Math.Max(0, Math.Min(_landRows - 1, r)) * _landColumns + Math.Max(0, Math.Min(_landColumns - 1, c))];
            for (int r = 0; r < _landRows; r++)
                for (int c = 0; c < _landColumns; c++)
                {
                    double dx = (H(c + 1, r) - H(c - 1, r)) / (2 * LandMeters), dz = (H(c, r + 1) - H(c, r - 1)) / (2 * LandMeters);
                    _slope[r * _landColumns + c] = (float)Math.Sqrt(dx * dx + dz * dz);
                    _bend[r * _landColumns + c] = (H(c + 4, r) + H(c - 4, r) + H(c, r + 4) + H(c, r - 4)) / 4 - H(c, r);
                }
            foreach (TreeSpot t in planted.Result) Clear(t.X, t.Z, 5);
        }

        /// <summary>Pas (m) de la grille du caractère, de la pente et de la courbure.</summary>
        private const double LandMeters = 16;

        private readonly CountryCharacter[] _land;
        private readonly float[] _slope, _bend, _water;
        private readonly int _landColumns, _landRows;
        private readonly List<(double X0, double Z0, double X1, double Z1)> _woods = new List<(double, double, double, double)>();

        private int Land(double x, double z)
        {
            int c = (int)((x - _grid.OriginX) / LandMeters + 0.5), r = (int)((z - _grid.OriginZ) / LandMeters + 0.5);
            return Math.Max(0, Math.Min(_landRows - 1, r)) * _landColumns + Math.Max(0, Math.Min(_landColumns - 1, c));
        }

        private static (double, double, double, double) BoxOf((double X, double Z)[] points)
        {
            double x0 = double.MaxValue, z0 = double.MaxValue, x1 = double.MinValue, z1 = double.MinValue;
            foreach ((double x, double z) in points)
            {
                x0 = Math.Min(x0, x);
                x1 = Math.Max(x1, x);
                z0 = Math.Min(z0, z);
                z1 = Math.Max(z1, z);
            }
            return (x0, z0, x1, z1);
        }

        /// <summary>
        /// Les places où la vue de la zone peut planter ses arbres de décor (vergers, berges : <see cref="AtelierTrees.DecorTrees"/>), sans tenir compte des PNJ du moment :
        /// la campagne n'y pousse pas en double.
        /// </summary>
        public static IReadOnlyList<TreeSpot> Planted(AdventureMap map)
        {
            if (map is null) throw new ArgumentNullException(nameof(map));
            return AtelierTrees.DecorTrees(new AdventureMap(map.Space, map.Places, map.Roads), map.Obstacles);
        }

        /// <summary>L'aire et le relief dont vient la campagne.</summary>
        public AdventureMap Map => _map;
        public GroundRelief Relief => _relief;

        private void Polygon(SpaceObstacle o)
        {
            var points = new (double X, double Z)[o.Points.Count];
            double x0 = double.MaxValue, z0 = double.MaxValue, x1 = double.MinValue, z1 = double.MinValue;
            for (int i = 0; i < points.Length; i++)
            {
                (double x, double z) = points[i] = (o.Points[i].X.Raw / 10000.0, o.Points[i].Z.Raw / 10000.0);
                x0 = Math.Min(x0, x);
                x1 = Math.Max(x1, x);
                z0 = Math.Min(z0, z);
                z1 = Math.Max(z1, z);
            }
            Put(_obstacleBuckets, _polygons.Count, x0, z0, x1, z1, 10, null);
            _polygons.Add(points);
        }

        private void Clear(double x, double z, double radius)
        {
            Put(_clearBuckets, _clear.Count, x, z, x, z, radius, null);
            _clear.Add((x, z, radius));
        }

        private void Put(List<int>?[] buckets, int index, double x0, double z0, double x1, double z1, double margin, Func<double, double, double>? distance)
        {
            int c0 = Bucket(x0 - margin - _x0, _columns), c1 = Bucket(x1 + margin - _x0, _columns), r0 = Bucket(z0 - margin - _z0, _rows), r1 = Bucket(z1 + margin - _z0, _rows);
            for (int r = r0; r <= r1; r++)
                for (int c = c0; c <= c1; c++)
                    if (distance is null || distance(_x0 + (c + 0.5) * BucketMeters, _z0 + (r + 0.5) * BucketMeters) <= margin + BucketMeters * 0.71)
                        (buckets[r * _columns + c] ??= new List<int>()).Add(index);
        }

        private static int Bucket(double v, int count) => Math.Max(0, Math.Min(count - 1, (int)Math.Floor(v / BucketMeters)));

        private List<int>? Near(List<int>?[] buckets, double x, double z)
        {
            int c = (int)Math.Floor((x - _x0) / BucketMeters), r = (int)Math.Floor((z - _z0) / BucketMeters);
            return c < 0 || r < 0 || c >= _columns || r >= _rows ? null : buckets[r * _columns + c];
        }

        // --- Où l'on peut poser ----------------------------------------------------------------------------------------------------------------

        /// <summary>Distance (m) au bord de la route la plus proche ; au plus <see cref="Reach"/> m, au-delà : très grande.</summary>
        public double RoadEdge(double x, double z)
        {
            double best = double.MaxValue;
            List<int>? near = Near(_roadBuckets, x, z);
            if (near != null)
                foreach (int i in near)
                {
                    var s = _segments[i];
                    best = Math.Min(best, SegmentDistance(x, z, s.X0, s.Z0, s.X1, s.Z1) - s.Half);
                }
            return best;
        }

        /// <summary>
        /// La place est-elle libre pour une chose de demi-largeur <paramref name="half"/> (m) : dans la région, loin des routes de <paramref name="road"/> m, des
        /// obstacles, des lieux bâtis, et de tout ce que le joueur cherche ? <paramref name="low"/> : plante basse (bruyère, pierraille), qui s'approche davantage.
        /// </summary>
        public bool Free(double x, double z, double half, double road, bool low = false)
        {
            if (x < _map.MinX + 2 || z < _map.MinZ + 2 || x > _map.MaxX - 2 || z > _map.MaxZ - 2) return false;
            if (InBuilt(x, z, low ? 2 : BuiltGap)) return false;
            if (RoadEdge(x, z) < road + half) return false;
            List<int>? near = Near(_clearBuckets, x, z);
            if (near != null)
                foreach (int i in near)
                {
                    (double cx, double cz, double radius) = _clear[i];
                    double r = (low ? radius * 0.55 : radius) + half;
                    if ((x - cx) * (x - cx) + (z - cz) * (z - cz) < r * r) return false;
                }
            near = Near(_obstacleBuckets, x, z);
            if (near != null)
                foreach (int i in near)
                    if (GroundRelief.PolygonDistance(_polygons[i], x, z) < (low ? 1.2 : ObstacleGap) + half) return false;
            // L'eau n'est mesurée que si elle est proche (la grille la donne à moins de LandMeters m près).
            return _water[Land(x, z)] > 2 * LandMeters + 10 || _relief.Water(x, z) >= WaterGap + half * 0.5;
        }

        // --- Pays, parcelles --------------------------------------------------------------------------------------------------------------------

        /// <summary>Le caractère du pays en (x, z), fondu d'un pays à l'autre.</summary>
        public CountryCharacter CharacterAt(double x, double z) => _land[Land(x, z)];

        private CountryCharacter Character(double x, double z)
        {
            CountryCharacter c = Plain;
            // Les pays sont des rectangles dans les données : leurs bords ondulent.
            double wx = 150 * (Noise(x / 190, z / 190, 61) - 0.5) + 50 * (Noise(x / 47, z / 47, 63) - 0.5), wz = 150 * (Noise(x / 190, z / 190, 67) - 0.5) + 50 * (Noise(x / 47, z / 47, 69) - 0.5);
            x += wx;
            z += wz;
            foreach (var land in _lands)
            {
                double dx = Math.Max(0, Math.Max(land.X0 - x, x - land.X1)), dz = Math.Max(0, Math.Max(land.Z0 - z, z - land.Z1));
                double d = Math.Sqrt(dx * dx + dz * dz);
                if (d >= Blend) continue;
                c = CountryCharacter.Mix(c, land.Character, 1 - GroundRelief.Smooth(d / Blend));
            }
            return c;
        }

        /// <summary>Sous une nappe de forêt (<see cref="CellDecor"/>) ?</summary>
        public bool Wooded(double x, double z)
        {
            foreach (var f in _forests)
                if (x >= f.X0 && x <= f.X1 && z >= f.Z0 && z <= f.Z1) return true;
            return false;
        }

        /// <summary>Dans un lieu bâti (à <paramref name="margin"/> m près) ?</summary>
        public bool InBuilt(double x, double z, double margin = 0)
        {
            foreach (var b in _built)
                if (x > b.X0 - margin && x < b.X1 + margin && z > b.Z0 - margin && z < b.Z1 + margin) return true;
            return false;
        }

        /// <summary>Part de terre cultivée (0 à 1) : serrée autour des villages, presque nulle au loin.</summary>
        public double FarmAt(double x, double z)
        {
            double best = 0;
            foreach ((double fx, double fz, double radius) in _farms)
            {
                double d = Math.Sqrt((x - fx) * (x - fx) + (z - fz) * (z - fz)) - radius;
                best = Math.Max(best, 1 - GroundRelief.Smooth((d - 60) / 520));
            }
            return 0.10 + 0.78 * best;
        }

        /// <summary>Un coin du parcellaire : la grille penchée, chaque coin tiré au sort dans sa maille ; dans le repère des parcelles.</summary>
        private static (double U, double V) Corner(long i, long j) =>
            ((i + 0.46 * (Part(i, j, 3) - 0.5)) * ParcelLong, (j + 0.50 * (Part(i, j, 5) - 0.5)) * ParcelWide);

        /// <summary>Du repère des parcelles au monde : les bords ondulent.</summary>
        private static (double X, double Z) ToWorld(double u, double v)
        {
            u += Wave * (Noise(u / WaveLength, v / WaveLength, 71) * 2 - 1);
            v += Wave * (Noise(u / WaveLength, v / WaveLength, 73) * 2 - 1);
            return (u * Cos - v * Sin, u * Sin + v * Cos);
        }

        private static (double U, double V) ToParcels(double x, double z)
        {
            double u = x * Cos + z * Sin, v = z * Cos - x * Sin, pu = u, pv = v;
            // L'ondulation, défaite en trois pas (elle varie bien plus lentement que la place), dans l'ordre inverse de ToWorld.
            for (int k = 0; k < 3; k++) pv = v - Wave * (Noise(u / WaveLength, pv / WaveLength, 73) * 2 - 1);
            for (int k = 0; k < 3; k++) pu = u - Wave * (Noise(pu / WaveLength, pv / WaveLength, 71) * 2 - 1);
            return (pu, pv);
        }

        /// <summary>La parcelle qui contient (x, z) : son rang dans la grille, et la distance (m) à son bord le plus proche.</summary>
        public static (long I, long J, double Edge) ParcelAt(double x, double z)
        {
            (double u, double v) = ToParcels(x, z);
            long i0 = (long)Math.Floor(u / ParcelLong), j0 = (long)Math.Floor(v / ParcelWide);
            (long, long, double) best = (i0, j0, 0);
            double most = double.NegativeInfinity;
            // La maille même d'abord : les parcelles pavent le plan, la première qui contient le point est la bonne.
            for (int k = 0; k < 9; k++)
            {
                long i = i0 + (k == 0 ? 0 : Around[k - 1].I), j = j0 + (k == 0 ? 0 : Around[k - 1].J);
                var a = Corner(i, j);
                var b = Corner(i + 1, j);
                var c = Corner(i + 1, j + 1);
                var d = Corner(i, j + 1);
                double inside = Math.Min(Math.Min(Side(a, b, u, v), Side(b, c, u, v)), Math.Min(Side(c, d, u, v), Side(d, a, u, v)));
                if (inside <= most) continue;
                most = inside;
                best = (i, j, Math.Max(0, inside));
                if (inside > 0) break;
            }
            return best;
        }

        private static readonly (int I, int J)[] Around = { (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, 1), (1, -1), (-1, -1) };

        private static double Side((double U, double V) a, (double U, double V) b, double u, double v)
        {
            double du = b.U - a.U, dv = b.V - a.V;
            return (du * (v - a.V) - dv * (u - a.U)) / Math.Sqrt(du * du + dv * dv);
        }

        /// <summary>Le milieu (m) de la parcelle.</summary>
        public static (double X, double Z) ParcelCenter(long i, long j)
        {
            var a = Corner(i, j);
            var c = Corner(i + 1, j + 1);
            return ToWorld((a.U + c.U) / 2, (a.V + c.V) / 2);
        }

        /// <summary>Ce qui se cultive dans la parcelle : les cultures près des villages, le pré ailleurs, la lande sur les hauteurs.</summary>
        public CountryCrop CropOf(long i, long j)
        {
            (double x, double z) = ParcelCenter(i, j);
            if (Wooded(x, z)) return CountryCrop.Meadow;
            CountryCharacter land = CharacterAt(x, z);
            double roll = Part(i, j, 17);
            if (Part(i, j, 19) < land.Heath * 0.9) return CountryCrop.Moor;
            if (roll >= FarmAt(x, z) * Math.Min(1.25, land.Farm)) return CountryCrop.Meadow;
            double kind = Part(i, j, 23);
            return kind < 0.29 ? CountryCrop.Stubble : kind < 0.54 ? CountryCrop.Hay : kind < 0.72 ? CountryCrop.Fallow : kind < 0.80 ? CountryCrop.Plough : CountryCrop.Clover;
        }

        // --- Tirages -----------------------------------------------------------------------------------------------------------------------------

        internal static uint Hash(long a, long b, uint salt)
        {
            unchecked
            {
                uint h = (uint)(a * 73856093L) ^ (uint)(b * 19349663L) ^ (salt * 0x9E3779B9u + 0x7F4A7C15u);
                h ^= h >> 16;
                h *= 0x7FEB352Du;
                h ^= h >> 15;
                h *= 0x846CA68Bu;
                h ^= h >> 16;
                return h;
            }
        }

        internal static double Part(long a, long b, uint salt) => (Hash(a, b, salt) >> 8) / 16777216.0;

        /// <summary>Bruit lisse (0 à 1, une bosse par unité).</summary>
        internal static double Noise(double x, double z, uint salt)
        {
            double fx = Math.Floor(x), fz = Math.Floor(z), u = x - fx, v = z - fz;
            long i = (long)fx, j = (long)fz;
            u = u * u * (3 - 2 * u);
            v = v * v * (3 - 2 * v);
            double a = Part(i, j, salt), b = Part(i + 1, j, salt), c = Part(i, j + 1, salt), d = Part(i + 1, j + 1, salt);
            return a + (b - a) * u + (c - a + (a - b - c + d) * u) * v;
        }

        private static double SegmentDistance(double x, double z, double ax, double az, double bx, double bz)
        {
            double dx = bx - ax, dz = bz - az, l = dx * dx + dz * dz, t = l <= 0 ? 0 : Math.Max(0, Math.Min(1, ((x - ax) * dx + (z - az) * dz) / l));
            dx = x - ax - t * dx;
            dz = z - az - t * dz;
            return Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
