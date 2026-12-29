using System;
using System.Collections.Generic;
using System.Linq;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.28.0 : l'enveloppe d'un dessous : murs, voûte, sol et ce qui les borde, en maillages prêts à poser, lumière cuite comprise. Calcul pur (sans
    /// Unity, sans hasard), fait sur un fil de calcul pendant le chargement. Affichage seulement : l'aire, les obstacles et les portes sont lus, jamais
    /// changés, et rien n'est posé dans l'aire praticable entre 8 cm et 2 m.
    /// </summary>
    public sealed class DungeonShell
    {
        /// <summary>Côté (m) d'un morceau : assez petit pour la limite de huit lumières par objet, assez grand pour rester sous 60 dessins.</summary>
        public const double PieceSide = 12.0;

        /// <summary>Ce qu'un dessous peut coûter : morceaux (un dessin chacun) et triangles.</summary>
        public const int MostPieces = 60, MostTriangles = 120000;

        private DungeonShell(DungeonPlan plan, IReadOnlyList<DungeonLamp> lamps, DungeonStyle style, IReadOnlyList<ShellPiece> pieces, DungeonRoom room)
        {
            Plan = plan;
            Lamps = lamps;
            Style = style;
            Pieces = pieces;
            Room = room;
        }

        public DungeonPlan Plan { get; }
        public IReadOnlyList<DungeonLamp> Lamps { get; }
        public DungeonStyle Style { get; }
        public IReadOnlyList<ShellPiece> Pieces { get; }
        /// <summary>Le vide de la salle, pour que la caméra n'en sorte jamais.</summary>
        public DungeonRoom Room { get; }
        public int Triangles => Pieces.Sum(p => p.Triangles.Length / 3);
        public int Vertices => Pieces.Sum(p => p.VertexCount);

        public static DungeonShell Build(DungeonPlan plan)
        {
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            IReadOnlyList<DungeonLamp> lamps = DungeonLamps.For(plan);
            DungeonStyle style = DungeonStyle.Of(plan.Theme);
            DungeonForm form = DungeonForm.Of(plan, lamps);
            var b = new ShellBuilder();
            form.Raise(b);
            form.Pave(b, plan.Theme == DungeonTheme.Crypt || plan.Theme == DungeonTheme.Sewer);
            var bake = new DungeonBake(plan, form, lamps, style);
            bake.Light(b);
            List<ShellPiece> pieces = b.Split(plan.X0 - DungeonForm.Reach, plan.Z0 - DungeonForm.Reach, PieceSide);
            foreach (DungeonBox p in plan.Pillars)
            {
                var one = new ShellBuilder();
                form.Pillar(one, p);
                bake.Light(one);
                pieces.Add(one.Whole("Pilier (" + p.Id + ")", p.Id));
            }
            return new DungeonShell(plan, lamps, style, pieces, new DungeonRoom(plan, form));
        }

        /// <summary>
        /// L'enveloppe dessine-t-elle elle-même l'obstacle <paramref name="id"/> (paroi, pilier) ? Le modèle du kit n'est alors pas posé.
        /// </summary>
        public bool Draws(string id)
        {
            foreach (DungeonBox b in Plan.Boxes)
                if (b.Id == id) return b.Kind == DungeonSolid.Wall || b.Kind == DungeonSolid.Pillar;
            return false;
        }

        /// <summary>
        /// Une place d'où l'on voit <paramref name="place"/> : son milieu, ou le point praticable le plus proche s'il tombe dans une paroi (les photos de
        /// contrôle prises au milieu d'un lieu sont dans la roche pour cinq lieux).
        /// </summary>
        public (double X, double Z) Lookout(MapPlace place)
        {
            if (place == null) throw new ArgumentNullException(nameof(place));
            (double X, double Z) best = (place.CenterX, place.CenterZ);
            double far = double.MaxValue;
            for (double x = Math.Max(Plan.X0, place.MinX) + 1; x < Math.Min(Plan.X1, place.MaxX); x += 0.5)
                for (double z = Math.Max(Plan.Z0, place.MinZ) + 1; z < Math.Min(Plan.Z1, place.MaxZ); z += 0.5)
                {
                    if (Plan.Rock(x, z) > -1.2 || Plan.Boxes.Any(b => b.Kind != DungeonSolid.Wall && b.Distance(x, z) < 0.7)) continue;
                    double d = (x - place.CenterX) * (x - place.CenterX) + (z - place.CenterZ) * (z - place.CenterZ);
                    if (d >= far) continue;
                    far = d;
                    best = (x, z);
                }
            return best;
        }
    }

    /// <summary>
    /// V3.28.0 : le vide d'un dessous, sur une grille de 50 cm : distance au mur et hauteur de la voûte. La caméra avance derrière le héros tant que ce vide
    /// la contient : elle ne passe ni un mur, ni la voûte, et la distance rendue change sans à-coup quand on marche.
    /// </summary>
    public sealed class DungeonRoom
    {
        private const double Cell = 0.5, Step = 0.2;

        /// <summary>Place (m) gardée entre la caméra et la roche.</summary>
        public const double Margin = 0.35;

        private readonly int _nx, _nz;
        private readonly double _x0, _z0;
        private readonly float[] _wall, _roof;

        internal DungeonRoom(DungeonPlan plan, DungeonForm form)
        {
            _x0 = plan.X0 - 3;
            _z0 = plan.Z0 - 3;
            _nx = (int)Math.Round((plan.X1 - plan.X0 + 6) / Cell) + 1;
            _nz = (int)Math.Round((plan.Z1 - plan.Z0 + 6) / Cell) + 1;
            _wall = new float[_nx * _nz];
            _roof = new float[_nx * _nz];
            for (int k = 0; k < _nz; k++)
                for (int i = 0; i < _nx; i++)
                {
                    double x = _x0 + i * Cell, z = _z0 + k * Cell;
                    // Jamais derrière le bord de l'aire de plus d'un pas : là commencent les gravats et les pierres.
                    double wall = Math.Max(form.Wall(x, z), plan.Outside(x, z) - 0.5);
                    _wall[k * _nx + i] = (float)Math.Max(wall, plan.Rock(x, z) > 0 && plan.Outside(x, z) <= 0 ? plan.Rock(x, z) : -99);
                    _roof[k * _nx + i] = (float)form.Ceiling(x, z);
                }
        }

        private double Read(float[] grid, double x, double z)
        {
            double gx = Math.Max(0, Math.Min(_nx - 1.001, (x - _x0) / Cell)), gz = Math.Max(0, Math.Min(_nz - 1.001, (z - _z0) / Cell));
            int i = (int)gx, k = (int)gz;
            double fx = gx - i, fz = gz - k;
            return DungeonNoise.Mix(DungeonNoise.Mix(grid[k * _nx + i], grid[k * _nx + i + 1], fx), DungeonNoise.Mix(grid[(k + 1) * _nx + i], grid[(k + 1) * _nx + i + 1], fx), fz);
        }

        /// <summary>Hauteur de la voûte (m).</summary>
        public double Roof(double x, double z) => Read(_roof, x, z);

        /// <summary>Place libre (m) autour du point : au mur, à la voûte ; négative dans la roche.</summary>
        public double Free(double x, double y, double z) => Math.Min(-Read(_wall, x, z), Read(_roof, x, z) - 0.25 - y);

        /// <summary>
        /// Distance libre (m) derrière <paramref name="target"/> dans la direction <paramref name="direction"/> (longueur 1), au plus
        /// <paramref name="most"/>. Sans allocation : un pas tous les 20 cm, le dernier affiné, pour une distance continue.
        /// </summary>
        public double Clear((double X, double Y, double Z) target, (double X, double Y, double Z) direction, double most)
        {
            double before = Free(target.X, target.Y, target.Z) - Margin, at = 0;
            if (before <= 0)
            {
                // Dos au mur : la place qui reste, d'autant plus courte que l'on va vers la roche.
                before = 1e-3;
            }
            while (at < most)
            {
                double next = Math.Min(most, at + Step), free = Free(target.X + direction.X * next, target.Y + direction.Y * next, target.Z + direction.Z * next) - Margin;
                if (free < 0) return at + (next - at) * (before / (before - free));
                before = Math.Max(free, 1e-6);
                at = next;
            }
            return most;
        }
    }
}
