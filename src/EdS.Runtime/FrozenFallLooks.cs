using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.23.15 : le maillage de glace d'une chute gelée (<see cref="FrozenFallLooks.Mesh"/>), en mètres : sommets (y : au-dessus du pied de
    /// la chute), triangles (faces vers l'extérieur), et les bornes de ses parties : le rideau de glace (sommets de 0 à <see cref="CurtainEnd"/>,
    /// face avant puis face arrière), les colonnes (de <see cref="CurtainEnd"/> à <see cref="ColumnsEnd"/>, anneaux de
    /// <see cref="FrozenFallLooks.Sides"/> sommets) et le dôme de glace du pied (le reste).
    /// </summary>
    public sealed class FrozenFallMesh
    {
        public FrozenFallMesh(IReadOnlyList<(double X, double Y, double Z)> vertices, IReadOnlyList<int> triangles, int curtainEnd, int columnsEnd)
        {
            Vertices = vertices;
            Triangles = triangles;
            CurtainEnd = curtainEnd;
            ColumnsEnd = columnsEnd;
        }

        public IReadOnlyList<(double X, double Y, double Z)> Vertices { get; }
        public IReadOnlyList<int> Triangles { get; }
        public int CurtainEnd { get; }
        public int ColumnsEnd { get; }
        public bool IsEmpty => Vertices.Count == 0;
    }

    /// <summary>
    /// V3.23.15 (essai en jeu du 17 décembre 2026 vers 23 h 30, sauvegarde « cascade » : « la chute d'eau coule normalement, rien n'est
    /// gelé ») : le gel du V3.15.7 ne faisait que figer la texture, éteindre brume et grondement et bleuir à peine une nappe déjà blanche ; à
    /// l'image, la chute restait une nappe d'eau transparente. Une chute prise par la glace se voit maintenant à sa forme : un <b>rideau de
    /// glace opaque</b> (la nappe, éclairée, bleu très pâle) remplace la nappe d'eau dès <see cref="CurtainFrom"/>, des <b>colonnes de
    /// glace</b> pendent de la lèvre le long de l'arc (elles s'allongent pendant que le lac gèle, du 1er au 7 décembre) et un <b>dôme de
    /// glace</b> se forme au pied. Même règle pour le <b>rideau d'eau de la grotte</b>, vu de dedans (<see cref="CaveCurtain"/>) : c'est la
    /// même chute. Formes simples faites par le code, aucun achat ; affichage seulement, déterministe (aucun hasard).
    /// </summary>
    public static class FrozenFallLooks
    {
        /// <summary>À partir de ce gel (<see cref="WaterfallLooks.Freeze"/>), le rideau de glace remplace la nappe d'eau.</summary>
        public const double CurtainFrom = 0.5;

        /// <summary>Le gel est arrondi à ce pas avant de refaire le maillage (il change à la minute pendant la formation).</summary>
        public const double Step = 0.05;

        /// <summary>Couleur de la glace (bleu très pâle) et son poli.</summary>
        public const double R = 0.80, G = 0.90, B = 0.97, Smoothness = 0.75;

        /// <summary>Sommets par anneau de colonne.</summary>
        public const int Sides = 6;

        /// <summary>Les colonnes : en avant de la nappe (m), rayon le plus fin et le plus gros (m), part la plus courte de l'arc.</summary>
        public const double Front = 0.08, RadiusMin = 0.16, RadiusMax = 0.42, LengthMin = 0.35;

        /// <summary>Le dôme du pied : rayon en part de la largeur du pied, hauteur (m) une fois gelé, côtés et anneaux.</summary>
        public const double MoundShare = 0.55, MoundHeight = 1.1;

        public const int MoundSides = 10, MoundRings = 4;

        /// <summary>Le rideau de la grotte : largeur (m), avancée de son pied (m), recul de sa lèvre hors de la grotte (m).</summary>
        public const double CaveWidth = 5.0, CaveReach = 0.6, CaveBack = 1.4;

        /// <summary>
        /// La nappe d'eau se montre : gel, arrondi au <see cref="Step"/> (<see cref="Stepped"/>), sous <see cref="CurtainFrom"/>. Relecture
        /// indépendante de la PR #387 : la chute du dehors (gel arrondi) et le rideau de la grotte (gel brut) basculaient à des seuils
        /// différents entre 0,475 et 0,5 ; l'arrondi est fait ici, une fois pour tous.
        /// </summary>
        public static bool WaterShown(double freeze) => Stepped(freeze) < CurtainFrom;

        /// <summary>Le rideau de glace se montre (gel d'au moins <see cref="CurtainFrom"/>).</summary>
        public static bool CurtainShown(double freeze) => !WaterShown(freeze);

        /// <summary>Le gel arrondi au <see cref="Step"/> (borné de 0 à 1, NaN = 0).</summary>
        public static double Stepped(double freeze) => Math.Round(WaterfallLooks.Freeze(freeze) / Step) * Step;

        /// <summary>
        /// La glace du dehors (0 à 1) pour la saison réelle <paramref name="state"/> (null : sans date), même à l'abri ; 0 dans l'Envers
        /// (<paramref name="envers"/>, sans saisons). Une seule règle pour le solo (<see cref="AdventureSession.OutsideIce"/>) et le réseau
        /// (saison du serveur) : relecture indépendante de la PR #387.
        /// </summary>
        public static float OutsideIce(EdS.Domain.Time.SeasonState? state, bool envers) =>
            envers || !(state is EdS.Domain.Time.SeasonState s) ? 0f : SeasonLook.Of(s).Ice;

        /// <summary>Colonnes de glace selon la machine.</summary>
        public static int Columns(DeviceTier tier) => tier == DeviceTier.Phone ? 4 : tier == DeviceTier.Modest ? 6 : 9;

        /// <summary>
        /// Le rideau d'eau d'une porte de la grotte de la cascade, en chute : sa lèvre en haut du mur (<paramref name="height"/>), à
        /// <see cref="CaveBack"/> m hors de la grotte, retombant vers l'intérieur (les colonnes du côté de qui regarde depuis la grotte).
        /// (<paramref name="outX"/>, <paramref name="outZ"/>) : le sens qui sort de la grotte (unitaire).
        /// </summary>
        public static Waterfall CaveCurtain(string door, double x, double z, double outX, double outZ, double height)
        {
            if (door is null) throw new ArgumentNullException(nameof(door));
            if (!(height > 0)) throw new ArgumentOutOfRangeException(nameof(height));
            return new Waterfall(door, "", x + outX * CaveBack, z + outZ * CaveBack, -outX, -outZ, CaveWidth, height, 0, CaveReach);
        }

        private static double Frac(double v) => v - Math.Floor(v);

        /// <summary>
        /// La glace de la chute <paramref name="fall"/> au gel <paramref name="freeze"/> (arrondi par <see cref="Stepped"/>) : vide sans gel ;
        /// colonnes (<paramref name="columns"/>, de 0 à 32) qui pendent de la face de la falaise le long de l'arc de la nappe, longues d'une
        /// part de l'arc qui croît avec le gel ; rideau de glace (la nappe de <paramref name="segments"/> rangs, deux faces) à partir de
        /// <see cref="CurtainFrom"/> ; dôme du pied si <paramref name="mound"/>, haut selon le gel.
        /// </summary>
        public static FrozenFallMesh Mesh(Waterfall fall, int segments, int columns, double freeze, bool mound)
        {
            if (segments < 2 || segments > 64) throw new ArgumentOutOfRangeException(nameof(segments));
            if (columns < 0 || columns > 32) throw new ArgumentOutOfRangeException(nameof(columns));
            double f = Stepped(freeze);
            var vertices = new List<(double X, double Y, double Z)>();
            var triangles = new List<int>();
            if (f <= 0) return new FrozenFallMesh(vertices, triangles, 0, 0);

            // Le rideau : la nappe, face avant (vers le large) puis face arrière (sommets à part : chaque face a sa normale).
            if (f >= CurtainFrom)
            {
                IReadOnlyList<WaterfallVertex> sheet = WaterfallLooks.Sheet(fall, segments);
                IReadOnlyList<int> faces = WaterfallLooks.Triangles(segments);
                foreach (WaterfallVertex v in sheet) vertices.Add((v.X, v.Y, v.Z));
                foreach (WaterfallVertex v in sheet) vertices.Add((v.X, v.Y, v.Z));
                int n = sheet.Count;
                for (int i = 0; i < faces.Count; i += 3)
                {
                    triangles.Add(faces[i]);   // face avant : l'ordre inverse de la nappe (dont la normale regarde la falaise)
                    triangles.Add(faces[i + 2]);
                    triangles.Add(faces[i + 1]);
                    triangles.Add(n + faces[i]);   // face arrière
                    triangles.Add(n + faces[i + 1]);
                    triangles.Add(n + faces[i + 2]);
                }
            }
            int curtainEnd = vertices.Count;

            // Les colonnes : de la face (t0) vers le pied, le long de l'arc ; anneaux horizontaux qui s'affinent jusqu'à la pointe.
            double ax = -fall.OutZ, az = fall.OutX;
            double span = fall.Inset + fall.Reach;
            double t0 = span > 0 ? fall.Inset / span : 0;
            for (int k = 0; k < columns; k++)
            {
                double across = -0.85 + 1.7 * (k + 0.5) / columns + (Frac(k * 0.7548776662 + 0.1) - 0.5) * 0.6 / columns;
                double length = (LengthMin + (1 - LengthMin) * Frac(k * 0.6180339887 + 0.2)) * f;
                double radius = (RadiusMin + (RadiusMax - RadiusMin) * Frac(k * 0.4142135624 + 0.5)) * (0.4 + 0.6 * f);
                double t1 = t0 + (1 - t0) * length;
                int start = vertices.Count;
                for (int i = 0; i <= segments; i++)
                {
                    double s = (double)i / segments, t = t0 + (t1 - t0) * s;
                    double away = -fall.Inset + span * t, y = fall.Lip * (1 - t * t);
                    double half = fall.Width / 2 * (1 + WaterfallLooks.Widen * t);
                    double r = Math.Max(0.02, radius * Math.Pow(1 - s, 0.6));
                    double o = away + WaterfallLooks.Bulge * t * (1 - Math.Abs(across)) + Front + radius;
                    double cx = fall.X + fall.OutX * o + ax * half * across, cz = fall.Z + fall.OutZ * o + az * half * across;
                    for (int j = 0; j < Sides; j++)
                    {
                        double angle = 2 * Math.PI * j / Sides, c = Math.Cos(angle), sn = Math.Sin(angle);
                        vertices.Add((cx + (ax * c + fall.OutX * sn) * r, y, cz + (az * c + fall.OutZ * sn) * r));
                    }
                }
                for (int i = 0; i < segments; i++)
                    for (int j = 0; j < Sides; j++)
                    {
                        int a = start + i * Sides + j, b = start + i * Sides + (j + 1) % Sides, c = a + Sides, d = b + Sides;
                        triangles.AddRange(new[] { a, c, b, b, c, d });
                    }
            }
            int columnsEnd = vertices.Count;

            // Le dôme du pied : anneaux de plus en plus hauts et étroits, puis le sommet.
            if (mound)
            {
                double radius = fall.Width * (1 + WaterfallLooks.Widen) * MoundShare, height = MoundHeight * f;
                int start = vertices.Count;
                for (int ring = 0; ring < MoundRings; ring++)
                {
                    double phi = Math.PI / 2 * ring / MoundRings, rr = radius * Math.Cos(phi), y = height * Math.Sin(phi);
                    for (int j = 0; j < MoundSides; j++)
                    {
                        double angle = 2 * Math.PI * j / MoundSides;
                        vertices.Add((fall.FootX + rr * Math.Cos(angle), y, fall.FootZ + rr * Math.Sin(angle)));
                    }
                }
                int apex = vertices.Count;
                vertices.Add((fall.FootX, height, fall.FootZ));
                for (int ring = 0; ring < MoundRings; ring++)
                    for (int j = 0; j < MoundSides; j++)
                    {
                        int a = start + ring * MoundSides + j, b = start + ring * MoundSides + (j + 1) % MoundSides;
                        if (ring == MoundRings - 1)
                        {
                            triangles.AddRange(new[] { a, apex, b });
                            continue;
                        }
                        int c = a + MoundSides, d = b + MoundSides;
                        triangles.AddRange(new[] { a, c, b, b, c, d });
                    }
            }
            return new FrozenFallMesh(vertices, triangles, curtainEnd, columnsEnd);
        }
    }
}
