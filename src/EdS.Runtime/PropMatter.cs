using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>V3.28.1 : réglage du shader « EdS/Objet » pour un modèle du kit des dessous.</summary>
    public readonly struct KitMatter
    {
        public KitMatter(double nuance, double crystal, double smooth, double wet, (double R, double G, double B) tint, (double R, double G, double B) glow, double ore = 0)
        {
            Ore = ore;
            Nuance = nuance;
            Crystal = crystal;
            Smooth = smooth;
            Wet = wet;
            Tint = tint;
            Glow = glow;
        }

        /// <summary>Variation de teinte (0 à 2) : forte quand l'image livrée est presque unie.</summary>
        public double Nuance { get; }

        /// <summary>Part de cristal (0 à 1) : ses bleus et ses violets luisent.</summary>
        public double Crystal { get; }

        public double Smooth { get; }

        /// <summary>Humidité propre (0 à 1), en plus de celle du lieu.</summary>
        public double Wet { get; }

        /// <summary>Teinte qui multiplie l'image (couleur linéaire).</summary>
        public (double R, double G, double B) Tint { get; }

        /// <summary>Lueur des cristaux (couleur linéaire, force comprise) ; sur un filon, la couleur de son métal.</summary>
        public (double R, double G, double B) Glow { get; }

        /// <summary>V3.28.2 : part de métal à nu (0 à 1) : des filets et des grains qui accrochent la lampe.</summary>
        public double Ore { get; }
    }

    /// <summary>
    /// V3.28.1 : matières des objets des dessous : celles des cases de l'image commune (<see cref="StallAtlas"/>) pour les objets dessinés par le code, et le
    /// réglage du shader pour chaque modèle du kit. Trois images livrées sont presque unies (éboulis de grotte, parois de grotte et de mine : un écart de 1 à 4
    /// sur 255) : la nuance et la teinte leur rendent des pierres différentes.
    /// </summary>
    public static class PropMatter
    {
        private const int Step = 128, Side = StallAtlas.Size / Step;

        private static readonly (double Wood, double Metal, double Relief)[] Cells = Table();

        private static (double, double, double)[] Table()
        {
            var table = new (double, double, double)[Side * Side];
            foreach (StallCell c in StallAtlas.All)
                for (int y = c.Y / Step; y * Step < c.Y + c.H; y++)
                    for (int x = c.X / Step; x * Step < c.X + c.W; x++) table[y * Side + x] = OfCell(c.Name);
            return table;
        }

        /// <summary>
        /// Part de bois et de métal d'une case (pierre, étoffe, os : ni l'un ni l'autre) et force du relief ajouté de près : plein sur la pierre et le bois,
        /// presque nul sur le verre et la cire.
        /// </summary>
        public static (double Wood, double Metal, double Relief) OfCell(string cell) => cell switch
        {
            "planches" or "poutre" or "bois_sombre" or "bois_clair" or "bois_bout" => (1, 0, 0.8),
            "osier" or "liege" or "corde" => (1, 0, 0.4),
            "cuir" or "lin" or "laine" or "velours" or "torchon" or "parchemin" => (0.7, 0, 0.3),
            "fer" or "fer_clair" => (0, 0.85, 0.6),
            "suie" or "noir" => (0, 0, 0.2),
            "laiton" or "cuivre" or "argent" or "or" => (0, 1, 0.4),
            "creme" or "os" or "sucre" => (0, 0, 0.25),
            "terre_cuite" => (0, 0, 0.35),
            "eclat" or "cristal" or "fleur" or "glace" => (0, 0, 0.1),
            _ => cell.StartsWith("verre_", StringComparison.Ordinal) ? (0, 0, 0.0) : (0, 0, 1),
        };

        /// <summary>La matière du point (<paramref name="u"/>, <paramref name="v"/>) de l'image commune.</summary>
        public static (double Wood, double Metal, double Relief) At(double u, double v)
        {
            int x = Math.Max(0, Math.Min(Side - 1, (int)(u * Side))), y = Math.Max(0, Math.Min(Side - 1, (int)((1 - v) * Side)));
            return Cells[y * Side + x];
        }

        /// <summary>
        /// Teinte (couleur linéaire) des objets dessinés par le code : l'image commune est faite pour un étal au soleil ; sous terre, elle est ternie et foncée.
        /// </summary>
        public static readonly (double R, double G, double B) CodeTint = (0.56, 0.55, 0.55);

        /// <summary>Part des couleurs vives gardée par ces mêmes objets.</summary>
        public const double CodeVivid = 0.72;

        private static readonly (double, double, double) Plain = (1, 1, 1), Dark = (0, 0, 0), Seuil = (1.15, 0.62, 2.1), Ice = (0.5, 1.15, 1.9);

        private static readonly Dictionary<string, KitMatter> Kit = new Dictionary<string, KitMatter>(StringComparer.Ordinal)
        {
            // Images presque unies : de grandes nuances et une teinte de terre ou de roche.
            ["eboulis_grotte"] = new KitMatter(1.5, 0, 0.16, 0.2, (0.64, 0.6, 0.55), Dark),
            ["paroi_grotte"] = new KitMatter(1.4, 0, 0.16, 0.2, (0.95, 0.88, 0.78), Dark),
            ["paroi_mine"] = new KitMatter(1.4, 0, 0.14, 0, (0.92, 0.80, 0.68), Dark),
            ["grille_crypte"] = new KitMatter(0.9, 0, 0.42, 0, (0.7, 0.62, 0.56), Dark),
            // Pierres claires des tombes et des bassins.
            ["gisant_crypte"] = new KitMatter(0.9, 0, 0.2, 0, (0.92, 0.9, 0.86), Dark),
            ["tombeau_abbe"] = new KitMatter(0.9, 0, 0.2, 0, (1.1, 1.06, 1.0), Dark),
            ["sarcophage_crypte"] = new KitMatter(0.9, 0, 0.18, 0, Plain, Dark),
            ["dalle_crypte"] = new KitMatter(0.8, 0, 0.18, 0, (0.8, 0.77, 0.74), Dark),
            ["bougies_crypte"] = new KitMatter(0.3, 0, 0.34, 0, (0.9, 0.8, 0.62), Dark),
            ["bassin_grotte"] = new KitMatter(1.0, 0, 0.24, 0.5, (0.62, 0.64, 0.62), Dark),
            ["stalagmites"] = new KitMatter(0.8, 0, 0.3, 0.45, (0.82, 0.8, 0.76), Dark),
            ["stalactite_noyee"] = new KitMatter(0.8, 0, 0.3, 0.5, (0.62, 0.64, 0.6), Dark),
            ["bassin_noyee"] = new KitMatter(0.9, 0, 0.26, 0.6, (1.15, 1.2, 1.12), Dark),
            ["bassin_egout"] = new KitMatter(0.8, 0, 0.26, 0.5, (1.5, 1.45, 1.35), Dark),
            // Cristaux : leur roche reste sombre, leurs pointes luisent.
            ["cristaux_grotte"] = new KitMatter(0.5, 1, 0.3, 0.1, Plain, Ice),
            ["cristaux_seuil"] = new KitMatter(0.5, 1, 0.3, 0, Plain, Seuil),
            ["amas_cristal"] = new KitMatter(0.5, 1, 0.3, 0, Plain, Seuil),
            ["eclat_geant"] = new KitMatter(0.6, 0.9, 0.3, 0, (0.52, 0.44, 0.64), (0.9, 0.5, 1.7)),
            ["eboulis_cristal"] = new KitMatter(0.8, 0.8, 0.22, 0, (1.15, 1.1, 1.15), (0.7, 0.38, 1.3)),
            ["autel_eclats"] = new KitMatter(0.7, 1, 0.24, 0, Plain, Seuil),
            ["pilier_cristal"] = new KitMatter(0.8, 1, 0.24, 0, (1.2, 1.15, 1.2), Seuil),
            ["paroi_cristal"] = new KitMatter(0.8, 0.9, 0.24, 0, Plain, (0.8, 0.44, 1.5)),
            ["voute_cristal"] = new KitMatter(0.8, 0.9, 0.24, 0, Plain, (0.8, 0.44, 1.5)),
            ["faille_eclats"] = new KitMatter(0.6, 1, 0.24, 0, (1.3, 1.3, 1.3), Seuil),
            ["gouffre_cristal"] = new KitMatter(0.8, 1, 0.24, 0, Plain, Seuil),
            // V3.28.2 : les récoltes des dessous (modèles du lot C), posées jusque-là avec leur matière du dehors : un gros rocher blanc dans la mine, un bloc bleu pâle
            // parmi les cristaux. Leur roche prend le ton du lieu ; le métal et les cristaux, eux, accrochent la lampe.
            ["C_RE_MI_D04"] = new KitMatter(0.9, 0, 0.24, 0, (0.62, 0.55, 0.48), (0.80, 0.40, 0.20), 0.8),
            ["C_RE_MI_D05"] = new KitMatter(0.9, 0, 0.26, 0, (0.50, 0.48, 0.46), (0.80, 0.82, 0.86), 1.0),
            ["C_RE_MI_D06"] = new KitMatter(0.7, 1, 0.3, 0, (0.66, 0.62, 0.66), Seuil),
            ["C_RE_MI_D07"] = new KitMatter(0.7, 1, 0.3, 0, (0.66, 0.62, 0.66), Seuil),
            ["C_RE_MI_D08"] = new KitMatter(0.8, 1, 0.3, 0, (0.60, 0.56, 0.60), Seuil),
            ["C_RE_MI_C14"] = new KitMatter(0.5, 0, 0.3, 0.3, (0.9, 0.86, 0.8), Dark),
            ["C_RE_MI_C16"] = new KitMatter(0.6, 0, 0.62, 0.1, (0.78, 0.76, 0.76), Dark),
            ["C_RE_O11"] = new KitMatter(0.4, 0, 0.34, 0.5, (0.80, 0.88, 0.76), Dark),
            ["C_RE_O12_A"] = new KitMatter(0.6, 1, 0.3, 0, (0.8, 0.76, 0.84), Seuil),
            // Les éboulis de la mine, blanchâtres sous la lanterne.
            ["etai_mine"] = new KitMatter(0.8, 0, 0.16, 0, (0.42, 0.60, 0.92), Dark),   // bois gris : sa lanterne le rendait orange
            ["effondrement_mine"] = new KitMatter(1.2, 0, 0.16, 0, (0.66, 0.58, 0.50), Dark),
            // Mouillés.
            ["algues_noyee"] = new KitMatter(0.6, 0, 0.45, 0.6, (0.8, 0.95, 0.9), Dark),
            ["epave_noyee"] = new KitMatter(0.8, 0, 0.24, 0.5, Plain, Dark),
            ["ancre_noyee"] = new KitMatter(0.7, 0, 0.3, 0.3, Plain, Dark),
            ["rideau_d_eau"] = new KitMatter(0, 0, 0.8, 0.5, Plain, Dark),
        };

        /// <summary>Le réglage du modèle <paramref name="model"/> (nom du fichier) ; un réglage moyen pour les autres.</summary>
        public static KitMatter Of(string? model) => model != null && Kit.TryGetValue(model, out KitMatter k) ? k : new KitMatter(0.7, 0, 0.2, 0, Plain, Dark);

        /// <summary>Les modèles qui ont leur réglage (tests : chacun existe dans un kit).</summary>
        public static IEnumerable<string> Tuned => Kit.Keys;
    }
}
