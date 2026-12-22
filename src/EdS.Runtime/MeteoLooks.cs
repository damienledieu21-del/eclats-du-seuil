using System;
using System.Collections.Generic;
using EdS.Data.Zones;

namespace EdS.Runtime
{
    /// <summary>Rendu de la météo qui compte (21 décembre 2026) : ce que montre une case du champ de l'incendie.</summary>
    public enum FieldCellLook
    {
        /// <summary>Blé debout, celui des champs voisins.</summary>
        Wheat = 0,

        /// <summary>Blé voisin du feu : roussi, des braises courent à son bord ; c'est là que le feu ira.</summary>
        Threatened = 1,

        /// <summary>En feu : flammes, lueur, braises, panache de fumée ; les tiges s'affaissent et noircissent.</summary>
        Burning = 2,

        /// <summary>Brûlée : sol noirci, chaumes calcinés épars.</summary>
        Charred = 3,

        /// <summary>Éteinte à l'eau : tiges couchées et sombres, terre mouillée, vapeur.</summary>
        Soaked = 4,

        /// <summary>Fauchée : chaumes ras et clairs, terre propre.</summary>
        Mown = 5,
    }

    /// <summary>Budget des particules de la météo d'après la machine : plafonds en vol, tous foyers réunis (jamais dépassés).</summary>
    public readonly struct MeteoBudget
    {
        public MeteoBudget(int flames, int cores, int smoke, int embers, int water, int lights)
        {
            Flames = flames;
            Cores = cores;
            Smoke = smoke;
            Embers = embers;
            Water = water;
            Lights = lights;
        }

        public int Flames { get; }
        public int Cores { get; }
        public int Smoke { get; }
        public int Embers { get; }
        public int Water { get; }

        /// <summary>Lumières ponctuelles du feu (sans ombre).</summary>
        public int Lights { get; }

        public int Total => Flames + Cores + Smoke + Embers + Water;
    }

    /// <summary>Une pièce d'une épave de la crue.</summary>
    public enum WreckPieceKind
    {
        Boat = 0,
        Log = 1,
        Barrel = 2,
        Crate = 3,
        Plank = 4,
    }

    public readonly struct WreckPiece
    {
        public WreckPiece(WreckPieceKind kind, double x, double z, double yaw, double pitch, double roll, double length, double sink)
        {
            Kind = kind;
            X = x;
            Z = z;
            Yaw = yaw;
            Pitch = pitch;
            Roll = roll;
            Length = length;
            Sink = sink;
        }

        public WreckPieceKind Kind { get; }

        /// <summary>Place (m) autour de l'épave.</summary>
        public double X { get; }
        public double Z { get; }

        public double Yaw { get; }
        public double Pitch { get; }
        public double Roll { get; }

        /// <summary>Grand côté (m).</summary>
        public double Length { get; }

        /// <summary>Enfoncement dans la vase (m).</summary>
        public double Sink { get; }
    }

    /// <summary>
    /// Rendu de la météo qui compte (essai dans Unity du 21 décembre 2026 : dalles jaunes, cubes orange et boules noires) : les règles
    /// d'affichage, sans Unity, de l'incendie, du seau, de la crue, des épaves et de la foudre. Affichage seulement : aucune règle du jeu
    /// (<c>WorldSession.Fire</c>, <c>WorldSession.Floods</c>) n'est lue autrement qu'avant. Tout est fixe : mêmes places à chaque lancement.
    /// </summary>
    public static class MeteoLooks
    {
        // --- Le champ --------------------------------------------------------------------------------------------------------------

        /// <summary>Couleurs du blé mûr (pied, épi), les mêmes pour tous les champs (<c>SpaceView</c>) et pour celui de l'incendie.</summary>
        public static readonly (double R, double G, double B) WheatRoot = (0.42, 0.34, 0.12), WheatTip = (0.86, 0.72, 0.36);

        public static readonly IReadOnlyList<FieldCellLook> AllLooks = new[]
        {
            FieldCellLook.Wheat, FieldCellLook.Threatened, FieldCellLook.Burning, FieldCellLook.Charred, FieldCellLook.Soaked, FieldCellLook.Mown,
        };

        /// <summary>Ce que montre une case d'après son état ; <paramref name="nextToFire"/> : une case en feu la touche.</summary>
        public static FieldCellLook Look(FireCellState state, bool nextToFire) => state switch
        {
            FireCellState.Burning => FieldCellLook.Burning,
            FireCellState.Burnt => FieldCellLook.Charred,
            FireCellState.Doused => FieldCellLook.Soaked,
            FireCellState.Cut => FieldCellLook.Mown,
            _ => nextToFire ? FieldCellLook.Threatened : FieldCellLook.Wheat,
        };

        /// <summary>Couleurs des tiges (pied, pointe).</summary>
        public static ((double R, double G, double B) Root, (double R, double G, double B) Tip) Stems(FieldCellLook look) => look switch
        {
            FieldCellLook.Threatened => ((0.24, 0.15, 0.06), (0.62, 0.36, 0.12)),
            FieldCellLook.Burning => ((0.05, 0.035, 0.025), (0.3, 0.14, 0.05)),
            FieldCellLook.Charred => ((0.03, 0.028, 0.026), (0.11, 0.1, 0.095)),
            FieldCellLook.Soaked => ((0.1, 0.075, 0.045), (0.3, 0.23, 0.13)),
            FieldCellLook.Mown => ((0.46, 0.37, 0.16), (0.76, 0.65, 0.38)),
            _ => (WheatRoot, WheatTip),
        };

        /// <summary>Paliers d'une case en feu : ses tiges s'affaissent et son sol noircit à mesure qu'elle brûle.</summary>
        public const int BurnStages = 4;

        /// <summary>Palier (0 à <see cref="BurnStages"/> − 1) d'une case vue en feu depuis <paramref name="minutes"/> minutes du monde.</summary>
        public static int BurnStage(long minutes, int burnMinutes) =>
            minutes <= 0 || burnMinutes <= 0 ? 0 : (int)Math.Min(BurnStages - 1, minutes * BurnStages / burnMinutes);

        /// <summary>Taille des tiges, en part de celle du blé debout.</summary>
        public static double StemScale(FieldCellLook look, int stage = 0) => look switch
        {
            FieldCellLook.Burning => 0.95 - 0.17 * Clamp(stage, 0, BurnStages - 1),
            FieldCellLook.Charred => 0.24,
            FieldCellLook.Soaked => 0.5,
            FieldCellLook.Mown => 0.28,
            _ => 1,
        };

        /// <summary>Part des touffes encore debout.</summary>
        public static double StemShare(FieldCellLook look, int stage = 0) => look switch
        {
            FieldCellLook.Burning => 1 - 0.16 * Clamp(stage, 0, BurnStages - 1),
            FieldCellLook.Charred => 0.4,
            FieldCellLook.Soaked => 0.75,
            _ => 1,
        };

        /// <summary>La touffe <paramref name="index"/> est-elle gardée quand il en reste <paramref name="share"/> (0 à 1) ? Toujours les mêmes, réparties.</summary>
        public static bool Keeps(int index, double share) => share >= 1 || Fraction(index * 0.6180339887498949) < share;

        /// <summary>Couleur et opacité du sol d'une case (suie, terre mouillée) ; opacité 0 : le sol du champ reste tel quel.</summary>
        public static (double R, double G, double B, double Alpha) Ground(FieldCellLook look, int stage = 0) => look switch
        {
            FieldCellLook.Burning => (0.05, 0.035, 0.025, 0.4 + 0.15 * Clamp(stage, 0, BurnStages - 1)),
            FieldCellLook.Charred => (0.035, 0.032, 0.03, 0.92),
            FieldCellLook.Soaked => (0.1, 0.07, 0.045, 0.72),
            _ => (0, 0, 0, 0),
        };

        /// <summary>Débord (m) du sol noirci autour de sa case : deux cases brûlées voisines se rejoignent sans couture.</summary>
        public const double GroundOverlap = 0.9;

        /// <summary>
        /// Opacité du sol noirci en (<paramref name="u"/>, <paramref name="v"/>), de −1 à 1 d'un bord à l'autre (débord compris) : pleine au
        /// milieu, bord irrégulier (tiré de <paramref name="seed"/>), nulle au bord.
        /// </summary>
        public static double PatchAlpha(double u, double v, int seed)
        {
            double edge = 1 - Math.Max(Math.Abs(u), Math.Abs(v));
            if (!(edge > 0)) return 0;
            double wave = 0.5 + 0.25 * Math.Sin(u * 7.1 + seed * 1.7) + 0.25 * Math.Sin(v * 8.3 - seed * 2.3);
            return Smooth(edge / (0.16 + 0.2 * wave));
        }

        /// <summary>
        /// Les touffes de blé du champ, par case : d'abord celles des parcelles déjà dessinées là (mêmes places au même pas, le blé ne bouge pas
        /// quand le feu prend), puis, entre les parcelles, des rangs de la même culture ; rien sur un labour (relecture indépendante de la
        /// PR #420). Sans doublon ni touffe hors du champ.
        /// </summary>
        public static IReadOnlyList<IReadOnlyList<(double X, double Z, double Yaw, double Scale)>> Wheat(WorldEventFire field, IReadOnlyList<StyleField>? plots,
            double step)
        {
            if (field is null) throw new ArgumentNullException(nameof(field));
            var cells = new List<(double X, double Z, double Yaw, double Scale)>[field.Cells];
            for (int i = 0; i < cells.Length; i++) cells[i] = new List<(double X, double Z, double Yaw, double Scale)>();
            (double minX, double minZ, double maxX, double maxZ) = Area(field);
            double size = Raw(field.Cell);
            void Add((double X, double Z, double Yaw, double Scale) s)
            {
                if (s.X < minX || s.X >= maxX || s.Z < minZ || s.Z >= maxZ) return;
                int column = Math.Min(field.Columns - 1, (int)((s.X - minX) / size)), row = Math.Min(field.Rows - 1, (int)((s.Z - minZ) / size));
                cells[row * field.Columns + column].Add(s);
            }
            var standing = new List<StyleField>();
            if (plots != null)
                foreach (StyleField p in plots)
                    if (p.Crop != 2 && p.MaxX > minX && p.MinX < maxX && p.MaxZ > minZ && p.MinZ < maxZ) standing.Add(p);
            foreach (StyleField p in standing)
                foreach (var s in TownShapes.CropSpots(p, step)) Add(s);
            if (plots != null)
                foreach (StyleField p in plots)
                    if (p.Crop == 2) standing.Add(p);   // labouré : ses billons restent nus
            foreach (var s in TownShapes.CropSpots(new StyleField(minX, minZ, maxX, maxZ, true, 0), step))
            {
                bool taken = false;
                foreach (StyleField p in standing)
                    if (s.X > p.MinX - 0.2 && s.X < p.MaxX + 0.2 && s.Z > p.MinZ - 0.2 && s.Z < p.MaxZ + 0.2) { taken = true; break; }
                if (!taken) Add(s);
            }
            return cells;
        }

        /// <summary>Ce qu'il faut ajouter (m) au sol pour passer au-dessus des billons d'un labour en (<paramref name="x"/>, <paramref name="z"/>) ; 0 ailleurs.</summary>
        public static double FurrowLift(IReadOnlyList<StyleField>? plots, double x, double z)
        {
            if (plots != null)
                for (int i = 0; i < plots.Count; i++)
                    if (plots[i].Crop == 2 && x > plots[i].MinX - 0.7 && x < plots[i].MaxX + 0.7 && z > plots[i].MinZ - 0.7 && z < plots[i].MaxZ + 0.7)
                        return TownShapes.FurrowHeight;
            return 0;
        }

        /// <summary>Emprise du champ (m).</summary>
        public static (double MinX, double MinZ, double MaxX, double MaxZ) Area(WorldEventFire field)
        {
            if (field is null) throw new ArgumentNullException(nameof(field));
            double x = Raw(field.Origin.X), z = Raw(field.Origin.Z), size = Raw(field.Cell);
            return (x, z, x + size * field.Columns, z + size * field.Rows);
        }

        /// <summary>Distance (m) au champ sous laquelle il est dessiné, puis au-delà de laquelle il est oublié (le panache se voit de loin).</summary>
        public const double FieldShown = 300, FieldForgotten = 340;

        // --- Le feu ----------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Plafonds des particules d'après la machine (téléphone : le plus léger, sans braises) ; <paramref name="particles"/> : facteur de la
        /// classe (<c>DeviceQuality.Scene.Particles</c>), borné ; NaN : plein.
        /// </summary>
        public static MeteoBudget Budget(bool mobile, double particles)
        {
            if (mobile) return new MeteoBudget(60, 30, 40, 0, 40, 1);
            double k = double.IsNaN(particles) ? 1 : Math.Max(0.4, Math.Min(1, particles));
            int N(int full) => (int)Math.Round(full * k);
            return new MeteoBudget(N(260), N(140), N(200), N(120), N(110), k >= 1 ? 3 : 1);
        }

        /// <summary>
        /// Cadence (particules par seconde) de <paramref name="sources"/> foyers qui en veulent <paramref name="each"/> chacun, qui vivent au plus
        /// <paramref name="life"/> secondes : jamais plus que <paramref name="max"/> en vol, partagé entre les foyers.
        /// </summary>
        public static double Rate(int sources, double each, double life, int max) =>
            sources <= 0 || max <= 0 || !(each > 0) || !(life > 0) ? 0 : Math.Min(sources * each, max * 0.9 / life);

        /// <summary>Force de la lueur du feu d'un champ (lumière ponctuelle) : plus vive à plusieurs cases, sans dépasser le double.</summary>
        public static double Glow(int burning) => burning <= 0 ? 0 : LakeLooks.CampfireIntensity * Math.Min(2, 1.2 + 0.1 * burning);

        public const double GlowRange = 16;

        /// <summary>Part du volume du feu (0 à 1) d'après le nombre de cases en feu.</summary>
        public static double Crackle(int burning) => burning <= 0 ? 0 : Math.Min(1, 0.45 + 0.1 * burning);

        // --- Le seau ---------------------------------------------------------------------------------------------------------------

        /// <summary>Seau de bois cerclé de fer : rayon du haut et du bas, hauteur, hauteur de l'eau, hauteur de l'anse au-dessus du bord (m).</summary>
        public const double BucketTop = 0.155, BucketBottom = 0.12, BucketHeight = 0.28, BucketWater = 0.235, BucketGrip = 0.17;

        /// <summary>Du pied du seau à la main qui tient l'anse (m).</summary>
        public const double BucketHang = BucketHeight + BucketGrip;

        /// <summary>
        /// Le seau, son pied à l'origine : douves (dehors, dedans, bord, fond), puis ferrures (deux cercles et l'anse), puis la nappe d'eau.
        /// </summary>
        public static (StyleMesh Wood, StyleMesh Iron, StyleMesh Water) Bucket()
        {
            const int Sides = 14;
            const double Thick = 0.014;
            var wood = new StyleMesh();
            var iron = new StyleMesh();
            var water = new StyleMesh();
            double At(double y) => BucketBottom + (BucketTop - BucketBottom) * y / BucketHeight;
            StyleVector P(double angle, double radius, double y) => new StyleVector(Math.Cos(angle) * radius, y, Math.Sin(angle) * radius);
            void Band(StyleMesh mesh, double a0, double a1, double r0, double y0, double r1, double y1, double sign)
            {
                double u0 = a0 / (2 * Math.PI), u1 = a1 / (2 * Math.PI), mid = (a0 + a1) / 2;
                mesh.Quad(P(a0, r0, y0), P(a1, r0, y0), P(a1, r1, y1), P(a0, r1, y1), (u0, y0), (u1, y0), (u1, y1), (u0, y1), P(mid, sign, 0));
            }
            var center = new StyleVector(0, 0, 0);
            for (int i = 0; i < Sides; i++)
            {
                double a0 = 2 * Math.PI * i / Sides, a1 = 2 * Math.PI * (i + 1) / Sides;
                Band(wood, a0, a1, At(0), 0, At(BucketHeight), BucketHeight, 1);
                Band(wood, a0, a1, At(0.03) - Thick, 0.03, At(BucketHeight) - Thick, BucketHeight, -1);
                double rim = At(BucketHeight);
                wood.Quad(P(a0, rim - Thick, BucketHeight), P(a1, rim - Thick, BucketHeight), P(a1, rim, BucketHeight), P(a0, rim, BucketHeight),
                    (0, 0), (0.1, 0), (0.1, 0.02), (0, 0.02), StyleVector.Up);
                wood.Triangle(center, P(a0, At(0), 0), P(a1, At(0), 0), (0, 0), (0.1, 0), (0, 0.1), new StyleVector(0, -1, 0));
                wood.Triangle(new StyleVector(0, 0.03, 0), P(a0, At(0.03) - Thick, 0.03), P(a1, At(0.03) - Thick, 0.03), (0, 0), (0.1, 0), (0, 0.1), StyleVector.Up);
                foreach (double y in new[] { 0.045, 0.2 }) Band(iron, a0, a1, At(y) + 0.004, y, At(y + 0.028) + 0.004, y + 0.028, 1);
                water.Triangle(new StyleVector(0, BucketWater, 0), P(a0, At(BucketWater) - Thick, BucketWater), P(a1, At(BucketWater) - Thick, BucketWater),
                    (0.5, 0.5), (0, 0), (1, 0), StyleVector.Up);
            }
            // L'anse : un demi-cercle aplati d'une oreille à l'autre, son sommet dans la main.
            const int Arc = 12;
            const double Wire = 0.006;
            for (int i = 0; i < Arc; i++)
            {
                StyleVector Point(int k, double dy, double dz)
                {
                    double a = Math.PI * k / Arc, stretch = 1 + dy / BucketTop;
                    return new StyleVector(-Math.Cos(a) * BucketTop * stretch, BucketHeight - 0.02 + Math.Sin(a) * (BucketGrip + 0.02 + dy), dz);
                }
                double mid = Math.PI * (i + 0.5) / Arc;
                var outward = new StyleVector(-Math.Cos(mid), Math.Sin(mid), 0);
                void Strip(double y0, double z0, double y1, double z1, StyleVector facing) =>
                    iron.Quad(Point(i, y0, z0), Point(i + 1, y0, z0), Point(i + 1, y1, z1), Point(i, y1, z1), (0, 0), (1, 0), (1, 1), (0, 1), facing);
                Strip(Wire, -Wire, Wire, Wire, outward);
                Strip(-Wire, -Wire, -Wire, Wire, new StyleVector(Math.Cos(mid), -Math.Sin(mid), 0));
                Strip(-Wire, Wire, Wire, Wire, new StyleVector(0, 0, 1));
                Strip(-Wire, -Wire, Wire, -Wire, new StyleVector(0, 0, -1));
            }
            return (wood, iron, water);
        }

        /// <summary>Durée (s) du geste de jeter le seau, puis de la vapeur vive de la case éteinte.</summary>
        public const double ThrowSeconds = 0.55, SteamSeconds = 6;

        /// <summary>Le seau pendant le jet : avancée devant la main (m) et bascule (degrés), à la part <paramref name="t"/> (0 à 1) du geste.</summary>
        public static (double Forward, double Tilt) Throw(double t)
        {
            t = Unit(t);
            double go = Smooth(Math.Min(1, t / 0.4)), back = Smooth((t - 0.6) / 0.4);
            return (0.55 * go * (1 - back), 105 * go * (1 - back));
        }

        /// <summary>
        /// Vitesse (m/s) d'une goutte qui part de la main, <paramref name="drop"/> m au-dessus de la case, et retombe à <paramref name="distance"/> m :
        /// à plat et vers le haut, sous la pesanteur <paramref name="gravity"/>. La gerbe reste une gerbe : au plus 9 m/s à plat.
        /// </summary>
        public static (double Flat, double Up) Splash(double distance, double drop, double gravity = 9.81)
        {
            double d = Math.Max(0.5, distance), up = 2.4;
            double air = (up + Math.Sqrt(up * up + 2 * gravity * Math.Max(0, drop))) / gravity;
            return (Math.Min(9, d / air), up);
        }

        // --- La crue ---------------------------------------------------------------------------------------------------------------

        /// <summary>Hauteur (m) de la crue au-dessus du gué, et temps (s) qu'elle met à monter quand on la voit venir.</summary>
        public const double FloodHeight = 0.55, FloodRise = 5;

        /// <summary>Débord (m) de la nappe de la crue de chaque côté du gué, et en amont et en aval.</summary>
        public const double FloodSide = 3.2, FloodEnds = 9;

        /// <summary>
        /// Hauteur (m) de la nappe au-dessus du sol du gué en (<paramref name="u"/> en travers, <paramref name="v"/> le long du courant), de −1 à 1 :
        /// bombée au milieu du courant, elle passe sous le sol au bord (la berge la coupe) et rejoint la rivière en amont et en aval.
        /// </summary>
        public static double FloodLevel(double u, double v)
        {
            double side = Smooth((1 - Math.Abs(u)) / 0.35), end = Smooth((1 - Math.Abs(v)) / 0.4);
            double wave = 0.05 * Math.Sin(v * 9 + u * 3) + 0.03 * Math.Sin(v * 17 - u * 5);
            return -0.45 + (FloodHeight + 0.45 + 0.06 * (1 - u * u) + wave) * Math.Min(side, end);
        }

        /// <summary>Part de la montée de la crue après <paramref name="seconds"/> s (0 : encore sous le gué ; 1 : pleine), sans à-coup.</summary>
        public static double FloodRisen(double seconds) => Smooth(seconds / FloodRise);

        /// <summary>
        /// Sens du courant le long du gué (1 : vers son bout « après », −1 : vers l'autre) : il descend ; à plat, vers le sud, comme la rivière de
        /// la vallée qui va de la cascade à la plaine.
        /// </summary>
        public static int Downstream(double groundBefore, double groundAfter, double alongZ)
        {
            if (Math.Abs(groundBefore - groundAfter) > 0.05) return groundAfter < groundBefore ? 1 : -1;
            return alongZ <= 0 ? 1 : -1;
        }

        /// <summary>Plafonds de l'écume (à plat, au fil du courant) et des embruns de chaque gué en crue.</summary>
        public static (int Foam, int Spray) FloodBudget(bool mobile, double particles)
        {
            if (mobile) return (16, 0);
            double k = double.IsNaN(particles) ? 1 : Math.Max(0.4, Math.Min(1, particles));
            return ((int)Math.Round(90 * k), (int)Math.Round(40 * k));
        }

        /// <summary>Vitesse (m/s) du courant de la crue, et nombre de débris qu'elle charrie à chaque gué.</summary>
        public const double FloodSpeed = 3.2;

        public const int FloodDebris = 4;

        /// <summary>
        /// Le débris <paramref name="index"/> à l'instant <paramref name="seconds"/> : place le long du courant (−1 à 1), en travers (−1 à 1),
        /// enfoncement (m : il plonge aux deux bouts, sans apparaître d'un coup), lacet (degrés).
        /// </summary>
        public static (double Along, double Across, double Sink, double Yaw) Drift(int index, double seconds, double length)
        {
            double loop = Math.Max(1, length) / FloodSpeed;
            double t = Fraction(seconds / loop + index * 0.37);
            double along = -1 + 2 * t, across = -0.45 + 0.3 * (index % FloodDebris) + 0.08 * Math.Sin(seconds * 1.3 + index * 2.1);
            double shown = Smooth((1 - Math.Abs(along)) / 0.25);
            return (along, across, 0.9 * (1 - shown) + 0.05 * Math.Sin(seconds * 2.2 + index), 25 * Math.Sin(seconds * 0.9 + index * 1.9) + index * 40);
        }

        /// <summary>
        /// Pièces de l'épave <paramref name="id"/>, laissées par la crue : au gué sud, une barque échouée et ses planches ; au gué nord, un tronc
        /// en travers, une caisse et un tonneau (ce que la fouille y donne : planches et ferrure, bois et potion).
        /// </summary>
        public static IReadOnlyList<WreckPiece> Wreck(string? id) => id == "epave_gue_nord" ? NorthWreck : SouthWreck;

        private static readonly WreckPiece[] SouthWreck =
        {
            new WreckPiece(WreckPieceKind.Boat, 0, 0, 35, 0, 9, 3.4, 0.18),
            new WreckPiece(WreckPieceKind.Plank, 1.5, 0.9, 70, 4, 0, 1.9, 0.02),
            new WreckPiece(WreckPieceKind.Plank, 1.2, 1.4, 15, 0, 5, 1.5, 0.02),
            new WreckPiece(WreckPieceKind.Plank, -1.6, 1.0, 120, 9, 0, 1.7, 0.05),
            new WreckPiece(WreckPieceKind.Barrel, 1.8, -0.9, 60, 90, 0, 0.95, 0.14),
        };

        private static readonly WreckPiece[] NorthWreck =
        {
            new WreckPiece(WreckPieceKind.Log, 0, 0, 20, 0, 0, 4.2, 0.2),
            new WreckPiece(WreckPieceKind.Log, 0.7, 0.9, 65, 5, 0, 2.4, 0.12),
            new WreckPiece(WreckPieceKind.Crate, -1.1, 1.1, 30, 0, 14, 0.8, 0.16),
            new WreckPiece(WreckPieceKind.Barrel, 1.5, -0.9, 140, 90, 0, 0.95, 0.16),
            new WreckPiece(WreckPieceKind.Plank, -1.5, -0.7, 100, 6, 0, 1.6, 0.03),
        };

        // --- La foudre --------------------------------------------------------------------------------------------------------------

        /// <summary>Hauteur (m) d'où tombe l'éclair, sa durée à l'écran (s), segments du trait, nombre de branches.</summary>
        public const double BoltHeight = 70, BoltSeconds = 0.5;

        /// <summary>Hauteur (m) du sommet des pierres levées du cercle (modèle de 5 m, réduit à leur emprise), où la foudre tombe.</summary>
        public const double StrikeTop = 4.2;

        /// <summary>Marque de la pierre de l'orage (<see cref="ExplorationMark.Key"/>), dans le cercle que la foudre frappe.</summary>
        public const string StormStoneKey = "stone/pierre_de_l_orage";

        public const int BoltSegments = 22, BoltBranches = 3, BranchSegments = 7;

        /// <summary>
        /// L'éclair, du ciel (premier point) à la pierre (0, 0, 0) : trait brisé, toujours le même pour <paramref name="seed"/> ; puis ses branches,
        /// qui partent du trait et meurent en l'air.
        /// </summary>
        public static IReadOnlyList<IReadOnlyList<(double X, double Y, double Z)>> Bolt(long seed)
        {
            uint s = unchecked((uint)(seed * 2654435761L) ^ 0x9E3779B9u) | 1u;
            double Next()
            {
                s ^= s << 13;
                s ^= s >> 17;
                s ^= s << 5;
                return (s >> 8) / 16777216.0 * 2 - 1;
            }
            var all = new List<IReadOnlyList<(double X, double Y, double Z)>>();
            var main = new List<(double X, double Y, double Z)>();
            double leanX = Next() * 9, leanZ = Next() * 9;
            for (int i = 0; i <= BoltSegments; i++)
            {
                double up = 1 - i / (double)BoltSegments, jag = i == 0 || i == BoltSegments ? 0 : 1.7 * Math.Sqrt(up);
                main.Add((leanX * up + Next() * jag, BoltHeight * up, leanZ * up + Next() * jag));
            }
            all.Add(main);
            for (int b = 0; b < BoltBranches; b++)
            {
                (double x, double y, double z) = main[5 + b * 5];
                double dx = Next() * 2.2, dz = Next() * 2.2;
                var branch = new List<(double X, double Y, double Z)> { (x, y, z) };
                for (int i = 1; i <= BranchSegments; i++)
                {
                    x += dx + Next() * 0.8;
                    y = Math.Max(3, y - 1.6 - Next() * 0.5);
                    z += dz + Next() * 0.8;
                    branch.Add((x, y, z));
                }
                all.Add(branch);
            }
            return all;
        }

        /// <summary>Éclat de la foudre (0 à 1) <paramref name="seconds"/> s après l'impact : deux coups, comme un vrai éclair, puis il s'éteint.</summary>
        public static double BoltFlash(double seconds)
        {
            if (!(seconds >= 0) || seconds >= BoltSeconds) return 0;
            if (seconds < 0.08) return 1;
            if (seconds < 0.14) return 0.15;
            return 0.85 * (1 - (seconds - 0.14) / (BoltSeconds - 0.14));
        }

        // --- Le feuillage en plein soleil -------------------------------------------------------------------------------------------

        /// <summary>
        /// Clarté (part la plus claire, linéaire) d'une feuille verte à partir de laquelle elle est adoucie, et clarté qu'elle ne dépasse pas
        /// (<c>Feuillage.shader</c>, mêmes nombres). Le revers clair des feuilles, dans les textures d'été, montait au blanc au soleil de midi.
        /// </summary>
        public const double LeafKnee = 0.22, LeafLimit = 0.42;

        /// <summary>
        /// Part d'été du feuillage montré (<c>_EdsSeason</c> du shader : saison et progression) : il vient en été, s'en va en automne, fondu avec
        /// les textures ; 0 le reste de l'année (les conifères verts d'automne et d'hiver et les feuilles du printemps ne changent pas).
        /// </summary>
        public static double LeafSummer(int season, double blend) => season == 1 ? Unit(blend) : season == 2 ? 1 - Unit(blend) : 0;

        /// <summary>
        /// Facteur de clarté d'une feuille éclairée de clarté <paramref name="peak"/>, de verdeur <paramref name="green"/> (vert moins rouge de sa
        /// texture, linéaire), sous une neige <paramref name="snow"/>, à la part d'été <paramref name="summer"/> (<see cref="LeafSummer"/>) : 1 dans
        /// l'ombre, sur l'écorce, sous la neige et hors de l'été.
        /// </summary>
        public static double LeafRolloff(double peak, double green, double snow, double summer)
        {
            if (!(peak > LeafKnee)) return 1;
            double room = LeafLimit - LeafKnee, soft = (LeafKnee + room * (1 - Math.Exp(-(peak - LeafKnee) / room))) / peak;
            double weight = Unit(green * 25) * (1 - Unit(snow * 4)) * Unit(summer);
            return 1 + (soft - 1) * weight;
        }

        // --------------------------------------------------------------------------------------------------------------------------------

        private static double Raw(EdS.Domain.Numerics.Fixed f) => f.Raw / 10000.0;

        private static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;

        private static double Unit(double v) => double.IsNaN(v) || v < 0 ? 0 : v > 1 ? 1 : v;

        private static double Fraction(double v) => v - Math.Floor(v);

        private static double Smooth(double t)
        {
            t = Unit(t);
            return t * t * (3 - 2 * t);
        }
    }
}
