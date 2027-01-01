using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Zones;

namespace EdS.Runtime
{
    /// <summary>V3.28.0 : ce qui éclaire un dessous.</summary>
    public enum DungeonLampKind
    {
        /// <summary>Torche au mur.</summary>
        Torch = 0,
        Lantern = 1,
        /// <summary>Bougies ou candélabre.</summary>
        Candle = 2,
        Brazier = 3,
        Crystal = 4,
        /// <summary>Le jour d'une porte qui mène dehors : suit l'heure, éteint la nuit.</summary>
        Day = 5,
        /// <summary>Lueur sans flamme : gouffre, faille, passage noyé, eau croupie, algues.</summary>
        Glow = 6,
    }

    /// <summary>V3.28.0 : une source de lumière d'un dessous.</summary>
    public readonly struct DungeonLamp
    {
        public DungeonLamp(string id, DungeonLampKind kind, double x, double height, double z, (double R, double G, double B) color, double range, double power, bool mounted = false,
            double nx = 0, double nz = 0, bool tide = false)
        {
            Id = id;
            Kind = kind;
            X = x;
            Height = height;
            Z = z;
            Color = color;
            Range = range;
            Power = power;
            Mounted = mounted;
            Nx = nx;
            Nz = nz;
            Tide = tide;
        }

        /// <summary>Identifiant stable : celui de l'obstacle ou de la porte, ou « torche_3 »… pour une lampe ajoutée.</summary>
        public string Id { get; }
        public DungeonLampKind Kind { get; }
        /// <summary>Place de la flamme (m) : (<see cref="X"/>, <see cref="Height"/>, <see cref="Z"/>) ; une lampe de mur est 12 cm derrière le bord de l'aire, dans le retrait de la roche.</summary>
        public double X { get; }
        public double Height { get; }
        public double Z { get; }
        /// <summary>Couleur d'écran (comme <c>Light.color</c>).</summary>
        public (double R, double G, double B) Color { get; }
        /// <summary>Portée (m) et force, dans les unités d'une lumière ponctuelle d'URP (1/d², éteinte à la portée).</summary>
        public double Range { get; }
        public double Power { get; }
        /// <summary>
        /// Vrai : lampe ajoutée au mur, qu'aucun obstacle ne porte. L'enveloppe dessine son support (torchère, lanterne, cristaux, fissure, algues) contre la roche,
        /// la normale (<see cref="Nx"/>, <see cref="Nz"/>) vers la salle ; la flamme, le halo et les étincelles (<see cref="Flame"/>) sont au lot des
        /// objets. Faux : un objet du kit ou une porte la porte déjà.
        /// </summary>
        public bool Mounted { get; }
        public double Nx { get; }
        public double Nz { get; }
        /// <summary>Vrai : seulement à marée haute (passage de marée).</summary>
        public bool Tide { get; }
        /// <summary>Une flamme : elle vacille.</summary>
        public bool Flame => Kind == DungeonLampKind.Torch || Kind == DungeonLampKind.Lantern || Kind == DungeonLampKind.Candle || Kind == DungeonLampKind.Brazier;
    }

    /// <summary>
    /// V3.28.0 : la liste des lumières d'un dessous, la même pour tous ceux qui en ont besoin : l'enveloppe (<c>DungeonShell</c>) la cuit dans les
    /// couleurs de ses sommets ; le lot des objets (V3.28.1) y pose ses flammes, ses halos et les quelques lumières temps réel les plus proches du
    /// héros. Une lumière cuite n'a pas besoin de lumière temps réel : celles-ci n'éclairent que les objets et les personnages.
    /// Sans Unity, sans hasard, toujours dans le même ordre.
    /// </summary>
    public static class DungeonLamps
    {
        private static readonly (double R, double G, double B) Fire = (1.0, 0.70, 0.45), Oil = (1.0, 0.74, 0.50), Wax = (1.0, 0.78, 0.56), Seuil = (0.70, 0.45, 1.0), Shard = (0.80, 0.64, 1.0), Ice = (0.45, 0.78, 1.0),
            Algae = (0.25, 0.85, 0.72);   // V3.28.2 : Shard, le violet des galeries, plus pâle sur la roche que Seuil (cristaux de la mine, failles, gouffre) : le basalte reste gris

        /// <summary>Écart (m) entre deux lampes ajoutées au mur, et leur nombre au plus ; 0 : aucune.</summary>
        internal static (double Spacing, int Most) Added(DungeonTheme theme) => theme switch
        {
            DungeonTheme.Mine => (12, 9),
            DungeonTheme.Cave => (13, 7),
            DungeonTheme.Crypt => (9.5, 12),
            DungeonTheme.Sewer => (12, 9),
            DungeonTheme.Gallery => (11, 9),
            DungeonTheme.Drowned => (14, 8),
            _ => (0, 0),
        };

        public static IReadOnlyList<DungeonLamp> For(DungeonPlan plan)
        {
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            var lamps = new List<DungeonLamp>();
            foreach (DungeonBox b in plan.Boxes) OfObstacle(plan, b, lamps);
            foreach (DungeonDoor d in plan.Doors) OfDoor(plan, d, lamps);
            OnWalls(plan, lamps);
            return lamps;
        }

        private static void OfObstacle(DungeonPlan plan, DungeonBox b, List<DungeonLamp> lamps)
        {
            void Lamp(DungeonLampKind kind, double height, (double R, double G, double B) color, double range, double power) =>
                lamps.Add(new DungeonLamp(b.Id, kind, b.X, height, b.Z, color, range, power));
            if (MineLooks.PieceFor(b.Id) == MinePiece.Prop)
            {
                // V3.28.2 : une lanterne pendue à une potence, du côté le plus ouvert ; au cœur du poteau, on ne voyait qu'un halo sans lanterne.
                (double nx, double nz) = Open(plan, b);
                lamps.Add(new DungeonLamp(b.Id, DungeonLampKind.Lantern, b.X + nx * (b.Width / 2 + 0.14), 2.36, b.Z + nz * (b.Depth / 2 + 0.14), Oil, 11, 7, true, nx, nz));
                return;
            }
            if (MineLooks.PieceFor(b.Id) == MinePiece.Crystals) { Lamp(DungeonLampKind.Crystal, 1.3, Seuil, 17, 13); return; }
            if (CaveLooks.PieceFor(b.Id) == CavePiece.Crystals) { Lamp(DungeonLampKind.Crystal, 0.9, Ice, 11, 6); return; }
            switch (CryptLooks.PieceFor(b.Id))
            {
                case CryptPiece.Candelabra: Lamp(DungeonLampKind.Candle, CryptLooks.HeightOf(CryptPiece.Candelabra) + 0.05, Wax, 12, 7); return;
                case CryptPiece.Candles: Lamp(DungeonLampKind.Candle, 0.45, Wax, 7, 2.6); return;
            }
            if (SewerLooks.PieceFor(b.Id) == SewerPiece.Lair)
            {
                bool beast = b.Id.Contains("bete");
                Lamp(beast ? DungeonLampKind.Glow : DungeonLampKind.Lantern, beast ? 0.8 : 1.8, beast ? (0.45, 0.7, 0.4) : Oil, beast ? 11 : 12, beast ? 4 : 8);
                return;
            }
            if (DrownedLooks.PieceFor(b.Id) == DrownedPiece.Lair) { Lamp(DungeonLampKind.Lantern, 1.8, Oil, 12, 8); return; }
            if (DrownedLooks.PieceFor(b.Id) == DrownedPiece.Algae) { Lamp(DungeonLampKind.Glow, 0.5, Algae, 10, 4.5); return; }
            switch (GalleryLooks.PieceFor(b.Id))
            {
                case GalleryPiece.GiantShard: Lamp(DungeonLampKind.Crystal, 2.2, Shard, 15, 12); return;
                case GalleryPiece.Crystals: Lamp(DungeonLampKind.Crystal, 0.8, Shard, 9, 4); return;
                case GalleryPiece.Altar: Lamp(DungeonLampKind.Crystal, 1.8, Shard, 14, 10); return;
                case GalleryPiece.Chasm:
                    // Le gouffre luit sur toute sa longueur : une lueur tous les 7 m environ, sous le sol.
                    int n = Math.Max(1, (int)Math.Round(b.Width / 7));
                    for (int i = 0; i < n; i++)
                        lamps.Add(new DungeonLamp(b.Id + (i == 0 ? "" : "_" + i), DungeonLampKind.Glow, b.X0 + b.Width * (i + 0.5) / n, -0.9, b.Z, Seuil, 12, 5));
                    return;
            }
        }

        /// <summary>Le côté d'un étai d'où la lanterne éclaire le plus loin : celui dont la roche est la plus éloignée, à 2, 4 et 6 m.</summary>
        private static (double Nx, double Nz) Open(DungeonPlan plan, DungeonBox b)
        {
            (double Nx, double Nz) best = (0, -1);
            double most = double.MinValue;
            foreach ((double nx, double nz) in new[] { (0.0, -1.0), (1.0, 0.0), (0.0, 1.0), (-1.0, 0.0) })
            {
                double free = 0;
                for (int i = 1; i <= 3; i++) free += Math.Min(3, -plan.Rock(b.X + nx * 2 * i, b.Z + nz * 2 * i));
                if (free <= most + 1e-6) continue;
                most = free;
                best = (nx, nz);
            }
            return best;
        }

        private static void OfDoor(DungeonPlan plan, DungeonDoor d, List<DungeonLamp> lamps)
        {
            if (d.Door.Outside)
            {
                (double, double, double) sky = plan.Theme == DungeonTheme.Cave ? (0.72, 0.86, 1.0) : (0.86, 0.92, 1.0);
                // Au fond de la bouche, un peu en hauteur : le jour descend dans la salle.
                double back = d.ToEdge + 1.2;
                lamps.Add(new DungeonLamp(d.Door.Id, DungeonLampKind.Day, d.X + d.OutX * back, 2.6, d.Z + d.OutZ * back, sky, 22, 17));
                return;
            }
            if (d.Door.Kind == DoorKind.Rift) lamps.Add(new DungeonLamp(d.Door.Id, DungeonLampKind.Glow, d.X + d.OutX * (d.ToEdge - 0.6), 1.6, d.Z + d.OutZ * (d.ToEdge - 0.6), Seuil, 11, 7));
            else if (d.Door.Water != null)
                lamps.Add(new DungeonLamp(d.Door.Id, DungeonLampKind.Glow, d.X, 0.4, d.Z, (0.35, 0.80, 0.75), 11, 5, tide: d.Door.Water.Tide));
            else
            {
                // Un puits, un escalier, un passage : une lanterne le signale, pendue à côté.
                (double x, double z) = Side(plan, d);
                bool torch = plan.Theme == DungeonTheme.Crypt, flush = (torch || plan.Theme == DungeonTheme.Sewer) && plan.Outside(x, z) <= 0 && plan.Rock(x, z) > 0;
                double off = flush ? 0.26 : 0;   // V3.28.2 : un passage secret dans une paroi sans retrait : devant elle, comme WallLamp
                lamps.Add(new DungeonLamp(d.Door.Id, torch ? DungeonLampKind.Torch : DungeonLampKind.Lantern, x - d.OutX * off, flush && torch ? 2.75 : 2.5, z - d.OutZ * off,
                    torch ? Fire : Oil, 11, 7, true, -d.OutX, -d.OutZ));
            }
        }

        /// <summary>La place de la lampe d'une porte : contre le bord, à 2,2 m de son axe, du côté où il y a le plus de place.</summary>
        private static (double X, double Z) Side(DungeonPlan plan, DungeonDoor d)
        {
            double back = d.ToEdge + 0.12;
            if (d.OutZ != 0)
            {
                double side = plan.X1 - d.X > d.X - plan.X0 ? 2.2 : -2.2;
                // Le côté de l'escalier et de l'échelle est celui qui a le plus de place : la lampe se met de l'autre, si elle y tient.
                double x = d.X - side > plan.X0 + 0.5 && d.X - side < plan.X1 - 0.5 ? d.X - side : d.X + side;
                return (x, d.Z + d.OutZ * back);
            }
            double sideZ = plan.Z1 - d.Z > d.Z - plan.Z0 ? 2.2 : -2.2;
            double z = d.Z - sideZ > plan.Z0 + 0.5 && d.Z - sideZ < plan.Z1 - 0.5 ? d.Z - sideZ : d.Z + sideZ;
            return (d.X + d.OutX * back, z);
        }

        /// <summary>
        /// Les lampes ajoutées aux murs : loin de celles qui existent, près des chemins entre les portes et les lieux ; assez rares pour laisser de vrais
        /// coins sombres.
        /// </summary>
        private static void OnWalls(DungeonPlan plan, List<DungeonLamp> lamps)
        {
            (double spacing, int most) = Added(plan.Theme);
            if (most == 0) return;
            var spots = new List<(double Score, double X, double Z, double Nx, double Nz, bool Outer)>();
            // Cristaux et algues sortent de la roche : il leur faut le recul du bord de l'aire, qu'une paroi du plan n'a pas.
            bool deep = plan.Theme == DungeonTheme.Cave || plan.Theme == DungeonTheme.Gallery;
            foreach (DungeonEdge e in plan.Edges)
            {
                if (e.Length < 3 || (deep && !e.Outer)) continue;
                int n = Math.Max(1, (int)Math.Round((e.Length - 2) / 2.0));
                for (int i = 0; i <= n; i++)
                {
                    (double x, double z) = e.At(1 + (e.Length - 2) * i / n);
                    if (plan.Doors.Any(d => Far(d.X, d.Z, x, z) < 4.5)) continue;
                    double px = x + e.Nx * 0.6, pz = z + e.Nz * 0.6;
                    if (plan.Boxes.Any(b => b.Kind != DungeonSolid.Wall && b.Kind != DungeonSolid.Water && b.Distance(px, pz) < 0.9)) continue;
                    double way = WayDistance(plan, x, z);
                    spots.Add((way + 1.5 * Hash(x, z, 17), x, z, e.Nx, e.Nz, e.Outer));
                }
            }
            int added = 0;
            foreach (var s in spots.OrderBy(s => s.Score).ThenBy(s => s.X).ThenBy(s => s.Z))
            {
                if (added >= most) break;
                if (lamps.Any(l => l.Kind != DungeonLampKind.Day && Far(l.X, l.Z, s.X, s.Z) < spacing)) continue;
                added++;
                lamps.Add(WallLamp(plan.Theme, added, s.X, s.Z, s.Nx, s.Nz, s.Outer));
            }
        }

        private static DungeonLamp WallLamp(DungeonTheme theme, int rank, double x, double z, double nx, double nz, bool outer)
        {
            // La flamme se tient dans le retrait du mur, jamais dans l'aire. V3.28.2 : une paroi maçonnée au milieu d'une salle n'a pas de retrait, la lampe y était
            // murée et seul son halo traversait la pierre : elle pend devant, et la torche plus haut, son pied au-dessus des têtes.
            bool flush = !outer && (theme == DungeonTheme.Crypt || theme == DungeonTheme.Sewer);
            double off = flush ? 0.14 : -0.12;
            double fx = x + nx * off, fz = z + nz * off;
            switch (theme)
            {
                case DungeonTheme.Mine: return new DungeonLamp("lanterne_mur_" + rank, DungeonLampKind.Lantern, fx, 2.3, fz, Oil, 11, 6.5, true, nx, nz);
                case DungeonTheme.Sewer: return new DungeonLamp("lanterne_mur_" + rank, DungeonLampKind.Lantern, fx, 2.4, fz, Oil, 11, 6.5, true, nx, nz);
                case DungeonTheme.Crypt: return new DungeonLamp("torche_mur_" + rank, DungeonLampKind.Torch, fx, flush ? 2.75 : 2.2, fz, Fire, 11, 7, true, nx, nz);
                case DungeonTheme.Cave when rank % 2 == 0: return new DungeonLamp("cristaux_mur_" + rank, DungeonLampKind.Crystal, x + nx * 0.5, 1.2, z + nz * 0.5, Ice, 10, 4.5, true, nx, nz);
                case DungeonTheme.Cave: return new DungeonLamp("torche_mur_" + rank, DungeonLampKind.Torch, fx, 2.2, fz, Fire, 13, 8, true, nx, nz);
                case DungeonTheme.Gallery: return new DungeonLamp("fissure_" + rank, DungeonLampKind.Glow, x + nx * 0.5, 1.4, z + nz * 0.5, Shard, 11, 5.5, true, nx, nz);
                case DungeonTheme.Drowned when rank % 3 == 0: return new DungeonLamp("lanterne_mur_" + rank, DungeonLampKind.Lantern, fx, 2.4, fz, Oil, 11, 6.5, true, nx, nz);
                default: return new DungeonLamp("algues_mur_" + rank, DungeonLampKind.Glow, x + nx * 0.5, 1.0, z + nz * 0.5, Algae, 13, 7, true, nx, nz);
            }
        }

        /// <summary>Distance (m) du point au chemin le plus proche entre deux portes, ou d'une porte au milieu d'un lieu.</summary>
        internal static double WayDistance(DungeonPlan plan, double x, double z)
        {
            double best = 1e9;
            for (int i = 0; i < plan.Doors.Count; i++)
            {
                DungeonDoor a = plan.Doors[i];
                foreach (MapPlace p in plan.Places) best = Math.Min(best, Segment(a.X, a.Z, p.CenterX, p.CenterZ, x, z));
                for (int j = i + 1; j < plan.Doors.Count; j++) best = Math.Min(best, Segment(a.X, a.Z, plan.Doors[j].X, plan.Doors[j].Z, x, z));
            }
            return best;
        }

        private static double Segment(double ax, double az, double bx, double bz, double x, double z)
        {
            double dx = bx - ax, dz = bz - az, l = dx * dx + dz * dz;
            double t = l > 0 ? Math.Max(0, Math.Min(1, ((x - ax) * dx + (z - az) * dz) / l)) : 0;
            return Far(ax + dx * t, az + dz * t, x, z);
        }

        private static double Far(double ax, double az, double bx, double bz) => Math.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));

        /// <summary>Un nombre de 0 à 1 qui ne dépend que de la place (au centimètre) et de <paramref name="salt"/>.</summary>
        internal static double Hash(double x, double z, int salt)
        {
            unchecked
            {
                uint h = 2166136261u;
                h = (h ^ (uint)(int)Math.Round(x * 100)) * 16777619u;
                h = (h ^ (uint)(int)Math.Round(z * 100)) * 16777619u;
                h = (h ^ (uint)salt) * 16777619u;
                h ^= h >> 15;
                h *= 2246822519u;
                h ^= h >> 13;
                h *= 3266489917u;
                h ^= h >> 16;
                return h / 4294967296.0;
            }
        }
    }
}
