using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>
    /// Étals d'artisan (essai du 22 décembre 2026) : une case de l'image commune des étals (pixels, origine en haut à gauche) ;
    /// <see cref="MetersU"/> × <see cref="MetersV"/> : la taille réelle de la case pour une matière qui a un fil (bois, moellons), 0 si l'image
    /// entière habille la forme.
    /// </summary>
    public readonly struct StallCell
    {
        public StallCell(string name, int x, int y, int w, int h, double metersU = 0, double metersV = 0)
        {
            Name = name;
            X = x;
            Y = y;
            W = w;
            H = h;
            MetersU = metersU;
            MetersV = metersV;
        }

        public string Name { get; }
        public int X { get; }
        public int Y { get; }
        public int W { get; }
        public int H { get; }
        public double MetersU { get; }
        public double MetersV { get; }
    }

    /// <summary>
    /// L'image commune des étals (<c>Resources/EdsEtals/etals</c>), dessinée par <c>scripts/atelier/etals/etals_matieres.py</c> : bois, toiles,
    /// nappes, pancartes peintes et petites matières. Une seule matière pour un étal entier (un seul lot de rendu). La table est celle de
    /// <c>scripts/atelier/etals/cases.json</c> (vérifié par un test). Sans Unity.
    /// </summary>
    public static class StallAtlas
    {
        /// <summary>Image dans les ressources du jeu (sans extension).</summary>
        public const string Resource = "EdsEtals/etals";

        /// <summary>Côté de l'image (px).</summary>
        public const int Size = 2048;

        /// <summary>Marge (px) laissée au bord d'une case : au loin, les mipmaps ne mêlent pas la case voisine.</summary>
        public const int Inset = 4;

        public static IReadOnlyList<StallCell> All { get; } = new[]
        {
            new StallCell("enseigne_cuisine", 0, 0, 512, 256),
            new StallCell("enseigne_forge", 512, 0, 512, 256),
            new StallCell("enseigne_herboristerie", 0, 256, 512, 256),
            new StallCell("enseigne_bucheronnage", 512, 256, 512, 256),
            new StallCell("enseigne_taille_de_pierre", 0, 512, 512, 256),
            new StallCell("enseigne_peche", 512, 512, 512, 256),
            new StallCell("enseigne_minage", 0, 768, 512, 256),
            new StallCell("enseigne_a_louer", 512, 768, 512, 256),
            new StallCell("toile_cuisine", 1024, 0, 256, 256),
            new StallCell("toile_forge", 1280, 0, 256, 256),
            new StallCell("toile_herboristerie", 1024, 256, 256, 256),
            new StallCell("toile_bucheronnage", 1280, 256, 256, 256),
            new StallCell("toile_taille_de_pierre", 1024, 512, 256, 256),
            new StallCell("toile_peche", 1280, 512, 256, 256),
            new StallCell("toile_minage", 1024, 768, 256, 256),
            new StallCell("toile_nue", 1280, 768, 256, 256),
            new StallCell("nappe_cuisine", 1536, 0, 256, 256),
            new StallCell("nappe_forge", 1792, 0, 256, 256),
            new StallCell("nappe_herboristerie", 1536, 256, 256, 256),
            new StallCell("nappe_bucheronnage", 1792, 256, 256, 256),
            new StallCell("nappe_taille_de_pierre", 1536, 512, 256, 256),
            new StallCell("nappe_peche", 1792, 512, 256, 256),
            new StallCell("nappe_minage", 1536, 768, 256, 256),
            new StallCell("ardoise", 1792, 768, 256, 128),
            new StallCell("ruban", 1792, 896, 256, 128),
            new StallCell("planches", 0, 1024, 512, 512, 1.2, 1.2),
            new StallCell("poutre", 512, 1024, 1024, 128, 2.6, 0.33),
            new StallCell("bois_sombre", 512, 1152, 1024, 128, 2.6, 0.33),
            new StallCell("bois_clair", 512, 1280, 512, 256, 1, 0.5),
            new StallCell("osier", 1024, 1280, 256, 256),
            new StallCell("moellon", 1280, 1280, 256, 256, 0.8, 0.8),
            new StallCell("dalle", 1536, 1024, 256, 256),
            new StallCell("boule", 1792, 1024, 256, 256),
            new StallCell("galette", 1536, 1280, 256, 256),
            new StallCell("tarte", 1792, 1280, 256, 256),
            new StallCell("croute", 0, 1536, 128, 128),
            new StallCell("seigle", 128, 1536, 128, 128),
            new StallCell("doree", 256, 1536, 128, 128),
            new StallCell("feuillete", 384, 1536, 128, 128),
            new StallCell("creme", 512, 1536, 128, 128),
            new StallCell("pomme", 640, 1536, 128, 128),
            new StallCell("cerise", 768, 1536, 128, 128),
            new StallCell("sucre", 896, 1536, 128, 128),
            new StallCell("fer", 1024, 1536, 128, 128),
            new StallCell("fer_clair", 1152, 1536, 128, 128),
            new StallCell("suie", 1280, 1536, 128, 128),
            new StallCell("cuivre", 1408, 1536, 128, 128),
            new StallCell("argent", 1536, 1536, 128, 128),
            new StallCell("or", 1664, 1536, 128, 128),
            new StallCell("laiton", 1792, 1536, 128, 128),
            new StallCell("charbon", 1920, 1536, 128, 128),
            new StallCell("pierre", 0, 1664, 128, 128),
            new StallCell("pierre_sombre", 128, 1664, 128, 128),
            new StallCell("cristal", 256, 1664, 128, 128),
            new StallCell("eclat", 384, 1664, 128, 128),
            new StallCell("minerai_fer", 512, 1664, 128, 128),
            new StallCell("minerai_cuivre", 640, 1664, 128, 128),
            new StallCell("minerai_argent", 768, 1664, 128, 128),
            new StallCell("minerai_or", 896, 1664, 128, 128),
            new StallCell("verre_rouge", 1024, 1664, 128, 128),
            new StallCell("verre_vert", 1152, 1664, 128, 128),
            new StallCell("verre_bleu", 1280, 1664, 128, 128),
            new StallCell("verre_ambre", 1408, 1664, 128, 128),
            new StallCell("verre_or", 1536, 1664, 128, 128),
            new StallCell("verre_gris", 1664, 1664, 128, 128),
            new StallCell("liege", 1792, 1664, 128, 128),
            new StallCell("parchemin", 1920, 1664, 128, 128),
            new StallCell("feuille", 0, 1792, 128, 128),
            new StallCell("sauge", 128, 1792, 128, 128),
            new StallCell("fleur", 256, 1792, 128, 128),
            new StallCell("herbe_seche", 384, 1792, 128, 128),
            new StallCell("corde", 512, 1792, 128, 128),
            new StallCell("cuir", 640, 1792, 128, 128),
            new StallCell("lin", 768, 1792, 128, 128),
            new StallCell("torchon", 896, 1792, 128, 128),
            new StallCell("glace", 1024, 1792, 128, 128),
            new StallCell("gardon", 1152, 1792, 128, 128),
            new StallCell("perche", 1280, 1792, 128, 128),
            new StallCell("truite", 1408, 1792, 128, 128),
            new StallCell("brochet", 1536, 1792, 128, 128),
            new StallCell("lotte", 1664, 1792, 128, 128),
            new StallCell("omble", 1792, 1792, 128, 128),
            new StallCell("carpe", 1920, 1792, 128, 128),
            new StallCell("fume", 0, 1920, 128, 128),
            new StallCell("terre_cuite", 128, 1920, 128, 128),
            new StallCell("velours", 256, 1920, 128, 128),
            new StallCell("laine", 384, 1920, 128, 128),
            new StallCell("lanterne", 512, 1920, 128, 128),
            new StallCell("bois_bout", 640, 1920, 128, 128),
            new StallCell("os", 768, 1920, 128, 128),
            new StallCell("rune", 896, 1920, 128, 128),
            new StallCell("noir", 1024, 1920, 128, 128),
            new StallCell("farine", 1152, 1920, 128, 128),
            new StallCell("peinture", 1280, 1920, 128, 128),
        };

        private static readonly Dictionary<string, StallCell> ByName = Index();

        private static Dictionary<string, StallCell> Index()
        {
            var d = new Dictionary<string, StallCell>(StringComparer.Ordinal);
            foreach (StallCell c in All) d.Add(c.Name, c);
            return d;
        }

        public static bool Has(string? name) => name != null && ByName.ContainsKey(name);

        /// <summary>La case <paramref name="name"/> ; une faute de nom est une erreur du code (elle ne passe pas les tests).</summary>
        public static StallCell Cell(string name) =>
            ByName.TryGetValue(name, out StallCell c) ? c : throw new ArgumentException("Étals : case inconnue « " + name + " ».", nameof(name));

        /// <summary>Coordonnées de texture (origine en bas à gauche, comme Unity) du point (<paramref name="u"/>, <paramref name="v"/>) de la case.</summary>
        public static (double U, double V) Uv(StallCell c, double u, double v)
        {
            u = Math.Max(0, Math.Min(1, u));
            v = Math.Max(0, Math.Min(1, v));
            return ((c.X + Inset + u * (c.W - 2 * Inset)) / Size, 1 - (c.Y + Inset + (1 - v) * (c.H - 2 * Inset)) / Size);
        }
    }
}
