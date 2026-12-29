using System;
using System.Collections.Generic;
using EdS.Domain.Space;

namespace EdS.Runtime
{
    /// <summary>V3.27.0 : réglage « Force des impacts » de la pause.</summary>
    public enum ImpactStrength
    {
        Full = 0,
        Soft = 1,

        /// <summary>Ni pause, ni recul, ni éclair (sur le corps comme autour), ni secousse, ni bord d'écran ; les étincelles, les sons et les nombres restent.</summary>
        None = 2,
    }

    /// <summary>V3.27.0 : le poids d'un coup, tel qu'il doit se sentir.</summary>
    public enum ImpactForce
    {
        Light = 0,
        Heavy = 1,
        Critical = 2,
        Lethal = 3,
    }

    /// <summary>V3.27.0 : ce que le coup rencontre.</summary>
    public enum ImpactMatter
    {
        Flesh = 0,

        /// <summary>Os et carapace.</summary>
        Bone = 1,
        Stone = 2,
        Wood = 3,

        /// <summary>Armure, bouclier, lame.</summary>
        Metal = 4,
        Crystal = 5,

        /// <summary>Un écho : de la lumière qui se défait.</summary>
        Echo = 6,
    }

    /// <summary>V3.27.0 : les nombres du ressenti, dans l'ordre de <see cref="ImpactTable.Names"/>.</summary>
    public enum ImpactValue
    {
        PauseLight, PauseHeavy, PauseCritical, PauseLethal, PauseBlocked, PauseParried, PauseBroken, PauseRefill, PauseCatchUp,
        LeanLight, LeanHeavy, LeanSeconds, RecoilLight, RecoilHeavy, RecoilLethal, RecoilSeconds, FallSeconds,
        FlashPower, FlashSeconds,
        CameraGiven, CameraTaken, CameraSeconds, FovCritical, FovLethal, FovParried,
        EdgePower, EdgeSeconds, Sparks, TrailPower, TrailSeconds,
        SoundAir, SoundMatter, SoundLow,
        GestureContact, GestureLead,
        Count,
    }

    /// <summary>
    /// V3.27.0 : la table du ressenti des coups. Une instance par affichage ; l'éditeur en change une valeur en direct (<c>HitTrial.Set</c>), le jeu
    /// construit garde celles-ci. Affichage seulement : aucun de ces nombres n'est lu par le moteur.
    /// </summary>
    public sealed class ImpactTable
    {
        /// <summary>Le nom de chaque réglage ; pauses en millisecondes, durées en secondes, angles en degrés, écarts en mètres, forces sans unité.</summary>
        public static readonly IReadOnlyList<string> Names = new[]
        {
            "pause.leger", "pause.lourd", "pause.critique", "pause.mortel", "pause.bloque", "pause.parade", "pause.brise", "pause.recharge", "pause.rattrapage",
            "corps.angle.leger", "corps.angle.lourd", "corps.duree", "recul.leger", "recul.lourd", "recul.mortel", "recul.duree", "chute.duree",
            "eclair.force", "eclair.duree",
            "camera.donne", "camera.recu", "camera.duree", "champ.critique", "champ.mortel", "champ.parade",
            "bord.force", "bord.duree", "eclats.nombre", "trainee.force", "trainee.duree",
            "son.souffle", "son.choc", "son.grave",
            "geste.contact", "geste.avance",
        };

        private static readonly double[] Defaults =
        {
            40, 70, 90, 120, 50, 110, 90, 120, 0.35,
            7, 15, 0.34, 0.05, 0.16, 0.28, 0.32, 0.34,
            1, 0.09,
            0.05, 0.15, 0.26, 3, 4.5, 2.5,
            0.55, 0.45, 1, 1, 0.16,
            0.45, 0.7, 0.8,
            0.45, 0.14,
        };

        private readonly double[] _values = (double[])Defaults.Clone();

        public double this[ImpactValue value] => _values[(int)value];

        /// <summary>Pose une valeur, positive et finie ; faux (rien ne change) pour un nom inconnu ou un nombre refusé.</summary>
        public bool Set(string name, double value)
        {
            int i = IndexOf(name);
            if (i < 0 || double.IsNaN(value) || double.IsInfinity(value) || value < 0) return false;
            _values[i] = value;
            return true;
        }

        public bool Reset(string name)
        {
            int i = IndexOf(name);
            if (i < 0) return false;
            _values[i] = Defaults[i];
            return true;
        }

        public void ResetAll() => Array.Copy(Defaults, _values, _values.Length);

        private static int IndexOf(string name)
        {
            for (int i = 0; i < Names.Count; i++)
                if (Names[i] == name) return i;
            return -1;
        }
    }

    /// <summary>V3.27.0 : l'aspect d'une matière frappée.</summary>
    public readonly struct MatterLook
    {
        public MatterLook(StyleTint flash, StyleTint spark, StyleTint debris, int sparks, int chips, bool glows)
        {
            Flash = flash;
            Spark = spark;
            Debris = debris;
            Sparks = sparks;
            Chips = chips;
            Glows = glows;
        }

        /// <summary>Ce qui multiplie la couleur du corps au plus fort de l'éclair, en lumière (1 : rien).</summary>
        public StyleTint Flash { get; }

        /// <summary>Couleur d'écran des étincelles et des débris.</summary>
        public StyleTint Spark { get; }
        public StyleTint Debris { get; }

        /// <summary>Étincelles et débris d'un coup léger.</summary>
        public int Sparks { get; }
        public int Chips { get; }

        /// <summary>Ses débris brillent (cristal, écho) au lieu d'être mats.</summary>
        public bool Glows { get; }
    }

    /// <summary>
    /// V3.27.0 (« les coups qui font mal », chantier 3 validé par Damien le 29 décembre 2026) : toutes les règles du ressenti d'un coup, pures et
    /// testées. Unity ne fait que les appliquer. Le combat n'en dépend pas : dégâts, durées, portées et cadences restent ceux du moteur, qui ne
    /// ralentit jamais ; seules les animations de l'auteur et de la cible se figent un instant.
    /// </summary>
    public static class ImpactRules
    {
        // --- Quel coup ------------------------------------------------------------------------------------------------------------------

        /// <summary>Un coup est lourd à partir de cette part de la vie du héros (la charge d'un sanglier), et de cette part de celle d'une autre cible.</summary>
        public const double HeavyOnHero = 0.06, HeavyPart = 0.3;

        /// <summary>… ou quand il dépasse d'autant les coups habituels de son auteur.</summary>
        public const double HeavyHabit = 1.25;

        public static ImpactForce ForceOf(in Impact hit, bool onHero)
        {
            if (hit.Lethal) return ImpactForce.Lethal;
            if (hit.Critical) return ImpactForce.Critical;
            return hit.Part >= (onHero ? HeavyOnHero : HeavyPart) || hit.Habit >= HeavyHabit ? ImpactForce.Heavy : ImpactForce.Light;
        }

        /// <summary>« Dans le dos ! » (<c>data/v0/world/texts/fr.json</c>).</summary>
        public const string BehindText = "text.ui.hud.impact_behind";

        /// <summary>
        /// Le coup a passé la garde levée du héros parce qu'il venait de derrière : le seul cas où l'écran le dit. Frapper une bête dans le dos ne
        /// donne rien de plus dans le moteur : l'écrire ferait croire le contraire.
        /// </summary>
        public static bool TellsBehind(in Impact hit, bool onHero, bool guarding) => onHero && guarding && hit.Behind && hit.Guard == ImpactGuard.None;

        /// <summary>Ce dont est fait le combattant <paramref name="id"/> (<paramref name="echo"/> : montré en écho).</summary>
        public static ImpactMatter MatterOf(string? id, bool echo = false)
        {
            if (echo) return ImpactMatter.Echo;
            string key = (id ?? string.Empty).ToLowerInvariant();
            foreach ((string word, ImpactMatter matter) in Matters)
                if (key.IndexOf(word, StringComparison.Ordinal) is int at && at >= 0 && (at == 0 || key[at - 1] == '_')) return matter;
            return ImpactMatter.Flesh;
        }

        /// <summary>Mots d'identifiant, du plus parlant au moins parlant ; tout le reste est de chair.</summary>
        private static readonly (string Word, ImpactMatter Matter)[] Matters =
        {
            ("feu_follet", ImpactMatter.Echo), ("cristal", ImpactMatter.Crystal), ("cristaux", ImpactMatter.Crystal), ("eclat", ImpactMatter.Crystal),
            ("mannequin", ImpactMatter.Wood), ("gisant", ImpactMatter.Stone), ("gardien_du_seuil", ImpactMatter.Stone), ("gardien_eveille", ImpactMatter.Stone),
            ("bete_des_eboulis", ImpactMatter.Stone), ("crabe", ImpactMatter.Bone), ("rampant", ImpactMatter.Bone), ("ossuaire", ImpactMatter.Bone),
            ("chef_mine", ImpactMatter.Metal), ("garde", ImpactMatter.Metal),
        };

        /// <summary>Un coup gardé ou paré sonne sur le métal, quoi qu'il y ait derrière.</summary>
        public static ImpactMatter Struck(ImpactMatter body, ImpactGuard guard) =>
            guard == ImpactGuard.Blocked || guard == ImpactGuard.Parried ? ImpactMatter.Metal : body;

        public static MatterLook Look(ImpactMatter matter) => Looks[(int)matter];

        private static readonly MatterLook[] Looks =
        {
            new MatterLook(new StyleTint(4.2, 1.7, 1.4), new StyleTint(1, 0.8, 0.55), new StyleTint(0.55, 0.06, 0.05), 6, 4, false),
            new MatterLook(new StyleTint(3.6, 3.2, 2.5), new StyleTint(1, 0.93, 0.75), new StyleTint(0.86, 0.81, 0.68), 6, 5, false),
            new MatterLook(new StyleTint(2.6, 2.6, 2.8), new StyleTint(1, 0.85, 0.6), new StyleTint(0.5, 0.49, 0.47), 9, 7, false),
            new MatterLook(new StyleTint(3, 2.3, 1.4), new StyleTint(1, 0.82, 0.5), new StyleTint(0.52, 0.36, 0.2), 3, 7, false),
            new MatterLook(new StyleTint(3.4, 3.4, 3.8), new StyleTint(1, 0.9, 0.65), new StyleTint(1, 0.7, 0.35), 14, 0, false),
            new MatterLook(new StyleTint(2.6, 1.8, 3.8), new StyleTint(0.85, 0.65, 1), new StyleTint(0.72, 0.5, 1), 8, 6, true),
            new MatterLook(new StyleTint(1, 1, 1), new StyleTint(0.7, 0.88, 1), new StyleTint(0.62, 0.8, 1), 8, 5, true),
        };

        // --- Pause, corps, éclair -------------------------------------------------------------------------------------------------------

        public static double Scale(ImpactStrength strength) => strength == ImpactStrength.Full ? 1 : strength == ImpactStrength.Soft ? 0.5 : 0;

        /// <summary>Durée (ms) pendant laquelle l'auteur et la cible se figent.</summary>
        public static double PauseMs(ImpactTable table, ImpactForce force, ImpactGuard guard, ImpactStrength strength)
        {
            double ms = guard switch
            {
                ImpactGuard.Parried => table[ImpactValue.PauseParried],
                ImpactGuard.Blocked => table[ImpactValue.PauseBlocked],
                ImpactGuard.Broken => table[ImpactValue.PauseBroken],
                _ => table[ImpactValue.PauseLight + (int)force],
            };
            return Math.Min(AnimationHold.Room * 1000, ms) * Scale(strength);
        }

        /// <summary>Un corps bouge d'autant moins qu'il est grand : un rat 1,2, un homme 1, un ours 0,6, le Grand Solitaire 0,35.</summary>
        public static double Give(double height) => Math.Max(0.35, Math.Min(1.2, 1.55 - 0.32 * Math.Max(0, height)));

        /// <summary>
        /// Qui encaisse : la cible, sauf sur une parade parfaite, où c'est l'auteur du coup qui est renvoyé en arrière. Une garde retient presque tout.
        /// </summary>
        public static double LeanDegrees(ImpactTable table, ImpactForce force, ImpactGuard guard, double height, ImpactStrength strength)
        {
            double angle = force == ImpactForce.Light ? table[ImpactValue.LeanLight] : table[ImpactValue.LeanHeavy] * (force == ImpactForce.Heavy ? 0.85 : 1);
            if (guard == ImpactGuard.Blocked) angle *= 0.4;
            else if (guard != ImpactGuard.None) angle = table[ImpactValue.LeanHeavy];
            return Math.Min(MaxLean, angle * Give(height) * Scale(strength));
        }

        /// <summary>L'os du buste, au-dessus du bassin (« mixamorig:Spine1 », « spine_02 », « chest ») ; « Spine » seul est trop bas, « Spine2 » porte les épaules.</summary>
        public static bool IsChestBone(string? name)
        {
            string n = (name ?? string.Empty).ToLowerInvariant();
            int cut = Math.Max(n.LastIndexOf(':'), n.LastIndexOf('|'));
            if (cut >= 0) n = n.Substring(cut + 1);
            return n == "spine1" || n == "spine_01" || n == "spine_02" || n == "spine.001" || n == "chest";
        }

        /// <summary>Penché le plus fort (degrés) et recul le plus long (mètres), quels que soient les réglages.</summary>
        public const double MaxLean = 25, MaxRecoil = 0.4;

        public static double RecoilMetres(ImpactTable table, ImpactForce force, ImpactGuard guard, double height, ImpactStrength strength)
        {
            double metres = force == ImpactForce.Light ? table[ImpactValue.RecoilLight]
                : force == ImpactForce.Lethal ? table[ImpactValue.RecoilLethal] : table[ImpactValue.RecoilHeavy];
            if (guard == ImpactGuard.Blocked) metres = table[ImpactValue.RecoilLight];
            else if (guard != ImpactGuard.None) metres = table[ImpactValue.RecoilHeavy];
            return Math.Min(MaxRecoil, metres * Give(height) * Scale(strength));
        }

        /// <summary>
        /// Part du penché à l'âge <paramref name="age"/> (s) d'un coup : déjà aux deux tiers à l'impact (la pose tient pendant la pause), plein
        /// en 50 ms, puis retour avec un léger rebond ; exactement 0 à la fin.
        /// </summary>
        public static double LeanAt(double age, double seconds)
        {
            if (!(age >= 0) || !(age < seconds)) return 0;
            const double rise = 0.05;
            if (age < rise) return 0.65 + 0.35 * Smooth(age / rise);
            double x = (age - rise) / Math.Max(1e-6, seconds - rise);
            return (1 - x) * (1 - x) * Math.Cos(x * Math.PI * 1.25);
        }

        /// <summary>Part du recul à l'âge <paramref name="age"/> : parti en 60 ms, revenu à sa vraie place à la fin, sans la dépasser.</summary>
        public static double RecoilAt(double age, double seconds)
        {
            if (!(age >= 0) || !(age < seconds)) return 0;
            const double rise = 0.06;
            return age < rise ? 0.35 + 0.65 * Smooth(age / rise) : 1 - Smooth((age - rise) / Math.Max(1e-6, seconds - rise));
        }

        /// <summary>
        /// Recul permis (m) d'un corps de rayon <paramref name="radius"/> posé en (<paramref name="x"/>, <paramref name="z"/>) : au plus
        /// <paramref name="wanted"/>, et jamais au point que son emprise touche un obstacle (<paramref name="obstacles"/> : tout le décor qui
        /// arrête la marche). Huit essais, de plus en plus courts : 0 contre un mur.
        /// </summary>
        public static double Room(double x, double z, double directionX, double directionZ, double wanted, double radius, IReadOnlyList<ConvexPolygon>? obstacles)
        {
            if (!(wanted > 0)) return 0;
            if (obstacles is null || obstacles.Count == 0) return wanted;
            long ax = Raw(x), az = Raw(z), r = Math.Max(1, Raw(radius));
            double metres = wanted;
            for (int i = 0; i < obstacles.Count; i++)
            {
                ConvexPolygon o = obstacles[i];
                for (int tries = 0; o.OverlapsCapsule(ax, az, Raw(x + directionX * metres), Raw(z + directionZ * metres), r); tries++)
                {
                    if (tries == 8) return 0;
                    metres *= 0.6;
                }
            }
            return metres;
        }

        private static long Raw(double metres) => (long)Math.Round(metres * 10000);

        /// <summary>
        /// Angle (degrés, de 0 à 90) d'un corps sans animation de mort qui tombe sur le flanc : il part lentement, s'abat, rebondit à peine.
        /// </summary>
        public static double FallDegrees(double age, double seconds)
        {
            if (!(age > 0)) return 0;
            if (!(seconds > 0) || age >= seconds * 1.6) return 90;
            if (age < seconds) return 90 * Math.Pow(age / seconds, 2.4);
            return 90 - 7 * Math.Sin(Math.PI * (age - seconds) / (seconds * 0.6));
        }

        /// <summary>Le corps touche le sol (poussière, choc sourd) : à la fin de la chute par le code, plus tard dans une animation de mort.</summary>
        public static double LandingSeconds(ImpactTable table, bool animated) => animated ? 0.55 : table[ImpactValue.FallSeconds];

        /// <summary>Force de l'éclair de la matière à l'âge <paramref name="age"/> : plein tout de suite, éteint à la fin.</summary>
        public static double FlashAt(double age, double seconds) => age >= 0 && age < seconds ? (1 - age / seconds) * (1 - age / seconds) : 0;

        /// <summary>
        /// Couleur d'écran à poser sur un matériau de couleur <paramref name="own"/> pour que sa lumière soit multipliée par
        /// <paramref name="flash"/> à la force <paramref name="level"/> (0 : la sienne) ; bornée à <see cref="FlashCeiling"/>.
        /// </summary>
        public static double FlashChannel(double own, double flash, double level) =>
            Math.Min(FlashCeiling, LinearColor.ToScreen(LinearColor.ToLinear(Math.Max(0, own)) * (1 + (flash - 1) * Math.Max(0, Math.Min(1.5, level)))));

        public const double FlashCeiling = 2.2;

        // --- Particules ----------------------------------------------------------------------------------------------------------------

        /// <summary>Particules au plus pour un coup, et pour une image, sur l'ordinateur ; un téléphone en a la moitié, le PC modeste les trois cinquièmes.</summary>
        public const int MaxParticles = 40, MaxFrameParticles = 96;

        /// <summary>Étincelles et débris d'un coup selon la matière, la force et la machine (<paramref name="load"/> : <c>SceneLoad.Particles</c>).</summary>
        public static (int Sparks, int Chips) Burst(ImpactTable table, ImpactMatter matter, ImpactForce force, ImpactGuard guard, double load)
        {
            MatterLook look = Look(matter);
            double k = guard == ImpactGuard.Parried ? 1.8 : force == ImpactForce.Light ? 1 : force == ImpactForce.Heavy ? 1.7 : 2.2;
            k *= table[ImpactValue.Sparks] * Math.Max(0, Math.Min(1, load));
            int sparks = Math.Min(MaxParticles, (int)Math.Ceiling(look.Sparks * k)), chips = (int)Math.Ceiling(look.Chips * k);
            return (sparks, Math.Min(MaxParticles - sparks, chips));
        }

        /// <summary>
        /// Opacité (0 à 1) d'un débris au point (<paramref name="u"/>, <paramref name="v"/>) de son image : un éclat à cinq côtés inégaux, bords
        /// nets, loin des bords de l'image.
        /// </summary>
        public static double ChipAlpha(double u, double v)
        {
            double inside = 1;
            foreach ((double nx, double ny, double d) in ChipSides)
                inside = Math.Min(inside, d - ((u - 0.5) * nx + (v - 0.5) * ny));
            return Math.Max(0, Math.Min(1, inside * 24));
        }

        /// <summary>Côtés du débris : normale et distance au milieu.</summary>
        private static readonly (double X, double Y, double Distance)[] ChipSides =
        {
            (0.97, 0.24, 0.36), (0.1, 0.99, 0.25), (-0.86, 0.51, 0.34), (-0.6, -0.8, 0.3), (0.5, -0.87, 0.24),
        };

        /// <summary>Un coup dont l'éclair passe avant les autres (<see cref="FlashGate.Ask"/>).</summary>
        public static bool Vital(ImpactForce force, ImpactGuard guard) => force >= ImpactForce.Critical || guard == ImpactGuard.Parried || guard == ImpactGuard.Broken;

        /// <summary>Un coup lourd qui passe soulève la poussière sous sa cible.</summary>
        public static bool Dusts(ImpactForce force, ImpactGuard guard) => guard != ImpactGuard.Parried && force != ImpactForce.Light;

        /// <summary>Une compétence qui laisse une traînée pleine ; les autres n'en laissent qu'une trace.</summary>
        public static double Trail(string? skillId, bool ultimate)
        {
            string id = skillId ?? string.Empty;
            return ultimate || id.IndexOf("frappe", StringComparison.Ordinal) >= 0 || id.IndexOf("contrecoup", StringComparison.Ordinal) >= 0 ? 1 : 0.3;
        }

        // --- Geste ---------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Instant (s) où commence le geste d'une frappe du héros. Le moteur blesse au tick qui suit la touche ; joué depuis son début, le geste
        /// ne touchait qu'une demi-seconde après le nombre. L'armé est sauté (le fondu l'esquisse) pour que l'arme touche <c>geste.avance</c> après la touche.
        /// </summary>
        public static double StrikeStart(ImpactTable table, double length) => Math.Max(0, Contact(table, length) - table[ImpactValue.GestureLead]);

        /// <summary>Instant du contact dans un geste de cette longueur : celui sur lequel les adversaires calent déjà le leur, plus tôt dans un geste court.</summary>
        public static double Contact(ImpactTable table, double length) => Math.Min(table[ImpactValue.GestureContact], 0.4 * Math.Max(0, length));

        /// <summary>Attente (s) avant de montrer un coup du héros, pour qu'il tombe avec son arme ; jamais plus que l'avance du geste.</summary>
        public static double ContactDelay(ImpactTable table, double sinceStrike)
        {
            double lead = table[ImpactValue.GestureLead];
            return sinceStrike >= 0 && sinceStrike < lead ? lead - sinceStrike : 0;
        }

        // --- Caméra --------------------------------------------------------------------------------------------------------------------

        /// <summary>Poussée de la caméra (m) dans le sens du coup : donnée par le héros, ou reçue ; un coup entre deux autres ne la bouge pas.</summary>
        public static double KickMetres(ImpactTable table, in Impact hit, ImpactForce force, bool onHero, bool byHero, ImpactStrength strength)
        {
            double k = Scale(strength);
            if (onHero)
            {
                double taken = table[ImpactValue.CameraTaken];
                if (hit.Guard == ImpactGuard.Blocked) return taken * 0.35 * k;
                if (hit.Guard != ImpactGuard.None) return taken * 0.7 * k;
                return taken * (force == ImpactForce.Light ? 0.4 : force == ImpactForce.Heavy ? 0.75 : 1) * k;
            }
            if (!byHero) return 0;
            double given = table[ImpactValue.CameraGiven];
            return given * (force == ImpactForce.Light ? 0.4 : force == ImpactForce.Heavy ? 1 : 1.5) * k;
        }

        /// <summary>Resserrement du champ (degrés) : critique ou coup de grâce du héros, parade parfaite.</summary>
        public static double FovDegrees(ImpactTable table, in Impact hit, ImpactForce force, bool onHero, bool byHero, ImpactStrength strength)
        {
            double k = Scale(strength);
            if (onHero) return hit.Guard == ImpactGuard.Parried ? table[ImpactValue.FovParried] * k : 0;
            if (!byHero || hit.Guard != ImpactGuard.None) return 0;
            return force == ImpactForce.Lethal ? table[ImpactValue.FovLethal] * k : force == ImpactForce.Critical ? table[ImpactValue.FovCritical] * k : 0;
        }

        // --- Bords de l'écran ----------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Force des quatre bords (devant : le haut ; droite ; derrière : le bas ; gauche) pour un coup de direction
        /// (<paramref name="directionX"/>, <paramref name="directionZ"/>), vu par une caméra tournée de <paramref name="yaw"/> degrés : le bord
        /// d'où il vient. Sans direction, les quatre, à moitié.
        /// </summary>
        public static (double Front, double Right, double Back, double Left) Edges(double directionX, double directionZ, double yaw)
        {
            if (directionX == 0 && directionZ == 0) return (0.5, 0.5, 0.5, 0.5);
            (double right, double forward) = InView(-directionX, -directionZ, yaw);
            return (Side(forward), Side(right), Side(-forward), Side(-right));
        }

        private static double Side(double cosine) => cosine <= 0.2 ? 0 : Smooth((cosine - 0.2) / 0.8);

        /// <summary>Direction du sol dans le repère de la vue : à droite, devant.</summary>
        public static (double Right, double Forward) InView(double x, double z, double yaw)
        {
            double a = yaw * Math.PI / 180, sin = Math.Sin(a), cos = Math.Cos(a);
            return (x * cos - z * sin, x * sin + z * cos);
        }

        /// <summary>Force des bords : un coup qui passe, à peine un coup gardé, rien pour une parade parfaite.</summary>
        public static double EdgePower(ImpactTable table, ImpactForce force, ImpactGuard guard, ImpactStrength strength)
        {
            if (guard == ImpactGuard.Parried) return 0;
            double k = guard == ImpactGuard.Blocked ? 0.25 : force == ImpactForce.Light ? 0.55 : 1;
            return Math.Min(0.8, table[ImpactValue.EdgePower]) * k * Scale(strength);
        }

        // --- Sons ----------------------------------------------------------------------------------------------------------------------

        /// <summary>Au-delà de cette distance (m), un coup entre deux autres ne se montre ni ne s'entend.</summary>
        public const double Far = 28;

        /// <summary>Coups sonorisés au plus par image : une onde sur cinq loups ne fait pas quinze voix.</summary>
        public const int MaxHeard = 2;

        /// <summary>Volume d'un coup à <paramref name="metres"/> du héros : entier jusqu'à 4 m, nul à <see cref="Far"/>.</summary>
        public static double Loudness(double metres)
        {
            if (!(metres > 4)) return 1;
            double x = Math.Max(0, 1 - (metres - 4) / (Far - 4));
            return x * x;
        }

        /// <summary>Place du son entre l'oreille gauche (-0,6) et la droite (0,6), jamais tout d'un côté.</summary>
        public static double Pan(double x, double z, double yaw)
        {
            double length = Math.Sqrt(x * x + z * z);
            if (length < 0.5) return 0;
            return 0.6 * InView(x / length, z / length, yaw).Right;
        }

        /// <summary>
        /// Volume des deux couches qui sonnent à l'impact (la première, le souffle de l'arme, est partie avec le geste) : choc de la matière, grave
        /// du poids. Une garde sonne clair et sans grave ; un coup léger n'a presque pas de grave.
        /// </summary>
        public static (double Matter, double Low) Layers(ImpactTable table, ImpactForce force, ImpactGuard guard)
        {
            double matter = table[ImpactValue.SoundMatter] * (force == ImpactForce.Light && guard == ImpactGuard.None ? 0.75 : 1);
            double low = guard == ImpactGuard.Blocked ? 0 : guard == ImpactGuard.Parried ? 0.5
                : force == ImpactForce.Light && guard == ImpactGuard.None ? 0.2 : force == ImpactForce.Heavy ? 0.75 : 1;
            return (matter, low * table[ImpactValue.SoundLow]);
        }

        /// <summary>Le bruitage du choc.</summary>
        public static ImpactSound SoundOf(ImpactMatter matter, ImpactGuard guard) =>
            guard == ImpactGuard.Blocked ? ImpactSound.Shield : ImpactSound.Flesh + (int)matter;

        /// <summary>Le grave d'un coup.</summary>
        public static ImpactSound LowOf(ImpactForce force) =>
            force == ImpactForce.Lethal ? ImpactSound.LowLethal : force == ImpactForce.Critical ? ImpactSound.LowCritical : ImpactSound.LowHeavy;

        // --- Nombres et réglage --------------------------------------------------------------------------------------------------------

        /// <summary>Taille du nombre de dégâts : un coup lourd s'écrit plus gros qu'un léger.</summary>
        public static double NumberSize(ImpactForce force) =>
            force == ImpactForce.Light ? 0.9 : force == ImpactForce.Heavy ? 1.15 : force == ImpactForce.Critical ? 1.4 : 1.5;

        /// <summary>Le réglage gardé dans les préférences ; un nombre inconnu vaut le réglage par défaut.</summary>
        public static ImpactStrength StrengthOf(int saved) => saved == 1 ? ImpactStrength.Soft : saved == 2 ? ImpactStrength.None : ImpactStrength.Full;

        public static ImpactStrength Next(ImpactStrength strength) => (ImpactStrength)(((int)strength + 1) % 3);

        internal static double Smooth(double x)
        {
            x = Math.Max(0, Math.Min(1, x));
            return x * x * (3 - 2 * x);
        }
    }
}
