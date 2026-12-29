using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>V3.25.7 : les plans de la cérémonie.</summary>
    public enum WeddingFrame
    {
        None,

        /// <summary>Dame Brunehilde marche vers la caméra, qui recule devant elle.</summary>
        Procession,

        /// <summary>Elle tourne devant l'officine, puis entre sur le parvis.</summary>
        Turn,

        /// <summary>Thibaut et les deux places vides.</summary>
        Bench,
        Couple,
        Him,
        Her,
        Kiss,
    }

    /// <summary>Une chose haute entre la caméra et les visages : son contour au sol (m) et sa hauteur.</summary>
    public readonly struct FilmWall
    {
        public FilmWall(string id, IReadOnlyList<(double X, double Z)> points, double height)
        {
            Id = id;
            Points = points;
            Height = height;
            _minX = _minZ = double.MaxValue;
            _maxX = _maxZ = double.MinValue;
            foreach ((double x, double z) in points)
            {
                _minX = Math.Min(_minX, x);
                _maxX = Math.Max(_maxX, x);
                _minZ = Math.Min(_minZ, z);
                _maxZ = Math.Max(_maxZ, z);
            }
        }

        private readonly double _minX, _maxX, _minZ, _maxZ;

        /// <summary>Le point est-il dans le contour, ou à moins de <paramref name="margin"/> m de lui ?</summary>
        public bool Near(double x, double z, double margin) =>
            x > _minX - margin && x < _maxX + margin && z > _minZ - margin && z < _maxZ + margin && StyleRules.InsideDistance(x, z, Points) > -margin;

        public string Id { get; }
        public IReadOnlyList<(double X, double Z)> Points { get; }
        public double Height { get; }
    }

    /// <summary>Où se tient la caméra (m, hauteur dans le monde), où elle regarde (degrés ; tangage positif vers le bas), son champ vertical.</summary>
    public readonly struct FilmShot
    {
        public FilmShot(double x, double y, double z, double yaw, double pitch, double fov)
        {
            X = x;
            Y = y;
            Z = z;
            Yaw = yaw;
            Pitch = pitch;
            Fov = fov;
        }

        public double X { get; }
        public double Y { get; }
        public double Z { get; }
        public double Yaw { get; }
        public double Pitch { get; }
        public double Fov { get; }

        /// <summary>Où tombe un point à l'écran : part de la largeur et de la hauteur depuis le coin en haut à gauche ; <c>Depth</c> ≤ 0 : derrière.</summary>
        public (double X, double Y, double Depth) Project(double x, double y, double z, double aspect)
        {
            double a = Yaw * Math.PI / 180, p = Pitch * Math.PI / 180, dx = x - X, dy = y - Y, dz = z - Z;
            double right = dx * Math.Cos(a) - dz * Math.Sin(a), ahead = dx * Math.Sin(a) + dz * Math.Cos(a);
            double depth = ahead * Math.Cos(p) - dy * Math.Sin(p), up = dy * Math.Cos(p) + ahead * Math.Sin(p), half = Math.Tan(Fov * Math.PI / 360);
            return (0.5 + right / (depth * half * aspect) / 2, 0.5 - up / (depth * half) / 2, depth);
        }
    }

    /// <summary>Ce que la mise en scène sait du parvis à cette image. Places en mètres du monde.</summary>
    public sealed class FilmStage
    {
        public (double X, double Z) Bride, Groom, Bench;

        /// <summary>Tous ceux qui se tiennent là et peuvent cacher un visage : invités, témoin, frère Anselme, héros, compagnons ; pas les mariés.</summary>
        public readonly List<(double X, double Z)> People = new List<(double X, double Z)>();

        /// <summary>Bâtiments, étals, panneau, mâts, arche, table.</summary>
        public IReadOnlyList<FilmWall> Walls = Array.Empty<FilmWall>();

        /// <summary>Hauteur du sol affiché.</summary>
        public Func<double, double, double> Ground = (_, __) => 0;
    }

    /// <summary>
    /// V3.25.7 (essai du 29 décembre 2026 : « le joueur est à 15 m, derrière le puits, et ne voit que des toits ») : la caméra de la cérémonie. Pour chaque
    /// réplique, un plan rapproché à hauteur d'épaule, choisi parmi quelques places : la première d'où rien ne cache les visages, tous au-dessus du panneau de
    /// dialogue. Un plan se coupe sur le suivant ; la caméra vient et repart en douceur. Le joueur garde toujours la main : tourner la vue ou
    /// fermer le dialogue la lui rend aussitôt, et il garde alors sa vue jusqu'à la fin de la cérémonie. Sans Unity ; affichage seulement.
    /// </summary>
    public sealed class WeddingFilm
    {
        /// <summary>Hauteur (m) des yeux et de la tête d'un adulte, demi-largeur d'un corps.</summary>
        public const double Eyes = 1.6, Head = 1.88, Body = 0.27;

        /// <summary>Durée (s) pour venir, pour repartir après « Vive les mariés ! », et pour rendre la main.</summary>
        public const double InSeconds = 0.9, OutSeconds = 1.4, HandBackSeconds = 0.25;

        /// <summary>Un plan caché attend au moins cela (s) avant d'en changer : jamais de coupes en rafale.</summary>
        public const double LeastSeconds = 1.6;

        /// <summary>Haut des visages voulu, et plus bas permis (part de la hauteur de l'écran) : le panneau à trois réponses commence à 0,62.</summary>
        public const double FaceLine = 0.34, FaceFloor = 0.58;

        private static readonly (double X, double Z, double Height, double Fov)[] Couples =
        {
            // De la chapelle, par-dessous l'arche : les deux visages, et toute la noce derrière.
            (-1102.95, -40.75, 1.62, 40), (-1103.3, -41.3, 1.65, 38), (-1106.1, -39.75, 1.6, 42), (-1106.9, -34.9, 1.7, 42), (-1100.9, -35.1, 1.7, 45), (-1100.6, -33.4, 1.75, 45),
            (-1102.6, -34.9, 1.75, 48),
        };

        private static readonly (double X, double Z, double Height, double Fov)[] Hims =
        {
            (-1105.55, -35.1, 1.6, 34), (-1105.2, -34.95, 1.62, 34), (-1106.4, -35.0, 1.62, 28), (-1102.95, -40.75, 1.6, 24), (-1103.3, -41.3, 1.6, 22), (-1106.9, -34.4, 1.65, 26),
        };

        private static readonly (double X, double Z, double Height, double Fov)[] Hers =
        {
            (-1102.05, -35.05, 1.6, 34), (-1102.4, -35.0, 1.62, 34), (-1101.2, -35.0, 1.62, 28), (-1102.95, -40.75, 1.6, 24), (-1103.3, -41.3, 1.6, 22), (-1100.6, -34.6, 1.65, 26),
        };

        private static readonly (double X, double Z, double Height, double Fov)[] Benches =
        {
            (-1102.55, -35.7, 1.6, 45), (-1106.9, -35.9, 1.6, 45), (-1107.4, -34.9, 1.6, 42), (-1103.4, -35.75, 1.65, 50), (-1105.9, -36.3, 1.65, 50),
        };

        private static readonly (double X, double Z, double Height, double Fov)[] Turns =
        {
            (-1106.0, -36.4, 1.6, 42), (-1106.7, -36.9, 1.6, 48), (-1106.3, -40.7, 1.6, 45), (-1112.2, -40.2, 1.65, 45), (-1105.9, -35.2, 1.7, 36),
        };

        /// <summary>Écarts (m) essayés de part et d'autre du chemin de la mariée, devant elle.</summary>
        private static readonly double[] Sides = { 0.35, -0.7, -1.2 };

        private const double Lead = 4.4, LastDolly = -1106.5;

        /// <summary>Le plan de la réplique <paramref name="node"/> ; <paramref name="brideX"/> : où est montrée la mariée.</summary>
        public static WeddingFrame FrameOf(string? node, double brideX)
        {
            switch (node)
            {
                case WeddingLooks.EntranceNode:
                case WeddingLooks.ArmNode:
                case WeddingLooks.WaitNode: return brideX < -1110.4 ? WeddingFrame.Procession : brideX < -1107.3 ? WeddingFrame.Turn : WeddingFrame.Couple;
                case WeddingLooks.PlacesNode: return WeddingFrame.Bench;
                case WeddingLooks.HisNode: return WeddingFrame.Him;
                case WeddingLooks.HersNode: return WeddingFrame.Her;
                case WeddingLooks.EndNode: return WeddingFrame.Kiss;
                default: return WeddingLooks.MomentOf(false, node) == WeddingMoment.Vows ? WeddingFrame.Couple : WeddingFrame.None;
            }
        }

        /// <summary>Places de caméra essayées pour un plan.</summary>
        public static int Places(WeddingFrame frame) => frame == WeddingFrame.Procession ? Sides.Length : frame == WeddingFrame.None ? 0 : Table(frame).Length;

        private static (double X, double Z, double Height, double Fov)[] Table(WeddingFrame frame) =>
            frame == WeddingFrame.Him ? Hims : frame == WeddingFrame.Her ? Hers : frame == WeddingFrame.Bench ? Benches : frame == WeddingFrame.Turn ? Turns : Couples;

        /// <summary>Le plan <paramref name="frame"/> vu de sa place <paramref name="place"/> : cadré sur les visages, au-dessus du panneau.</summary>
        public static FilmShot Compose(WeddingFrame frame, int place, FilmStage stage)
        {
            if (stage is null) throw new ArgumentNullException(nameof(stage));
            (double x, double z, double height, double fov) = frame == WeddingFrame.Procession
                ? (Math.Min(stage.Bride.X + Lead, LastDolly), stage.Bride.Z + Sides[place], 1.55, 44.0) : Table(frame)[place];
            (double fx, double fz) = Subject(frame, stage);
            double y = stage.Ground(x, z) + height, face = stage.Ground(fx, fz) + Eyes, distance = Math.Sqrt((fx - x) * (fx - x) + (fz - z) * (fz - z));
            double rise = Math.Atan2(face - y, Math.Max(0.1, distance)), lift = Math.Atan((0.5 - FaceLine) * 2 * Math.Tan(fov * Math.PI / 360));
            return new FilmShot(x, y, z, StyleRules.FaceYaw(x, z, fx, fz), (lift - rise) * 180 / Math.PI, fov);
        }

        /// <summary>Le milieu de ce que l'on cadre.</summary>
        private static (double X, double Z) Subject(WeddingFrame frame, FilmStage s)
        {
            switch (frame)
            {
                case WeddingFrame.Procession:
                case WeddingFrame.Turn:
                case WeddingFrame.Her: return s.Bride;
                case WeddingFrame.Him: return s.Groom;
                case WeddingFrame.Bench: return s.Bench;
                default: return ((s.Bride.X + s.Groom.X) / 2, (s.Bride.Z + s.Groom.Z) / 2);
            }
        }

        /// <summary>
        /// Rien ne cache les visages : ni mur, étal, panneau ou poteau, ni quelqu'un ; personne collé à l'objectif ; les deux mariés côte à côte à l'image,
        /// pas l'un derrière l'autre ; tous les visages dans l'image, au-dessus du panneau.
        /// </summary>
        public static bool Clear(WeddingFrame frame, FilmShot shot, FilmStage stage)
        {
            if (stage is null) throw new ArgumentNullException(nameof(stage));
            bool both = frame == WeddingFrame.Couple || frame == WeddingFrame.Kiss;
            double floor = stage.Ground(shot.X, shot.Z);
            foreach (FilmWall w in stage.Walls)
                if (w.Height > shot.Y - floor - 0.3 && w.Near(shot.X, shot.Z, 0.3)) return false;
            foreach ((double px, double pz) in stage.People) if (InTheWay(shot, px, pz)) return false;
            if (frame != WeddingFrame.Bench)
            {
                if (frame != WeddingFrame.Him && !both && InTheWay(shot, stage.Groom.X, stage.Groom.Z)) return false;
                if (frame == WeddingFrame.Him && InTheWay(shot, stage.Bride.X, stage.Bride.Z)) return false;
            }
            if (both)
            {
                if (!See(shot, stage.Bride, stage, stage.Groom) || !See(shot, stage.Groom, stage, stage.Bride)) return false;
                double a = StyleRules.FaceYaw(shot.X, shot.Z, stage.Bride.X, stage.Bride.Z), b = StyleRules.FaceYaw(shot.X, shot.Z, stage.Groom.X, stage.Groom.Z);
                return Math.Abs(Locomotion.Wrap(a - b)) > (frame == WeddingFrame.Kiss ? 3.5 : 6);
            }
            return See(shot, Subject(frame, stage), stage, frame == WeddingFrame.Him ? stage.Bride : frame == WeddingFrame.Bench ? ((double, double)?)null : stage.Groom);
        }

        /// <summary>Trop près de l'objectif, et devant lui : une épaule floue en travers de l'image.</summary>
        private static bool InTheWay(FilmShot shot, double x, double z)
        {
            double dx = x - shot.X, dz = z - shot.Z, d = Math.Sqrt(dx * dx + dz * dz);
            if (d < 0.45) return true;
            return d < 1.6 && Math.Abs(Locomotion.Wrap(StyleRules.FaceYaw(shot.X, shot.Z, x, z) - shot.Yaw)) < shot.Fov * 0.9 + Math.Asin(Math.Min(1, Body / d)) * 180 / Math.PI - 6;
        }

        private static bool See(FilmShot shot, (double X, double Z) who, FilmStage stage, (double X, double Z)? beside)
        {
            double face = stage.Ground(who.X, who.Z) + Eyes;
            (double sx, double sy, double depth) = shot.Project(who.X, face, who.Z, 4 / 3.0);   // le plus étroit des écrans
            if (depth < 0.8 || sx < 0.06 || sx > 0.94 || sy < 0.1 || sy > FaceFloor) return false;
            double dx = who.X - shot.X, dz = who.Z - shot.Z, length = Math.Sqrt(dx * dx + dz * dz);
            for (double d = 0.1; d < length - 0.35; d += 0.1)
            {
                double t = d / length, x = shot.X + dx * t, z = shot.Z + dz * t, y = shot.Y + (face - shot.Y) * t - stage.Ground(x, z);
                foreach (FilmWall w in stage.Walls) if (y < w.Height && w.Near(x, z, 0.1)) return false;
                if (y > Head) continue;
                foreach ((double px, double pz) in stage.People) if ((px - x) * (px - x) + (pz - z) * (pz - z) < Body * Body) return false;
                if (beside is (double bx, double bz) && (bx - x) * (bx - x) + (bz - z) * (bz - z) < 0.2 * 0.2) return false;
            }
            return true;
        }

        /// <summary>La première place dégagée du plan, ou −1.</summary>
        public static int Choose(WeddingFrame frame, FilmStage stage)
        {
            for (int i = 0; i < Places(frame); i++) if (Clear(frame, Compose(frame, i, stage), stage)) return i;
            return -1;
        }

        // --- Le film en cours ---------------------------------------------------------------------------------------------------------------

        private WeddingFrame _frame;
        private int _place = -1;
        private double _age, _weight, _out = HandBackSeconds, _sinceLook;
        private FilmShot _shot;
        private bool _ended;

        /// <summary>Le joueur a repris sa vue : elle reste à lui jusqu'à la fin de cette cérémonie.</summary>
        public bool Released { get; private set; }

        /// <summary>Part du film dans l'image : 0, la vue du joueur ; 1, le plan. Départ et arrivée adoucis.</summary>
        public double Weight => _weight * _weight * (3 - 2 * _weight);

        public FilmShot Shot => _shot;
        public WeddingFrame Frame => _frame;

        /// <summary>
        /// Avance d'une image. <paramref name="node"/> : réplique de la cérémonie, ou vide ; <paramref name="turned"/> : le joueur a tourné la vue à cette
        /// image ; <paramref name="stage"/> n'est lu que pendant la cérémonie.
        /// </summary>
        public void Update(double deltaTime, string? node, bool turned, FilmStage stage)
        {
            if (stage is null) throw new ArgumentNullException(nameof(stage));
            WeddingFrame wanted = FrameOf(node, stage.Bride.X);
            if (wanted == WeddingFrame.None)
            {
                // Fini (« Vive les mariés ! ») : on revient en douceur ; fermé plus tôt : la main tout de suite.
                if (_frame != WeddingFrame.None) _out = _ended && !Released ? OutSeconds : HandBackSeconds;
                if (turned) _out = HandBackSeconds;
                _frame = WeddingFrame.None;
                _place = -1;
                Released = _ended = false;
                Fade(-deltaTime / _out);
                return;
            }
            _ended = wanted == WeddingFrame.Kiss;
            if (turned) Released = true;
            if (Released)
            {
                _frame = wanted;
                Fade(-deltaTime / HandBackSeconds);
                return;
            }
            _age += Math.Max(0, deltaTime);
            _sinceLook += Math.Max(0, deltaTime);
            if (wanted != _frame || _place < 0 || _sinceLook >= 0.4)
            {
                _sinceLook = 0;
                bool cut = wanted != _frame || _place < 0;
                if (cut || (_age >= LeastSeconds && !Clear(wanted, Compose(wanted, _place, stage), stage)))
                {
                    int place = Choose(wanted, stage);
                    if (cut || place >= 0)
                    {
                        if (place != _place || cut) _age = 0;
                        _place = place;
                    }
                }
                _frame = wanted;
            }
            // Aucune place dégagée : plutôt la vue du joueur qu'un dos en gros plan.
            if (_place < 0)
            {
                Fade(-deltaTime / InSeconds);
                return;
            }
            _shot = Compose(_frame, _place, stage);
            Fade(deltaTime / InSeconds);
        }

        /// <summary>Partie quittée, photo : la vue du joueur, sans transition.</summary>
        public void Stop()
        {
            _frame = WeddingFrame.None;
            _place = -1;
            _weight = 0;
            Released = _ended = false;
        }

        private void Fade(double step)
        {
            if (!double.IsNaN(step)) _weight = Math.Max(0, Math.Min(1, _weight + step));
        }

        // --- Le décor vu de la caméra ---------------------------------------------------------------------------------------------------------

        /// <summary>Ce qui se dresse sur le parvis pour la noce, avec sa hauteur ; <paramref name="more"/> : bâtiments, étals et panneau du Bourg.</summary>
        public static IReadOnlyList<FilmWall> Scenery(bool bell, IEnumerable<FilmWall> more)
        {
            var list = new List<FilmWall>(more ?? Array.Empty<FilmWall>());
            foreach (WeddingPiece p in WeddingLooks.Pieces(bell))
            {
                double height = p.Id.StartsWith("banc", StringComparison.Ordinal) ? 0.5 : p.Id == "table" ? 1.6 : p.Id == "tonneau" ? 1.2 : p.Id == "marmite" ? 0.5 : 3;
                double a = p.Yaw * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a), w = p.Width / 2, d = p.Depth / 2;
                (double, double) At(double u, double v) => (p.X + u * c + v * s, p.Z - u * s + v * c);
                list.Add(new FilmWall(p.Id, new[] { At(-w, -d), At(w, -d), At(w, d), At(-w, d) }, height));
            }
            return list;
        }
    }
}
