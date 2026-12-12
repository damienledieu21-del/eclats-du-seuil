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

        public ExplorationMark(string key, ExplorationMarkKind kind, double x, double z, string look, int value = 0, int faces = 0, bool active = false, double? yaw = null)
        {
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
        public string State => $"{Kind}/{Look}/{Value}/{Active}";
    }

    /// <summary>
    /// V3.19 : règles pures d'affichage de l'exploration (testées sans Unity) : portée de dessin, tailles des formes simples, couleurs,
    /// angle, ligne d'état d'une énigme. Les modèles 3D à faire (coffres, cache, urne, pierres gravées, leviers, plaques, cloches, braseros,
    /// traces) sont listés dans la PR du V3.19 ; d'ici là, des formes simples de la même taille.
    /// </summary>
    public static class ExplorationLooks
    {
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
                case ExplorationMarkKind.Trace:
                    return look == "sang" ? (0.45, 0.05, 0.04) : look == "branches" ? (0.42, 0.3, 0.18) : look == "poils" ? (0.85, 0.85, 0.82) : (0.25, 0.2, 0.15);
                default:
                    if (active) return (0.95, 0.8, 0.35);   // symbole choisi
                    return value > 0 ? (0.55, 0.75, 0.95) : (0.4, 0.4, 0.45);   // allumé, abaissé, tourné, associé
            }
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
