using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Zones;
using EdS.Domain.Space;

namespace EdS.Runtime
{
    /// <summary>V3.28.0 : les six sortes de dessous, chacune avec sa roche, sa voûte et sa lumière.</summary>
    public enum DungeonTheme
    {
        /// <summary>Pas un dessous connu : l'ancienne boîte reste.</summary>
        None = 0,
        /// <summary>Mine : roche taillée au pic, cadres de bois.</summary>
        Mine = 1,
        /// <summary>Grotte : calcaire humide, stalactites.</summary>
        Cave = 2,
        /// <summary>Crypte : pierre de taille, voûtes d'arêtes.</summary>
        Crypt = 3,
        /// <summary>Égouts : brique, berceaux, crasse.</summary>
        Sewer = 4,
        /// <summary>Galeries du Seuil : basalte en prismes, fissures violettes.</summary>
        Gallery = 5,
        /// <summary>Grottes noyées : calcaire rongé, ligne de marée, algues.</summary>
        Drowned = 6,
    }

    /// <summary>V3.28.0 : ce que l'enveloppe fait d'un obstacle.</summary>
    public enum DungeonSolid
    {
        /// <summary>Paroi, mur, gros pilier : plein jusqu'à la voûte.</summary>
        Wall = 0,
        /// <summary>Pilier mince (moins de 2 m) : une pièce à part, qui s'efface quand elle cache le héros.</summary>
        Pillar = 1,
        /// <summary>Eau basse (rivière, canal, bassin) : le sol y est creusé.</summary>
        Water = 2,
        /// <summary>Gouffre : pas de sol.</summary>
        Chasm = 3,
        /// <summary>Tout le reste (tombes, caisses, cristaux…) : dessiné par le kit ; l'enveloppe ne lui donne que son ombre au sol.</summary>
        Prop = 4,
    }

    /// <summary>V3.28.0 : l'emprise au sol d'un obstacle (m), et ce que l'enveloppe en fait.</summary>
    public readonly struct DungeonBox
    {
        public DungeonBox(string id, DungeonSolid kind, double x0, double z0, double x1, double z1)
        {
            Id = id;
            Kind = kind;
            X0 = x0;
            Z0 = z0;
            X1 = x1;
            Z1 = z1;
        }

        public string Id { get; }
        public DungeonSolid Kind { get; }
        public double X0 { get; }
        public double Z0 { get; }
        public double X1 { get; }
        public double Z1 { get; }
        public double X => (X0 + X1) / 2;
        public double Z => (Z0 + Z1) / 2;
        public double Width => X1 - X0;
        public double Depth => Z1 - Z0;

        /// <summary>Distance signée au bord (m) : négative dedans.</summary>
        public double Distance(double x, double z)
        {
            double dx = Math.Abs(x - X) - Width / 2, dz = Math.Abs(z - Z) - Depth / 2;
            double ox = Math.Max(dx, 0), oz = Math.Max(dz, 0);
            return Math.Sqrt(ox * ox + oz * oz) + Math.Min(Math.Max(dx, dz), 0);
        }
    }

    /// <summary>V3.28.0 : une porte d'un dessous et le côté (vers la roche) où elle s'ouvre.</summary>
    public readonly struct DungeonDoor
    {
        public DungeonDoor(MapDoor door, double outX, double outZ, double toEdge)
        {
            Door = door;
            OutX = outX;
            OutZ = outZ;
            ToEdge = toEdge;
        }

        public MapDoor Door { get; }
        public double X => Door.X;
        public double Z => Door.Z;
        /// <summary>Vers la roche (une unité, le long d'un axe).</summary>
        public double OutX { get; }
        public double OutZ { get; }
        /// <summary>Distance de la porte au bord de l'aire (m).</summary>
        public double ToEdge { get; }
    }

    /// <summary>
    /// V3.28.0 : un pan de mur, du point (<see cref="Ax"/>, <see cref="Az"/>) au point (<see cref="Bx"/>, <see cref="Bz"/>), vu depuis l'aire :
    /// (<see cref="Nx"/>, <see cref="Nz"/>) pointe vers l'aire. <see cref="Room"/> : ce que la roche peut reculer derrière lui (m).
    /// </summary>
    public readonly struct DungeonEdge
    {
        public DungeonEdge(double ax, double az, double bx, double bz, double nx, double nz, double room, bool outer)
        {
            Ax = ax;
            Az = az;
            Bx = bx;
            Bz = bz;
            Nx = nx;
            Nz = nz;
            Room = room;
            Outer = outer;
        }

        public double Ax { get; }
        public double Az { get; }
        public double Bx { get; }
        public double Bz { get; }
        public double Nx { get; }
        public double Nz { get; }
        public double Room { get; }
        /// <summary>Le bord de l'aire (sinon, le flanc d'un obstacle).</summary>
        public bool Outer { get; }
        public double Length => Math.Abs(Bx - Ax) + Math.Abs(Bz - Az);
        public (double X, double Z) At(double along)
        {
            double t = Length > 0 ? along / Length : 0;
            return (Ax + (Bx - Ax) * t, Az + (Bz - Az) * t);
        }
    }

    /// <summary>
    /// V3.28.0 : le plan d'un dessous, en mètres, lu dans son aire, ses obstacles et ses portes, qui ne changent jamais ici : c'est d'après lui que
    /// l'enveloppe (<c>DungeonShell</c>), les lumières (<see cref="DungeonLamps"/>) et la caméra sont faites. Sans Unity, sans hasard : la même zone
    /// donne toujours le même plan.
    /// </summary>
    public sealed class DungeonPlan
    {
        /// <summary>Côté (m) sous lequel un pilier est une pièce à part.</summary>
        public const double PillarMost = 2.0;

        private DungeonPlan(DungeonTheme theme, double x0, double z0, double x1, double z1, IReadOnlyList<DungeonBox> boxes, IReadOnlyList<DungeonDoor> doors, IReadOnlyList<MapPlace> places)
        {
            Theme = theme;
            X0 = x0;
            Z0 = z0;
            X1 = x1;
            Z1 = z1;
            Boxes = boxes;
            Doors = doors;
            Places = places;
            Walls = boxes.Where(b => b.Kind == DungeonSolid.Wall).ToArray();
            Pillars = boxes.Where(b => b.Kind == DungeonSolid.Pillar).ToArray();
            Waters = boxes.Where(b => b.Kind == DungeonSolid.Water).ToArray();
            Chasms = boxes.Where(b => b.Kind == DungeonSolid.Chasm).ToArray();
            Edges = EdgesOf(this);
        }

        public DungeonTheme Theme { get; }
        /// <summary>L'aire (m).</summary>
        public double X0 { get; }
        public double Z0 { get; }
        public double X1 { get; }
        public double Z1 { get; }
        public double X => (X0 + X1) / 2;
        public double Z => (Z0 + Z1) / 2;
        public IReadOnlyList<DungeonBox> Boxes { get; }
        public IReadOnlyList<DungeonBox> Walls { get; }
        public IReadOnlyList<DungeonBox> Pillars { get; }
        public IReadOnlyList<DungeonBox> Waters { get; }
        public IReadOnlyList<DungeonBox> Chasms { get; }
        public IReadOnlyList<DungeonDoor> Doors { get; }
        public IReadOnlyList<MapPlace> Places { get; }
        /// <summary>Tous les pans de mur vus depuis l'aire.</summary>
        public IReadOnlyList<DungeonEdge> Edges { get; }

        /// <summary>Le plan de <paramref name="space"/>, ou null : pas un dessous connu.</summary>
        public static DungeonPlan? Of(CombatSpace space, AdventureMap map) => map == null ? null : Of(space, map.Doors, map.Places);

        public static DungeonPlan? Of(CombatSpace space, IEnumerable<MapDoor> doors, IEnumerable<MapPlace> places)
        {
            if (space == null) throw new ArgumentNullException(nameof(space));
            DungeonTheme theme = ThemeOf(space.Obstacles);
            if (theme == DungeonTheme.None) return null;
            double x0 = M(space.Min.X.Raw), z0 = M(space.Min.Z.Raw), x1 = M(space.Max.X.Raw), z1 = M(space.Max.Z.Raw);
            var boxes = new List<DungeonBox>();
            foreach (SpaceObstacle o in space.Obstacles)
            {
                double ax = o.Points.Min(p => M(p.X.Raw)), bx = o.Points.Max(p => M(p.X.Raw)), az = o.Points.Min(p => M(p.Z.Raw)), bz = o.Points.Max(p => M(p.Z.Raw));
                boxes.Add(new DungeonBox(o.Id, SolidOf(o.Id, Math.Max(bx - ax, bz - az)), Math.Max(ax, x0), Math.Max(az, z0), Math.Min(bx, x1), Math.Min(bz, z1)));
            }
            var ways = new List<DungeonDoor>();
            foreach (MapDoor door in doors ?? Array.Empty<MapDoor>())
            {
                // Vers la roche la plus proche, le bord de l'aire ou une paroi (le reliquaire secret de l'abbaye est dans un mur) ; à égalité, dans l'ordre
                // de CaveLooks.CurtainFacing.
                (double X, double Z, double Far) best = (0, 0, double.MaxValue);
                foreach ((int ox, int oz) in new[] { (0, -1), (0, 1), (-1, 0), (1, 0) })
                {
                    double far = ox < 0 ? door.X - x0 : ox > 0 ? x1 - door.X : oz < 0 ? door.Z - z0 : z1 - door.Z;
                    foreach (DungeonBox w in boxes)
                    {
                        if (w.Kind != DungeonSolid.Wall || (ox != 0 ? door.Z < w.Z0 || door.Z > w.Z1 : door.X < w.X0 || door.X > w.X1)) continue;
                        double to = ox < 0 ? door.X - w.X1 : ox > 0 ? w.X0 - door.X : oz < 0 ? door.Z - w.Z1 : w.Z0 - door.Z;
                        if (to >= 0) far = Math.Min(far, to);
                    }
                    if (far < best.Far) best = (ox, oz, far);
                }
                ways.Add(new DungeonDoor(door, best.X, best.Z, best.Far));
            }
            return new DungeonPlan(theme, x0, z0, x1, z1, boxes, ways, (places ?? Array.Empty<MapPlace>()).ToArray());
        }

        /// <summary>Le plan de la zone <paramref name="zone"/> sans partie en cours (outil d'aperçu, tests) : <paramref name="zones"/>, les zones reliées.</summary>
        public static DungeonPlan? Of(ZoneDefinition zone, IReadOnlyList<ZoneDefinition> zones)
        {
            if (zone == null) throw new ArgumentNullException(nameof(zone));
            if (!zone.Underground || zone.Setup.Space == null) return null;
            return Of(zone.Setup.Space,
                zone.Doors.Select(d => new MapDoor(d.Id, d.Name, d.Building, M(d.Position.X.Raw), M(d.Position.Z.Raw), zones.Any(z => z.Id == d.To && !z.Sheltered), d.Kind, d.Water)),
                zone.Places.Select(p => new MapPlace(p.Id, p.Name, M(p.Min.X.Raw), M(p.Min.Z.Raw), M(p.Max.X.Raw), M(p.Max.Z.Raw))));
        }

        /// <summary>
        /// Le thème d'un dessous, d'après ses obstacles. Le fond de la mine (rivière et cristaux du Seuil entre des parois de grotte) est une grotte.
        /// </summary>
        public static DungeonTheme ThemeOf(IReadOnlyList<SpaceObstacle> obstacles)
        {
            if (obstacles == null || obstacles.Count == 0) return DungeonTheme.None;
            if (GalleryLooks.IsGallery(obstacles)) return DungeonTheme.Gallery;
            if (DrownedLooks.IsDrowned(obstacles)) return DungeonTheme.Drowned;
            if (SewerLooks.IsSewer(obstacles)) return DungeonTheme.Sewer;
            if (CryptLooks.IsCrypt(obstacles)) return DungeonTheme.Crypt;
            if (obstacles.Any(o => CaveLooks.PieceFor(o.Id) == CavePiece.Wall)) return DungeonTheme.Cave;
            return MineLooks.IsMine(obstacles) ? DungeonTheme.Mine : DungeonTheme.None;
        }

        /// <summary>Ce que l'enveloppe fait de l'obstacle <paramref name="id"/> de plus grand côté <paramref name="side"/> (m).</summary>
        public static DungeonSolid SolidOf(string id, double side)
        {
            CavePiece cave = CaveLooks.PieceFor(id);
            CryptPiece crypt = CryptLooks.PieceFor(id);
            SewerPiece sewer = SewerLooks.PieceFor(id);
            GalleryPiece gallery = GalleryLooks.PieceFor(id);
            DrownedPiece drowned = DrownedLooks.PieceFor(id);
            MinePiece mine = MineLooks.PieceFor(id);
            if (cave == CavePiece.Pool || mine == MinePiece.River || SewerLooks.IsWater(sewer) || DrownedLooks.IsWater(drowned)) return DungeonSolid.Water;
            if (gallery == GalleryPiece.Chasm) return DungeonSolid.Chasm;
            bool pillar = cave == CavePiece.Pillar || crypt == CryptPiece.Pillar || sewer == SewerPiece.Pillar || gallery == GalleryPiece.Pillar || drowned == DrownedPiece.Vault;
            if (pillar) return side < PillarMost ? DungeonSolid.Pillar : DungeonSolid.Wall;
            if (cave == CavePiece.Wall || crypt == CryptPiece.Wall || sewer == SewerPiece.Wall || gallery == GalleryPiece.Wall || mine == MinePiece.Wall
                || drowned == DrownedPiece.Wall || drowned == DrownedPiece.Rock) return DungeonSolid.Wall;
            return DungeonSolid.Prop;
        }

        /// <summary>Hauteur (m) de l'objet du kit posé sur l'obstacle <paramref name="id"/>, celle de sa fiche ; 0 : rien de connu.</summary>
        public static double HeightOf(string id)
        {
            CavePiece cave = CaveLooks.PieceFor(id);
            if (cave != CavePiece.None) return CaveLooks.HeightOf(cave);
            MinePiece mine = MineLooks.PieceFor(id);
            if (mine != MinePiece.None) return MineLooks.ModelHeightOf(mine);
            CryptPiece crypt = CryptLooks.PieceFor(id);
            if (crypt != CryptPiece.None) return CryptLooks.HeightOf(crypt);
            SewerPiece sewer = SewerLooks.PieceFor(id);
            if (sewer != SewerPiece.None) return SewerLooks.HeightOf(sewer);
            GalleryPiece gallery = GalleryLooks.PieceFor(id);
            if (gallery != GalleryPiece.None) return GalleryLooks.HeightOf(gallery);
            DrownedPiece drowned = DrownedLooks.PieceFor(id);
            return drowned != DrownedPiece.None ? DrownedLooks.HeightOf(drowned) : 0;
        }

        /// <summary>
        /// Distance signée (m) au bord de ce qui se marche, murs seuls comptés : négative dans l'aire, positive dans la roche (dehors ou dans une
        /// paroi). Les objets, l'eau et les piliers minces n'y sont pas.
        /// </summary>
        public double Rock(double x, double z)
        {
            double d = Math.Max(Math.Max(X0 - x, x - X1), Math.Max(Z0 - z, z - Z1));
            for (int i = 0; i < Walls.Count; i++) d = Math.Max(d, -Walls[i].Distance(x, z));
            return d;
        }

        /// <summary>Distance (m) à l'aire entière : nulle dedans.</summary>
        public double Outside(double x, double z)
        {
            double dx = Math.Max(Math.Max(X0 - x, x - X1), 0), dz = Math.Max(Math.Max(Z0 - z, z - Z1), 0);
            return Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Vrai si le segment ne croise aucune paroi (sur le plan ; <paramref name="ease"/> m de chaque paroi ne comptent pas).</summary>
        public bool Sees(double ax, double az, double bx, double bz, double ease = 0.05)
        {
            for (int i = 0; i < Walls.Count; i++)
                if (Crosses(Walls[i], ax, az, bx, bz, ease)) return false;
            return true;
        }

        internal static bool Crosses(in DungeonBox b, double ax, double az, double bx, double bz, double ease)
        {
            double t0 = 0, t1 = 1;
            return Clip(ax, bx - ax, b.X0 + ease, b.X1 - ease, ref t0, ref t1) && Clip(az, bz - az, b.Z0 + ease, b.Z1 - ease, ref t0, ref t1) && t1 - t0 > 1e-6;
        }

        private static bool Clip(double start, double delta, double lo, double hi, ref double t0, ref double t1)
        {
            if (hi <= lo) return false;
            if (Math.Abs(delta) < 1e-9) return start > lo && start < hi;
            double a = (lo - start) / delta, b = (hi - start) / delta;
            if (a > b) (a, b) = (b, a);
            if (a > t0) t0 = a;
            if (b < t1) t1 = b;
            return t0 < t1;
        }

        /// <summary>Les pans de mur : les quatre bords de l'aire et les flancs des parois, moins ce qu'une autre paroi cache.</summary>
        private static IReadOnlyList<DungeonEdge> EdgesOf(DungeonPlan p)
        {
            const double e = 1e-3;
            var edges = new List<DungeonEdge>();
            void Side(double ax, double az, double bx, double bz, double nx, double nz, double room, bool outer)
            {
                bool alongX = nx == 0;
                double lo = alongX ? Math.Max(ax, p.X0) : Math.Max(az, p.Z0), hi = alongX ? Math.Min(bx, p.X1) : Math.Min(bz, p.Z1), line = alongX ? az : ax;
                double beyond = line + (alongX ? nz : nx) * 0.01;
                if (!outer && (alongX ? beyond <= p.Z0 + e || beyond >= p.Z1 - e : beyond <= p.X0 + e || beyond >= p.X1 - e)) return;
                var cuts = new List<(double Lo, double Hi)>();
                foreach (DungeonBox w in p.Walls)
                    if (alongX ? beyond > w.Z0 && beyond < w.Z1 : beyond > w.X0 && beyond < w.X1) cuts.Add(alongX ? (w.X0, w.X1) : (w.Z0, w.Z1));
                cuts.Sort();
                double at = lo;
                void Add(double from, double to)
                {
                    if (to - from < 0.05) return;
                    edges.Add(alongX ? new DungeonEdge(from, line, to, line, nx, nz, room, outer) : new DungeonEdge(line, from, line, to, nx, nz, room, outer));
                }
                foreach ((double cl, double ch) in cuts)
                {
                    if (cl > at) Add(at, Math.Min(cl, hi));
                    at = Math.Max(at, ch);
                    if (at >= hi) break;
                }
                if (at < hi) Add(at, hi);
            }
            const double far = 5.0;
            Side(p.X0, p.Z0, p.X1, p.Z0, 0, 1, far, true);
            Side(p.X0, p.Z1, p.X1, p.Z1, 0, -1, far, true);
            Side(p.X0, p.Z0, p.X0, p.Z1, 1, 0, far, true);
            Side(p.X1, p.Z0, p.X1, p.Z1, -1, 0, far, true);
            foreach (DungeonBox w in p.Walls)
            {
                double deepX = Math.Max(0, Math.Min(1.4, w.Width / 2 - 0.2)), deepZ = Math.Max(0, Math.Min(1.4, w.Depth / 2 - 0.2));
                Side(w.X0, w.Z0, w.X1, w.Z0, 0, -1, deepZ, false);
                Side(w.X0, w.Z1, w.X1, w.Z1, 0, 1, deepZ, false);
                Side(w.X0, w.Z0, w.X0, w.Z1, -1, 0, deepX, false);
                Side(w.X1, w.Z0, w.X1, w.Z1, 1, 0, deepX, false);
            }
            return edges;
        }

        private static double M(long raw) => raw / 10000.0;
    }
}
