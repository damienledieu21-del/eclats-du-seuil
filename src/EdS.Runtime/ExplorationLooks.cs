using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Exploration;

namespace EdS.Runtime
{
    /// <summary>V3.19 : genre d'une marque de l'exploration dans la scène (formes simples en attendant des modèles).</summary>
    public enum ExplorationMarkKind
    {
        Treasure = 0,
        TreasureOpened,
        Stone,
        StoneRead,
        PuzzleElement,
        Trace,
        Den,

        /// <summary>V3.24.1 : cloche des Sept Couronnes pas encore sonnée (<see cref="ExplorationMark.Value"/> : sa note).</summary>
        Bell,

        /// <summary>V3.24.1 : cloche sonnée (dorée).</summary>
        BellRung,

        /// <summary>V3.24.1 : la salle cachée des Sept Couronnes, ouverte par les sept cloches (<see cref="ExplorationMark.Value"/> : 1 une fois fouillée).</summary>
        Hall,

        /// <summary>V3.24.1 : le Cerf d'Aube, descendu des hautes pierres, qui attend qu'on ouvre la salle.</summary>
        Stag,

        /// <summary>V3.24.8 : un Écho-souvenir pas encore regardé (<see cref="ExplorationMark.Look"/> : sa silhouette ; <see cref="ExplorationMark.Value"/> : sa place au livre).</summary>
        Echo,

        /// <summary>V3.24.8 : un Écho-souvenir déjà regardé (plus pâle ; il se revoit).</summary>
        EchoSeen,
    }

    /// <summary>V3.23.26 : neige d'un trésor « sous la neige d'hiver » (le coffre des bergers).</summary>
    public enum TreasureSnow
    {
        /// <summary>Pas de neige : un trésor ordinaire (hors de l'hiver, le coffre des bergers ouvert est un coffre comme les autres).</summary>
        None = 0,

        /// <summary>Enfoui : un dôme de neige tassée, un coin du couvercle qui dépasse ; F le dégage et l'ouvre.</summary>
        Buried = 1,

        /// <summary>Dégagé : ouvert l'hiver, la neige repoussée en bourrelet autour.</summary>
        Dug = 2,
    }

    /// <summary>
    /// V3.19 : une marque de l'exploration à dessiner (trésor, pierre, élément d'énigme, trace, tanière) : sa place, son allure et son état
    /// (élément : face, plaque allumée, appuis ; symbole choisi ou associé). Affichage seulement.
    /// </summary>
    public sealed class ExplorationMark
    {
        /// <summary>Clé stable de la marque (« treasure/cache_du_saule », « puzzle/leviers/b », « hunt/piste/3 ») : l'affichage la reconstruit si son état change.</summary>
        public string Key { get; }

        public ExplorationMarkKind Kind { get; }
        public double X { get; }
        public double Z { get; }

        /// <summary>Allure : trésor (« coffre »…), énigme (« leviers »…), trace (« empreintes »…), époque d'une pierre.</summary>
        public string Look { get; }

        /// <summary>Élément d'énigme : valeur de l'état (face, plaque allumée, appuis, associé) ; 0 sinon.</summary>
        public int Value { get; }

        /// <summary>Élément d'énigme : faces (pierres), 2 (plaques), 0 sinon.</summary>
        public int Faces { get; }

        /// <summary>Symbole choisi (premier d'une paire), ou trace la plus proche à suivre.</summary>
        public bool Active { get; }

        /// <summary>Lacet (degrés), tiré de la clé : chaque coffre, chaque pierre a son angle, toujours le même.</summary>
        public double Yaw { get; }

        /// <summary>V3.24.1 : hauteur au-dessus du sol (m) : une cloche pendue dans un clocher, à une branche ; 0 sinon.</summary>
        public double Height { get; }

        /// <summary>V3.23.26 : neige d'un trésor « sous la neige d'hiver » (<see cref="ExplorationLooks.SnowOf"/>).</summary>
        public TreasureSnow Snow { get; }

        public ExplorationMark(string key, ExplorationMarkKind kind, double x, double z, string look, int value = 0, int faces = 0, bool active = false, double? yaw = null,
            double height = 0, TreasureSnow snow = TreasureSnow.None)
        {
            Height = height;
            Snow = snow;
            Key = key ?? throw new ArgumentNullException(nameof(key));
            Kind = kind;
            X = x;
            Z = z;
            Look = look ?? string.Empty;
            Value = value;
            Faces = faces;
            Active = active;
            Yaw = yaw ?? ExplorationLooks.YawOf(key);
        }

        /// <summary>Signature de l'état dessiné : une marque dont la signature change est reconstruite.</summary>
        public string State => $"{Kind}/{Look}/{Value}/{Active}/{Snow}";
    }

    /// <summary>
    /// V3.19 : règles pures d'affichage de l'exploration (testées sans Unity) : portée de dessin, tailles des formes simples, couleurs,
    /// angle, ligne d'état d'une énigme. Les modèles 3D à faire (coffres, cache, urne, pierres gravées, leviers, plaques, cloches, braseros,
    /// traces) sont listés dans la PR du V3.19 ; d'ici là, des formes simples de la même taille.
    /// </summary>
    public static class ExplorationLooks
    {
        /// <summary>
        /// V3.23.26 (décision de Damien du 19 décembre 2026) : un trésor qui ne se trouve qu'en hiver (sa seule saison : « winter », le coffre
        /// des bergers) est sous la neige d'hiver.
        /// </summary>
        public static bool UnderWinterSnow(DiscoveryConditions conditions) =>
            conditions != null && conditions.Seasons.Count == 1 && conditions.Seasons[0] == "winter";

        /// <summary>
        /// V3.23.26 : neige montrée sur un trésor : un trésor d'hiver (<see cref="UnderWinterSnow"/>) l'hiver (<paramref name="season"/> : 3)
        /// et dehors (<paramref name="outside"/>) est enfoui tant qu'il n'est pas ouvert, dégagé une fois ouvert ; hors de l'hiver (ou à
        /// l'abri), un trésor ordinaire.
        /// </summary>
        public static TreasureSnow SnowOf(DiscoveryConditions conditions, bool opened, int season, bool outside) =>
            !outside || season != 3 || !UnderWinterSnow(conditions) ? TreasureSnow.None : opened ? TreasureSnow.Dug : TreasureSnow.Buried;

        /// <summary>
        /// V3.23.26 : le dôme de neige d'un trésor enfoui : rayon (m) et hauteur (m) d'après la taille du trésor (<paramref name="length"/>,
        /// <paramref name="width"/>, <paramref name="height"/>) : il le couvre en entier, un coin du couvercle dépassant de 0,08 m.
        /// </summary>
        public static (double Radius, double Height) Dome(double length, double width, double height)
        {
            double l = Math.Max(0.1, length), w = Math.Max(0.1, width), h = Math.Max(0.1, height);
            return (0.5 * Math.Sqrt(l * l + w * w) + 0.25, h + 0.12);
        }

        /// <summary>Marques dessinées à moins de <see cref="ShowRange"/> m de la caméra.</summary>
        public const double ShowRange = 70;

        /// <summary>Lacet tiré de la clé (FNV-1a), en degrés entiers : déterministe, sans hasard.</summary>
        public static double YawOf(string key)
        {
            uint h = 2166136261;
            foreach (char c in key ?? string.Empty) { h ^= c; h *= 16777619; }
            return h % 360;
        }

        /// <summary>Taille (longueur, largeur, hauteur, en mètres) de la forme simple d'une marque.</summary>
        public static (double Length, double Width, double Height) Size(ExplorationMarkKind kind, string look)
        {
            switch (kind)
            {
                case ExplorationMarkKind.Treasure:
                case ExplorationMarkKind.TreasureOpened:
                    return look switch
                    {
                        "cache" => (0.9, 0.9, 0.35),
                        "urne" => (0.6, 0.6, 0.8),
                        "sac" => (0.6, 0.5, 0.5),
                        "reliquaire" => (0.7, 0.45, 0.6),
                        "bourse" => (0.3, 0.3, 0.25),
                        _ => (1.0, 0.6, 0.65),   // coffre
                    };
                case ExplorationMarkKind.Stone:
                case ExplorationMarkKind.StoneRead:
                    return (0.9, 0.35, 1.7);
                case ExplorationMarkKind.PuzzleElement:
                    return look switch
                    {
                        "leviers" => (0.3, 0.3, 1.1),
                        "plaques" => (1.2, 1.2, 0.08),
                        "pierres" => (0.8, 0.8, 1.0),
                        "phrase" => (0.7, 0.3, 1.2),
                        "symboles" => (0.6, 0.6, 1.4),
                        "cloches" => (0.6, 0.6, 1.8),
                        _ => (0.7, 0.7, 0.9),   // braseros
                    };
                case ExplorationMarkKind.Den:
                    return (2.4, 1.8, 1.2);
                case ExplorationMarkKind.Bell:
                case ExplorationMarkKind.BellRung:
                    return (1.1, 1.1, 1.3);   // V3.24.1 : la cloche (diamètre à la lèvre, hauteur), sous son joug
                case ExplorationMarkKind.Hall:
                    return (12.0, 12.0, 3.2);   // V3.24.1 : le cercle des sept piliers couronnés, l'escalier au centre
                case ExplorationMarkKind.Stag:
                    return (2.2, 0.7, 2.4);   // V3.24.1 : le Cerf d'Aube, bois compris
                case ExplorationMarkKind.Echo:
                case ExplorationMarkKind.EchoSeen:
                    return MemoryEchoLooks.Size(look);   // V3.24.8 : la silhouette d'un Écho-souvenir
                default:   // traces
                    return look switch
                    {
                        "branches" => (1.2, 0.2, 0.9),
                        "sang" => (0.7, 0.5, 0.02),
                        "poils" => (0.4, 0.3, 0.2),
                        "griffures" => (0.2, 0.8, 1.6),
                        "terre" => (1.1, 0.9, 0.15),
                        _ => (0.9, 0.5, 0.02),   // empreintes
                    };
            }
        }

        /// <summary>Couleur (r, g, b de 0 à 1) de la forme simple d'une marque.</summary>
        public static (double R, double G, double B) Color(ExplorationMarkKind kind, string look, int value, bool active)
        {
            switch (kind)
            {
                case ExplorationMarkKind.Treasure: return look == "urne" ? (0.55, 0.36, 0.24) : look == "reliquaire" ? (0.72, 0.6, 0.3) : (0.45, 0.3, 0.17);
                case ExplorationMarkKind.TreasureOpened: return (0.3, 0.22, 0.15);
                case ExplorationMarkKind.Stone: return (0.52, 0.5, 0.46);
                case ExplorationMarkKind.StoneRead: return (0.6, 0.58, 0.5);
                case ExplorationMarkKind.Den: return (0.22, 0.18, 0.14);
                case ExplorationMarkKind.Bell: return (0.36, 0.42, 0.34);   // V3.24.1 : bronze vert-de-gris, endormie
                case ExplorationMarkKind.BellRung: return (0.86, 0.68, 0.3);   // sonnée : bronze doré
                case ExplorationMarkKind.Hall: return (0.82, 0.8, 0.74);   // pierre blanche des Sept Couronnes
                case ExplorationMarkKind.Stag: return (0.97, 0.9, 0.72);   // pelage pâle de l'aube
                case ExplorationMarkKind.Echo: return MemoryEchoLooks.Tint(look, false);   // V3.24.8 : blanc bleuté, lueur violette
                case ExplorationMarkKind.EchoSeen: return MemoryEchoLooks.Tint(look, true);
                case ExplorationMarkKind.Trace:
                    return look == "sang" ? (0.45, 0.05, 0.04) : look == "branches" ? (0.42, 0.3, 0.18) : look == "poils" ? (0.85, 0.85, 0.82) : (0.25, 0.2, 0.15);
                default:
                    if (active) return (0.95, 0.8, 0.35);   // symbole choisi
                    return value > 0 ? (0.55, 0.75, 0.95) : (0.4, 0.4, 0.45);   // allumé, abaissé, tourné, associé
            }
        }

        /// <summary>V3.24.1 : lacet (degrés, sens du jeu : 0 vers +z, 90 vers +x) pour regarder de (x, z) vers (tx, tz).</summary>
        public static double FacingYaw(double x, double z, double tx, double tz)
        {
            double yaw = Math.Atan2(tx - x, tz - z) * 180 / Math.PI;
            return Math.Round(yaw < 0 ? yaw + 360 : yaw, 1);
        }

        /// <summary>V3.24.1 : fréquence (Hz) de la fondamentale de la note <paramref name="tone"/> d'une cloche (0, la plus grave, à 6).</summary>
        public static double BellHertz(int tone) => tone switch
        {
            0 => 196.0, 1 => 220.0, 2 => 261.63, 3 => 293.66, 4 => 329.63, 5 => 392.0, 6 => 440.0,
            _ => throw new ArgumentOutOfRangeException(nameof(tone)),
        };

        /// <summary>V3.24.1 : durée (s) d'un coup de cloche.</summary>
        public const double BellSeconds = 4.0;

        /// <summary>
        /// V3.24.1 : un coup de la cloche de note <paramref name="tone"/>, en échantillons mono de -1 à 1 à <paramref name="rate"/> Hz : la
        /// fondamentale (<see cref="BellHertz"/>) et ses partiels inharmoniques de cloche (×0,5 le bourdon, ×1,2 la tierce mineure, ×1,5, ×2,
        /// ×2,7), chacun s'éteignant à son rythme, attaque nette sans clic. Pur et déterministe (synthèse, aucun son acheté).
        /// </summary>
        public static float[] BellStrike(int tone, int rate = 22050)
        {
            if (rate < 8000 || rate > 96000) throw new ArgumentOutOfRangeException(nameof(rate));
            double f = BellHertz(tone);
            int n = (int)(BellSeconds * rate);
            var data = new float[n];
            double[] ratio = { 0.5, 1.0, 1.2, 1.5, 2.0, 2.7 }, gain = { 0.35, 0.5, 0.25, 0.18, 0.12, 0.07 }, decay = { 0.7, 1.1, 1.7, 2.2, 3.0, 4.5 };
            double peak = 0;
            var raw = new double[n];
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)rate, v = 0;
                for (int k = 0; k < ratio.Length; k++) v += gain[k] * Math.Exp(-decay[k] * t) * Math.Sin(2 * Math.PI * f * ratio[k] * t);
                v *= Math.Min(1, t * 400);
                raw[i] = v;
                peak = Math.Max(peak, Math.Abs(v));
            }
            for (int i = 0; i < n; i++) data[i] = peak > 0 ? (float)(raw[i] / peak * 0.85) : 0f;
            return data;
        }

        /// <summary>
        /// Ligne d'état d'une énigme (« Leviers : 2 sur 4 », la phrase reconstituée, « Paires : 1 sur 3 ») ; <paramref name="text"/> rend le
        /// texte d'une clé, <paramref name="name"/> le nom d'un élément.
        /// </summary>
        public static string Status(Puzzle p, PuzzleState s, Func<string, string> text, Func<PuzzleElement, string> name)
        {
            if (p is null) throw new ArgumentNullException(nameof(p));
            if (s is null) throw new ArgumentNullException(nameof(s));
            if (text is null) throw new ArgumentNullException(nameof(text));
            if (name is null) throw new ArgumentNullException(nameof(name));
            string title = text(p.Name);
            switch (p.PuzzleKind)
            {
                case PuzzleKind.Sequence:
                    if (p.Look == "phrase")
                    {
                        string said = string.Join(" ", p.Solution.Take(s.Cursor).Select(i => name(p.Elements[i])));
                        return $"{title} : « {said}{(s.Cursor < p.Solution.Count ? " …" : "")} »";
                    }
                    return string.Format(System.Globalization.CultureInfo.InvariantCulture, text("text.ui.v319.puzzle.status.sequence"), title, s.Cursor, p.Solution.Count);
                case PuzzleKind.Pairs:
                {
                    int pairs = p.Elements.Count / 2, matched = Enumerable.Range(0, s.Count).Count(i => s[i] == 1) / 2;
                    string line = string.Format(System.Globalization.CultureInfo.InvariantCulture, text("text.ui.v319.puzzle.status.pairs"), title, matched, pairs);
                    return s.Cursor >= 0 ? line + " · " + string.Format(System.Globalization.CultureInfo.InvariantCulture, text("text.ui.v319.puzzle.status.chosen"), name(p.Elements[s.Cursor])) : line;
                }
                default:
                {
                    int right = Enumerable.Range(0, s.Count).Count(i => s[i] == p.Elements[i].Target);
                    return string.Format(System.Globalization.CultureInfo.InvariantCulture, text("text.ui.v319.puzzle.status.align"), title, right, p.Elements.Count);
                }
            }
        }
    }
}
