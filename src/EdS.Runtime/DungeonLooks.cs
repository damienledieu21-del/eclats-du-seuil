using System;
using System.Collections.Generic;
using EdS.Data.Dungeons;
using EdS.World;

namespace EdS.Runtime
{
    /// <summary>V3.21 : genre d'une marque des donjons dans la scène (formes simples en attendant des modèles).</summary>
    public enum DungeonMarkKind
    {
        /// <summary>Le piège lui-même : dalle, fente, voûte fendue, bouche de gaz, lames, bord inondable.</summary>
        Trap = 0,

        /// <summary>Le mécanisme sur lequel on agit pour désarmer (une action).</summary>
        Mechanism,

        /// <summary>Le levier qui désarme, à part.</summary>
        Lever,

        /// <summary>Le sceau de l'Érance.</summary>
        Seal,

        /// <summary>V3.24.4 : la pierre de l'Héroïque, à côté du sceau.</summary>
        HeroicStone,
    }

    /// <summary>V3.21 : une marque des donjons à dessiner : sa place, son allure (genre de piège, état du sceau) et son état. Affichage seulement.</summary>
    public sealed class DungeonMark
    {
        /// <summary>Clé stable (« trap/dalles_des_humbles », « lever/…», « seal/chapelle ») : l'affichage la reconstruit si son état change.</summary>
        public string Key { get; }

        public DungeonMarkKind Kind { get; }
        public double X { get; }
        public double Z { get; }

        /// <summary>Piège : genre (« pointes »…) ; sceau : état (« sleeping », « ready », « awake », « resting »).</summary>
        public string Look { get; }

        /// <summary>Rayon du danger d'un piège (m) ; 0 sinon.</summary>
        public double Radius { get; }

        /// <summary>Armé (piège, mécanisme, levier encore à tirer) ; sceau : réveil possible ou en cours.</summary>
        public bool Armed { get; }

        /// <summary>Remarqué : le piège se montre en entier (indice, zone de danger) ; sinon, seul un détail trahit sa présence.</summary>
        public bool Noticed { get; }

        /// <summary>Sceau : rang du réveil (en cours ou prochain) ; 0 sinon.</summary>
        public int Rank { get; }

        /// <summary>État à comparer d'une image à l'autre.</summary>
        public string State => $"{Look}|{Armed}|{Noticed}|{Rank}";

        public DungeonMark(string key, DungeonMarkKind kind, double x, double z, string look, double radius = 0, bool armed = false, bool noticed = false, int rank = 0)
        {
            Key = key ?? throw new ArgumentNullException(nameof(key));
            Kind = kind;
            X = x;
            Z = z;
            Look = look ?? string.Empty;
            Radius = radius;
            Armed = armed;
            Noticed = noticed;
            Rank = rank;
        }
    }

    /// <summary>
    /// V3.21 : règles pures de l'affichage des donjons (testées) : marques à dessiner (pièges, mécanismes, leviers, sceau), tailles et
    /// couleurs. Un piège pas encore remarqué ne montre qu'un détail discret (« avec de l'attention ») ; remarqué, il montre sa zone de danger ;
    /// désarmé, il reste en place, éteint. L'annonce de chaque coup se voit déjà au sol (attaques annoncées du moteur).
    /// </summary>
    public static class DungeonLooks
    {
        /// <summary>Distance (m) au-delà de laquelle une marque n'est pas dessinée.</summary>
        public const double DrawDistance = 45.0;

        /// <summary>Les marques à dessiner autour de (<paramref name="x"/>, <paramref name="z"/>).</summary>
        public static IReadOnlyList<DungeonMark> Marks(IReadOnlyList<TrapState> traps, SealView? seal, double x, double z) => Marks(traps, seal, x, z, null);

        /// <summary>
        /// V3.24.4 : les marques à dessiner, avec la pierre de l'Héroïque <paramref name="stone"/> (allure : son état, « ready », « running »,
        /// « other », « sleeping » ; son donjon dans la clé, « heroic/&lt;donjon&gt; »).
        /// </summary>
        public static IReadOnlyList<DungeonMark> Marks(IReadOnlyList<TrapState> traps, SealView? seal, double x, double z, HeroicStoneView? stone)
        {
            var marks = new List<DungeonMark>();
            if (traps != null)
                foreach (TrapState t in traps)
                {
                    double tx = t.Trap.Position.X.Raw / 10000.0, tz = t.Trap.Position.Z.Raw / 10000.0;
                    if (Far(tx, tz, x, z)) continue;
                    string kind = DungeonTrap.KindId(t.Trap.Kind);
                    marks.Add(new DungeonMark("trap/" + t.Trap.Id, DungeonMarkKind.Trap, tx, tz, kind, t.Trap.Reach.Raw / 10000.0, t.Armed, t.Noticed));
                    double dx = t.Trap.Disarm.Position.X.Raw / 10000.0, dz = t.Trap.Disarm.Position.Z.Raw / 10000.0;
                    bool lever = t.Trap.Disarm.Kind == DisarmKind.Lever;
                    marks.Add(new DungeonMark((lever ? "lever/" : "mechanism/") + t.Trap.Id, lever ? DungeonMarkKind.Lever : DungeonMarkKind.Mechanism, dx, dz, kind, 0,
                        t.Armed, t.Noticed || lever));
                }
            if (seal != null && !Far(seal.X, seal.Z, x, z))
                marks.Add(new DungeonMark("seal/" + seal.Dungeon, DungeonMarkKind.Seal, seal.X, seal.Z, SealLook(seal.State), 1.6,
                    seal.State == SealState.Ready || seal.State == SealState.Awake, true, seal.Rank));
            if (stone != null && !Far(stone.X, stone.Z, x, z))
                marks.Add(new DungeonMark("heroic/" + stone.Dungeon, DungeonMarkKind.HeroicStone, stone.X, stone.Z, StoneLook(stone.State), 0.6,
                    stone.State == HeroicStoneState.Ready || stone.State == HeroicStoneState.Running, true));
            return marks;
        }

        /// <summary>V3.24.4 : allure de la pierre de l'Héroïque selon son état.</summary>
        public static string StoneLook(HeroicStoneState state) => state switch
        {
            HeroicStoneState.Ready => "ready",
            HeroicStoneState.Running => "running",
            HeroicStoneState.OtherMode => "other",
            _ => "sleeping",
        };

        private static bool Far(double ax, double az, double bx, double bz) => (ax - bx) * (ax - bx) + (az - bz) * (az - bz) > DrawDistance * DrawDistance;

        public static string SealLook(SealState state) => state switch
        {
            SealState.Ready => "ready",
            SealState.Awake => "awake",
            SealState.Resting => "resting",
            _ => "sleeping",
        };

        /// <summary>Couleur d'une marque (composantes dans [0, 1]).</summary>
        public static (double R, double G, double B) Color(DungeonMarkKind kind, string look, bool armed)
        {
            if (kind == DungeonMarkKind.HeroicStone) return (0.42, 0.4, 0.44);   // V3.24.4 : pierre grise ; sa lueur dit son état (HeroicLooks.StoneGlow)
            if (kind == DungeonMarkKind.Seal)
                return look switch
                {
                    "ready" => (0.62, 0.38, 0.95),    // violet du Seuil : il appelle
                    "awake" => (0.92, 0.22, 0.28),    // rouge : l'Érance est en cours
                    "resting" => (0.45, 0.4, 0.55),   // terni : il se recharge
                    _ => (0.35, 0.35, 0.38),          // pierre morte : il dort
                };
            if (!armed) return (0.32, 0.32, 0.32);   // désarmé : éteint
            if (kind != DungeonMarkKind.Trap) return (0.72, 0.55, 0.25);   // laiton du mécanisme, du levier
            return look switch
            {
                "pointes" => (0.55, 0.5, 0.46),
                "flechettes" => (0.3, 0.26, 0.22),
                "pierres" => (0.5, 0.47, 0.42),
                "gaz" => (0.45, 0.62, 0.3),
                "lames" => (0.68, 0.7, 0.74),
                "maree" => (0.2, 0.36, 0.5),
                _ => (0.5, 0.5, 0.5),
            };
        }

        /// <summary>Taille (m) d'une marque : longueur, largeur, hauteur.</summary>
        public static (double Length, double Width, double Height) Size(DungeonMarkKind kind, string look) => kind switch
        {
            DungeonMarkKind.Seal => (2.2, 2.2, 0.25),
            DungeonMarkKind.HeroicStone => (HeroicLooks.StoneSize.Width, HeroicLooks.StoneSize.Depth, HeroicLooks.StoneSize.Height),
            DungeonMarkKind.Lever => (0.25, 0.25, 1.1),
            DungeonMarkKind.Mechanism => (0.4, 0.4, 0.35),
            _ => look switch
            {
                "pointes" => (2.0, 2.0, 0.08),
                "flechettes" => (0.5, 0.15, 0.25),
                "pierres" => (1.2, 1.2, 0.5),
                "gaz" => (0.8, 0.8, 0.2),
                "lames" => (1.6, 0.1, 0.8),
                "maree" => (1.0, 1.0, 0.05),
                _ => (0.5, 0.5, 0.5),
            },
        };
    }
}
