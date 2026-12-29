using System;
using P = EdS.Runtime.StallMesh.P;

namespace EdS.Runtime
{
    /// <summary>Étals d'artisan (essai du 22 décembre 2026) : formes faites par le code, une par sorte de pièce ou d'outil.</summary>
    public enum StallShape
    {
        // Boulangerie.
        Loaf, RyeLoaf, Croissant, Turnover, Brioche, RoundBread, Galette, AppleTart, CreamRing, Fouace, TieredCake,

        // Forge-armurerie.
        Horseshoe, Strap, Arrowheads, Whetstone, MailRings, Sickle, Flux,

        // Officine.
        RedFlask, HerbTea, BlueFlask, Ointment, DawnHerb, AmberFlask, GreyFlask, GoldFlask, Sage,

        // Menuiserie.
        Planks, Bowl, Crate, ToyHorse, Bench, Chair, Shelf, Table, Chest, Wheel, Workbench, Bed, Wardrobe,

        // Lapidaire.
        CutStone, Mortar, CarvedSlab, Pendant, Rune, CrystalRing, StoneBench, Hearth,

        // Poissonnerie.
        Roach, Perch, Trout, SmokedFish, Pike, Burbot, Char, FishBasket, GoldenCarp,

        // Comptoir de minerai.
        IronOre, CopperOre, IronIngot, RockCrystal, CopperIngot, SilverOre, Shard, RawShard, SilverIngot,

        // Outils et décor des métiers.
        Scales, SmallAnvil, Plane, Loupe, EmptyCrate, Slate, FlourSack, BreadBasket, AnvilOnBlock, HerbJar, HerbBunch, ChoppingBlock,
        StoneBlocks, IceCrate, Barrow, Sprig, FineTag, Parcel,
    }

    /// <summary>
    /// Étals d'artisan : dessine chaque <see cref="StallShape"/> dans un <see cref="StallMesh"/>, posée sur y = 0, centrée, son plus grand
    /// côté horizontal valant 1 (l'appelant la met à sa taille). Ces formes servent quand le jeu n'a pas de modèle pour la pièce, ou quand le
    /// modèle manque (catalogue pas encore refait, téléphone). Affichage seulement ; sans Unity.
    /// </summary>
    public static class StallShapes
    {
        private static readonly P Up = new P(0, 1, 0);

        private static (double, double) Arc(double r, double a) => (r * Math.Sin(a * Math.PI / 180), r * Math.Cos(a * Math.PI / 180));

        public static void Draw(StallMesh m, StallShape shape, int variant = 0)
        {
            switch (shape)
            {
                // --- Boulangerie ---
                case StallShape.Loaf: m.Ball("boule", 0, 0.24, 0, 0.5, 0.25, 0.5, 14, true); break;
                case StallShape.RyeLoaf: m.Ball("seigle", 0, 0.21, 0, 0.5, 0.215, 0.47, 14); break;
                case StallShape.RoundBread:
                    m.Ball("doree", 0, 0.2, 0, 0.5, 0.21, 0.5, 14);
                    m.Box("farine", 0, 0.4, 0, 0.09, 0.03, 0.5);   // la croix du pain bénit
                    m.Box("farine", 0, 0.4, 0, 0.5, 0.032, 0.09);
                    break;
                case StallShape.Croissant:
                    m.Rod("feuillete", 9, 8, t => { (double x, double z) = Arc(0.36, -115 + 230 * t); return new P(x, 0.13, z - 0.08); },
                        t => { double k = 0.035 + 0.135 * Math.Pow(Math.Sin(Math.PI * t), 0.8) * (0.9 + 0.1 * Math.Cos(t * 9 * 2 * Math.PI)); return (k, k * 0.9); }, Up);
                    break;
                case StallShape.Turnover:
                    m.Surface("feuillete", 12, 6, (u, v) =>
                    {
                        double a = Math.PI * u, b = 2 * Math.PI * v, r = 0.5 * (0.5 + 0.5 * Math.Cos(b));
                        return new P(r * Math.Cos(a), 0.09 + 0.11 * Math.Sin(b) * Math.Sin(a), r * Math.Sin(a) * 1.1 - 0.25);
                    }, true);
                    break;
                case StallShape.Brioche:
                    m.Lathe("doree", 12, false, (0, 0), (0.3, 0), (0.48, 0.34), (0.5, 0.42), (0.4, 0.56), (0, 0.62));
                    m.Ball("doree", 0, 0.68, 0, 0.24, 0.22, 0.24, 10);
                    break;
                case StallShape.Galette: m.Lathe("galette", 18, false, true, (0, 0), (0.46, 0), (0.5, 0.05), (0.47, 0.1), (0.25, 0.13), (0, 0.13)); break;
                case StallShape.AppleTart: m.Lathe("tarte", 18, false, true, (0, 0), (0.44, 0), (0.5, 0.1), (0.46, 0.12), (0.42, 0.09), (0.2, 0.13), (0, 0.11)); break;
                case StallShape.CreamRing:
                    m.Ring("doree", 0, 0.09, 0, 0.36, 0.14, 20, 8, 0.09);
                    m.Ring("creme", 0, 0.18, 0, 0.36, 0.12, 20, 6, 0.05);
                    m.Ring("doree", 0, 0.25, 0, 0.36, 0.13, 20, 8, 0.07);
                    break;
                case StallShape.Fouace: m.Ring("doree", 0, 0.12, 0, 0.32, 0.18, 18, 8, 0.12); break;
                case StallShape.TieredCake:
                    double y0 = 0;
                    foreach ((double r, double h) in new[] { (0.5, 0.32), (0.36, 0.3), (0.22, 0.28) })
                    {
                        m.Push(0, y0, 0);
                        m.Lathe("creme", 16, true, (0, 0), (r, 0), (r, h), (0, h));
                        m.Ring("sucre", 0, h, 0, r - 0.02, 0.035, 16, 5);
                        for (int i = 0; i < 6; i++)
                        {
                            (double x, double z) = Arc(r - 0.05, i * 60 + y0 * 90);
                            m.Ball("cerise", x, h + 0.04, z, 0.035, 0.035, 0.035, 6);
                        }
                        m.Pop();
                        y0 += h;
                    }
                    m.Ball("cerise", 0, y0 + 0.06, 0, 0.08, 0.08, 0.08, 8);
                    break;

                // --- Forge-armurerie ---
                case StallShape.Horseshoe:
                    m.Rod("fer_clair", 12, 6, t => { (double x, double z) = Arc(0.38, -148 + 296 * t); return new P(x, 0.05, z * 1.1 + 0.02); },
                        t => (0.105 - 0.03 * Math.Abs(2 * t - 1), 0.045), Up);
                    for (int i = 0; i < 6; i++)
                    {
                        (double x, double z) = Arc(0.38, (i < 3 ? -1 : 1) * (50 + 30 * (i % 3)));
                        m.Box("suie", x, 0.095, z * 1.1 + 0.02, 0.035, 0.012, 0.035);   // les étampures (trous des clous)
                    }
                    break;
                case StallShape.Strap:   // une penture : bande de fer à pointe, œil et clous
                    m.Push(-0.04, 0.03, 0, 0, 90);
                    m.Plate("fer", 0.05, (-0.42, -0.07), (0.24, -0.05), (0.3, -0.12), (0.52, 0), (0.3, 0.12), (0.24, 0.05), (-0.42, 0.07));
                    m.Pop();
                    m.Ring("fer", -0.43, 0.05, 0, 0.055, 0.025, 10, 6);
                    for (int i = 0; i < 3; i++) m.Ball("fer_clair", -0.26 + i * 0.2, 0.06, 0, 0.026, 0.018, 0.026, 6);
                    break;
                case StallShape.Arrowheads:
                    for (int i = 0; i < 5; i++)
                    {
                        m.Push(-0.34 + 0.17 * i, 0.03, (i % 2) * 0.05 - 0.02, -8 + 5 * i, 90);
                        m.Plate("fer_clair", 0.05, (0, 0.42), (0.085, 0.08), (0.03, 0.02), (-0.03, 0.02), (-0.085, 0.08));
                        m.Pop();
                        m.Stick("fer", new P(-0.34 + 0.17 * i, 0.03, (i % 2) * 0.05 - 0.02), new P(-0.34 + 0.17 * i - 0.02 + 0.012 * i, 0.03, -0.3), 0.026);
                    }
                    break;
                case StallShape.Whetstone:
                    m.Box("bois_clair", 0, 0.06, 0, 1, 0.12, 0.36);
                    m.Box("pierre", 0, 0.17, 0, 0.86, 0.12, 0.25);
                    break;
                case StallShape.MailRings:
                    for (int row = 0; row < 3; row++)
                        for (int i = 0; i < 5; i++)
                        {
                            m.Push(-0.38 + 0.19 * i, 0.05 + 0.012 * (i % 2), -0.2 + 0.2 * row, 0, i % 2 == 0 ? 16 : -16);
                            m.Ring((row + i) % 3 == 0 ? "fer_clair" : "fer", 0, 0, 0, 0.105, 0.022, 9, 4);
                            m.Pop();
                        }
                    break;
                case StallShape.Sickle:
                    m.Rod("fer_clair", 12, 4, t => { (double x, double z) = Arc(0.34, -150 + 235 * t); return new P(x + 0.06, 0.05, z + 0.1); },
                        t => (0.012 + 0.065 * Math.Sin(Math.PI * Math.Min(1, 0.15 + t * 0.85)), 0.014), Up);
                    m.Stick("bois_clair", new P(-0.1, 0.05, -0.18), new P(-0.3, 0.05, -0.5), 0.045, 0.055, 8);
                    m.Stick("laiton", new P(-0.1, 0.05, -0.18), new P(-0.125, 0.05, -0.22), 0.055, 0.055, 8);
                    break;
                case StallShape.Flux:   // une bourse ouverte de poudre claire
                    m.Lathe("cuir", 10, false, (0, 0), (0.36, 0), (0.48, 0.2), (0.4, 0.46), (0.27, 0.58), (0.38, 0.72), (0.3, 0.72), (0.2, 0.6), (0, 0.6));
                    m.Lathe("farine", 10, false, (0, 0.61), (0.2, 0.61), (0.12, 0.7), (0, 0.74));
                    m.Ring("corde", 0, 0.57, 0, 0.28, 0.035, 12, 5);
                    break;

                // --- Officine ---
                case StallShape.RedFlask: Flask(m, "verre_rouge", 0.5, 0.86); break;
                case StallShape.BlueFlask: Flask(m, "verre_bleu", 0.42, 1.2); break;
                case StallShape.AmberFlask: Flask(m, "verre_ambre", 0.5, 1.0); break;
                case StallShape.GreyFlask: Flask(m, "verre_gris", 0.44, 1.1); break;
                case StallShape.GoldFlask:
                    Flask(m, "verre_or", 0.5, 0.95);
                    m.Ring("or", 0, 0.62 * 0.95, 0, 0.2, 0.035, 12, 5);
                    break;
                case StallShape.HerbTea:   // un bocal de feuilles
                    m.Lathe("sauge", 12, true, (0, 0), (0.44, 0), (0.44, 0.8), (0.3, 0.92), (0.3, 1), (0, 1));
                    m.Lathe("liege", 12, true, (0, 1), (0.33, 1), (0.36, 1.18), (0, 1.18));
                    m.Lathe("parchemin", 12, true, (0.45, 0.26), (0.45, 0.6));
                    break;
                case StallShape.Ointment:   // un pot de terre, coiffé d'un linge noué
                    m.Lathe("terre_cuite", 12, false, (0, 0), (0.36, 0), (0.48, 0.22), (0.44, 0.46), (0, 0.46));
                    m.Lathe("torchon", 12, false, (0.5, 0.4), (0.47, 0.56), (0.3, 0.64), (0, 0.66));
                    m.Ring("corde", 0, 0.46, 0, 0.475, 0.025, 12, 5);
                    break;
                case StallShape.DawnHerb: Bunch(m, "feuille", "fleur", variant); break;
                case StallShape.Sage: Bunch(m, "sauge", "fleur", variant + 3); break;

                // --- Menuiserie ---
                case StallShape.Planks:
                    for (int i = 0; i < 3; i++)
                    {
                        m.Push(0, 0.035 + 0.07 * i, 0, i * 5 - 5);
                        m.Box("bois_clair", 0, 0, 0, 1 - 0.04 * i, 0.055, 0.3);
                        m.Pop();
                    }
                    break;
                case StallShape.Bowl:
                    m.Lathe("bois_clair", 16, false, (0, 0), (0.22, 0), (0.24, 0.05), (0.42, 0.2), (0.5, 0.38), (0.45, 0.38), (0.36, 0.2), (0.18, 0.09), (0, 0.08));
                    break;
                case StallShape.Crate: OpenCrate(m, "bois_clair"); break;
                case StallShape.EmptyCrate: OpenCrate(m, "planches"); break;
                case StallShape.ToyHorse:
                    m.Ball("bois_clair", 0, 0.52, 0, 0.32, 0.15, 0.13, 10);
                    foreach ((double x, double z) in new[] { (0.2, 0.07), (0.2, -0.07), (-0.2, 0.07), (-0.2, -0.07) }) m.Stick("bois_clair", new P(x, 0.48, z), new P(x * 1.2, 0.13, z), 0.05, 0.035);
                    m.Stick("bois_clair", new P(0.22, 0.56, 0), new P(0.38, 0.86, 0), 0.1, 0.075, 8);
                    m.Stick("bois_clair", new P(0.34, 0.86, 0), new P(0.52, 0.74, 0), 0.075, 0.045, 8);
                    m.Stick("laine", new P(0.18, 0.72, 0), new P(0.35, 0.97, 0), 0.03, 0.04);   // la crinière
                    m.Stick("laine", new P(-0.3, 0.56, 0), new P(-0.46, 0.34, 0), 0.03, 0.04);
                    m.Box("bois_sombre", 0, 0.1, 0, 0.8, 0.05, 0.28);
                    foreach ((double x, double z) in new[] { (0.3, 0.17), (0.3, -0.17), (-0.3, 0.17), (-0.3, -0.17) })
                    {
                        m.Push(x, 0.1, z, 0, 90);
                        m.Lathe("bois_bout", 10, true, true, (0, -0.025), (0.1, -0.025), (0.1, 0.025), (0, 0.025));
                        m.Pop();
                    }
                    break;
                case StallShape.Bench: Board(m, "planches", 1, 0.3, 0.32, 0.05, 0.05); break;
                case StallShape.Table: Board(m, "planches", 1, 0.55, 0.5, 0.05, 0.07); break;
                case StallShape.StoneBench:
                    m.Box("moellon", 0, 0.32, 0, 1, 0.1, 0.34);
                    foreach (double x in new[] { -0.34, 0.34 }) m.Box("moellon", x, 0.135, 0, 0.14, 0.27, 0.28);
                    break;
                case StallShape.Workbench:
                    Board(m, "planches", 1, 0.5, 0.52, 0.09, 0.09);
                    m.Box("bois_sombre", 0.53, 0.44, 0.1, 0.07, 0.16, 0.2);
                    m.Box("fer", -0.2, 0.55, 0.05, 0.3, 0.03, 0.05);
                    break;
                case StallShape.Chair:
                    Board(m, "bois_clair", 0.9, 0.9, 0.9, 0.08, 0.1);
                    foreach (double x in new[] { -0.4, 0.4 }) m.Box("bois_clair", x, 1.35, -0.4, 0.1, 0.9, 0.1);
                    foreach (double y in new[] { 1.3, 1.65 }) m.Box("bois_clair", 0, y, -0.4, 0.8, 0.14, 0.05);
                    break;
                case StallShape.Shelf:
                    foreach (double x in new[] { -0.47, 0.47 }) m.Box("planches", x, 0.5, 0, 0.06, 1, 0.3);
                    foreach (double y in new[] { 0.06, 0.38, 0.7, 0.98 }) m.Box("planches", 0, y, 0, 0.9, 0.05, 0.3);
                    m.Box("bois_sombre", 0, 0.5, -0.14, 0.9, 1, 0.02);
                    break;
                case StallShape.Chest:
                    m.Box("planches", 0, 0.24, 0, 1, 0.48, 0.55);
                    m.Rod("planches", 1, 10, t => new P(-0.5 + t, 0.46, 0), _ => (0.275, 0.18), Up);
                    foreach (double x in new[] { -0.32, 0.32 }) m.Box("fer", x, 0.25, 0, 0.07, 0.5, 0.57);
                    m.Box("laiton", 0, 0.42, 0.28, 0.13, 0.14, 0.03);
                    break;
                case StallShape.Wheel:
                    m.Push(0, 0.06, 0);
                    m.Ring("bois_clair", 0, 0, 0, 0.45, 0.045, 20, 6, 0.05);
                    m.Ring("fer", 0, 0, 0, 0.485, 0.012, 20, 4, 0.052);
                    m.Lathe("bois_sombre", 10, true, (0, -0.06), (0.1, -0.06), (0.1, 0.09), (0, 0.09));
                    for (int i = 0; i < 8; i++)
                    {
                        (double x, double z) = Arc(0.44, i * 45);
                        m.Stick("bois_clair", new P(x * 0.2, 0, z * 0.2), new P(x, 0, z), 0.024);
                    }
                    m.Pop();
                    break;
                case StallShape.Bed:
                    m.Box("planches", 0, 0.2, 0, 0.96, 0.12, 0.66);
                    m.Box("bois_sombre", -0.48, 0.36, 0, 0.05, 0.72, 0.72);
                    m.Box("bois_sombre", 0.48, 0.24, 0, 0.05, 0.48, 0.72);
                    m.Box("torchon", 0, 0.3, 0, 0.9, 0.1, 0.62);
                    m.Box("laine", 0.13, 0.33, 0, 0.64, 0.09, 0.66);
                    m.Ball("torchon", -0.33, 0.38, 0, 0.11, 0.06, 0.24, 8);
                    break;
                case StallShape.Wardrobe:
                    m.Box("planches", 0, 0.7, 0, 0.94, 1.32, 0.5);
                    m.Box("bois_sombre", 0, 1.39, 0, 1, 0.08, 0.56);
                    m.Box("bois_sombre", 0, 0.05, 0, 1, 0.1, 0.56);
                    foreach (double x in new[] { -0.22, 0.22 }) m.Box("bois_clair", x, 0.72, 0.255, 0.4, 1.12, 0.02);
                    foreach (double x in new[] { -0.05, 0.05 }) m.Ball("laiton", x, 0.7, 0.28, 0.025, 0.025, 0.02, 6);
                    break;

                // --- Lapidaire ---
                case StallShape.CutStone:   // un bloc équarri, aux arêtes abattues
                    m.Push(0, 0, 0, 45);
                    m.Lathe("pierre", 4, true, (0, 0), (0.62, 0), (0.66, 0.05), (0.66, 0.5), (0.62, 0.55), (0, 0.55));
                    m.Pop();
                    break;
                case StallShape.Mortar:
                    m.Lathe("pierre_sombre", 14, false, (0, 0), (0.34, 0), (0.36, 0.08), (0.46, 0.5), (0.5, 0.62), (0.42, 0.62), (0.32, 0.3), (0, 0.24));
                    m.Stick("pierre", new P(0.04, 0.3, 0), new P(0.36, 0.95, 0.1), 0.1, 0.06, 8);
                    m.Ball("pierre", 0.37, 0.97, 0.1, 0.085, 0.085, 0.085, 8);
                    break;
                case StallShape.CarvedSlab:   // une dalle dressée, penchée sur sa cale
                    m.Push(0, 0.46, -0.02, 0, -22);
                    m.Box("pierre", 0, 0, 0, 0.94, 0.94, 0.09);
                    m.Picture("dalle", 0, 0, 0.047, 0.92, 0.92);
                    m.Pop();
                    m.Box("bois_sombre", 0, 0.05, 0.02, 0.8, 0.1, 0.42);
                    break;
                case StallShape.Pendant:
                    Cushion(m);
                    m.Ring("or", 0, 0.24, -0.04, 0.26, 0.014, 18, 4);
                    m.Push(0, 0.27, 0.24, 0, 90);
                    m.Lathe("cristal", 6, true, (0, -0.16), (0.09, -0.04), (0.09, 0.06), (0, 0.14));
                    m.Pop();
                    m.Ring("or", 0, 0.26, 0.09, 0.03, 0.012, 8, 4);
                    break;
                case StallShape.CrystalRing:
                    Cushion(m);
                    m.Push(0, 0.38, 0, 0, 90);
                    m.Ring("or", 0, 0, 0, 0.17, 0.028, 16, 6);
                    m.Pop();
                    m.Push(0, 0.55, 0);
                    m.Lathe("cristal", 6, true, (0, 0), (0.09, 0.08), (0.06, 0.15), (0, 0.15));
                    m.Pop();
                    break;
                case StallShape.Rune:   // un galet plat, sa rune peinte dessus
                    m.Ball("pierre", 0, 0.13, 0, 0.42, 0.13, 0.5, 12);
                    m.Lathe("rune", 14, false, true, (0.3, 0.2), (0.24, 0.255), (0, 0.268));
                    break;
                case StallShape.Hearth:   // une petite cheminée de pierre, son feu
                    foreach (double x in new[] { -0.37, 0.37 }) m.Box("moellon", x, 0.4, 0, 0.24, 0.8, 0.6);
                    m.Box("moellon", 0, 0.4, -0.24, 0.5, 0.8, 0.12);
                    m.Box("moellon", 0, 0.88, 0, 1.0, 0.16, 0.66);
                    m.Box("moellon", 0, 1.16, -0.08, 0.56, 0.4, 0.42);
                    m.Box("suie", 0, 0.03, 0.04, 0.5, 0.06, 0.5);
                    m.Stick("bois_sombre", new P(-0.18, 0.1, 0.05), new P(0.18, 0.13, 0.1), 0.05);
                    m.Stick("bois_sombre", new P(-0.16, 0.14, 0.12), new P(0.16, 0.11, 0), 0.05);
                    m.Lathe("verre_ambre", 6, true, (0, 0.12), (0.1, 0.2), (0.06, 0.34), (0, 0.48));
                    break;

                // --- Poissonnerie ---
                case StallShape.Roach: Fish(m, "gardon", 0.36, 0.13, 0.12); break;
                case StallShape.Perch: Fish(m, "perche", 0.36, 0.14, 0.17); break;
                case StallShape.Trout: Fish(m, "truite", 0.26, 0.12, 0.08); break;
                case StallShape.Pike: Fish(m, "brochet", 0.19, 0.1, 0.09); break;
                case StallShape.Burbot: Fish(m, "lotte", 0.2, 0.15, 0.07); break;
                case StallShape.Char: Fish(m, "omble", 0.27, 0.12, 0.08); break;
                case StallShape.GoldenCarp: Fish(m, "carpe", 0.42, 0.18, 0.16); break;
                case StallShape.SmokedFish:
                    m.Push(0, 0, 0.1);
                    Fish(m, "fume", 0.24, 0.09, 0.06);
                    m.Pop();
                    m.Push(0, 0.02, -0.1, 6);
                    Fish(m, "fume", 0.24, 0.09, 0.06);
                    m.Pop();
                    m.Ring("corde", 0.36, 0.09, 0, 0.13, 0.016, 12, 4);
                    break;
                case StallShape.FishBasket:
                    m.Lathe("osier", 14, false, (0, 0), (0.36, 0), (0.42, 0.1), (0.5, 0.42), (0.45, 0.42), (0.38, 0.14), (0, 0.14));
                    m.Ring("osier", 0, 0.42, 0, 0.475, 0.035, 16, 5);
                    m.Rod("corde", 10, 5, t => new P(0.47 * Math.Cos(Math.PI * t), 0.42 + 0.42 * Math.Sin(Math.PI * t), 0), _ => (0.025, 0.025), new P(0, 0, 1));
                    m.Lathe("glace", 10, false, (0.43, 0.3), (0.3, 0.38), (0, 0.4));
                    foreach ((string f, double yaw, double z) in new[] { ("gardon", 20, -0.16), ("truite", -14, 0.02), ("perche", 8, 0.18) })
                    {
                        m.Push(0, 0.36, z, yaw, 0, 0, 0.78);
                        Fish(m, f, 0.28, 0.13, 0.1);
                        m.Pop();
                    }
                    break;

                // --- Comptoir de minerai ---
                case StallShape.IronOre: Rock(m, "minerai_fer", variant); break;
                case StallShape.CopperOre: Rock(m, "minerai_cuivre", variant + 5); break;
                case StallShape.SilverOre: Rock(m, "minerai_argent", variant + 9); break;
                case StallShape.IronIngot: Ingot(m, "fer"); break;
                case StallShape.CopperIngot: Ingot(m, "cuivre"); break;
                case StallShape.SilverIngot: Ingot(m, "argent"); break;
                case StallShape.RockCrystal: Cluster(m, "cristal", variant); break;
                case StallShape.RawShard: Cluster(m, "eclat", variant + 2); break;
                case StallShape.Shard:   // une lamelle d'Éclat, couchée
                    m.Push(0, 0.07, 0, 0, 0, 90);
                    m.Lathe("eclat", 5, true, (0, -0.5), (0.12, -0.2), (0.1, 0.18), (0, 0.5));
                    m.Pop();
                    break;

                // --- Outils et décor ---
                case StallShape.Scales:   // la balance à fléau : pied, fléau, deux plateaux
                    m.Lathe("bois_sombre", 12, true, (0, 0), (0.24, 0), (0.24, 0.05), (0, 0.05));
                    m.Lathe("laiton", 8, false, (0.06, 0.05), (0.035, 0.12), (0.028, 0.86), (0.05, 0.9), (0, 0.98));
                    m.Stick("laiton", new P(-0.4, 0.8, 0), new P(0.4, 0.88, 0), 0.02);
                    foreach ((double x, double top) in new[] { (-0.38, 0.8), (0.38, 0.88) })
                    {
                        for (int i = 0; i < 3; i++)
                        {
                            (double dx, double dz) = Arc(0.15, i * 120 + 30);
                            m.Stick("laiton", new P(x, top, 0), new P(x + dx, top - 0.5, dz), 0.006, 0.006, 3);
                        }
                        m.Push(x, top - 0.56, 0);
                        m.Lathe("laiton", 14, true, (0, 0), (0.1, 0.01), (0.17, 0.07), (0.155, 0.07), (0.09, 0.025), (0, 0.02));
                        m.Pop();
                    }
                    foreach ((double x, double r) in new[] { (-0.38, 0.05), (-0.32, 0.035) }) m.Ball("fer", x, 0.3 + r, 0, r, r, r, 6);
                    break;
                case StallShape.SmallAnvil: Anvil(m); break;
                case StallShape.AnvilOnBlock:
                    m.Lathe("bois_sombre", 12, true, (0, 0), (0.42, 0), (0.38, 0.62), (0, 0.62));
                    m.Lathe("bois_bout", 12, false, true, (0.38, 0.621), (0, 0.622));
                    m.Ring("fer", 0, 0.5, 0, 0.395, 0.02, 14, 4, 0.035);
                    m.Push(0, 0.62, 0, 0, 0, 0, 0.95);
                    Anvil(m);
                    m.Pop();
                    break;
                case StallShape.Plane:   // un rabot, sa lame, et un copeau
                    m.Box("bois_clair", 0, 0.13, 0, 1, 0.22, 0.24);
                    m.Push(0.02, 0.24, 0, 0, 0, 35);
                    m.Box("fer_clair", 0, 0.08, 0, 0.025, 0.36, 0.15);
                    m.Pop();
                    m.Stick("bois_sombre", new P(-0.34, 0.22, 0), new P(-0.42, 0.46, 0), 0.05, 0.04, 8);
                    m.Ball("bois_sombre", 0.38, 0.29, 0, 0.06, 0.07, 0.06, 8);
                    m.Surface("bois_clair", 14, 1, (u, v) =>
                    {
                        double a = u * 4 * Math.PI, r = 0.1 - 0.05 * u;
                        return new P(0.1 + u * 0.22, 0.11 + r * Math.Cos(a), 0.22 + v * 0.1 + r * 0.2 * Math.Sin(a));
                    }, false);
                    break;
                case StallShape.Loupe:
                    Cushion(m);
                    m.Push(0.04, 0.26, 0.02, 35);
                    m.Ring("laiton", 0, 0, 0.06, 0.2, 0.022, 18, 6);
                    m.Lathe("verre_gris", 18, false, true, (0, -0.012), (0.19, 0), (0, 0.022));
                    m.Stick("bois_sombre", new P(0, 0, -0.16), new P(0, 0, -0.46), 0.03, 0.036, 8);
                    m.Pop();
                    m.Push(-0.3, 0.2, 0.26);
                    m.Lathe("cristal", 6, true, (0, 0), (0.08, 0.05), (0.05, 0.12), (0, 0.13));
                    m.Pop();
                    break;
                case StallShape.Slate:   // l'ardoise « Rien à vendre », debout sur son pied
                    m.Push(0, 0.27, 0, 0, -14);
                    m.Box("bois_sombre", 0, 0, -0.02, 1, 0.52, 0.035);
                    m.Picture("ardoise", 0, 0, 0, 1, 0.5);
                    m.Pop();
                    m.Stick("bois_sombre", new P(0, 0.42, -0.06), new P(0, 0.01, -0.3), 0.02);
                    break;
                case StallShape.FlourSack:
                    m.Lathe("lin", 12, false, (0, 0), (0.4, 0), (0.5, 0.2), (0.48, 0.75), (0.3, 1.0), (0.2, 1.05), (0.32, 1.22), (0.22, 1.2), (0, 1.08));
                    m.Ring("corde", 0, 1.05, 0, 0.21, 0.03, 12, 5);
                    break;
                case StallShape.BreadBasket:   // grand panier de pains longs
                    m.Lathe("osier", 14, false, (0, 0), (0.38, 0), (0.5, 0.95), (0.45, 0.95), (0.4, 0.5), (0, 0.5));
                    m.Ring("osier", 0, 0.95, 0, 0.475, 0.04, 16, 5);
                    for (int i = 0; i < 6; i++)
                    {
                        (double x, double z) = Arc(0.22, i * 60 + 20);
                        m.Stick(i % 2 == 0 ? "doree" : "croute", new P(x, 0.4, z), new P(x * 1.75, 1.5 + 0.12 * (i % 3), z * 1.75), 0.085, 0.07, 8);
                    }
                    break;
                case StallShape.HerbJar:
                    m.Lathe("terre_cuite", 14, false, (0, 0), (0.28, 0), (0.48, 0.5), (0.42, 0.95), (0.27, 1.12), (0.33, 1.25), (0.28, 1.25), (0.2, 1.1), (0, 1.1));
                    for (int i = 0; i < 7; i++)
                    {
                        (double x, double z) = Arc(0.12 + 0.03 * (i % 3), i * 51);
                        Leaf(m, i % 3 == 0 ? "sauge" : "feuille", new P(x, 1.05, z), i * 51, 24 + 12 * (i % 2), 0.75, 0.16);
                    }
                    break;
                case StallShape.HerbBunch:   // un bouquet qui sèche, tête en bas, sa ficelle en haut
                    m.Push(0, 1.4, 0, 0, 180);
                    m.Stick("herbe_seche", new P(0, 0, 0), new P(0, 0.4, 0), 0.06, 0.12, 6);
                    m.Ring("corde", 0, 0.28, 0, 0.1, 0.03, 10, 5);
                    for (int i = 0; i < 9; i++) Leaf(m, i % 3 == 0 ? "herbe_seche" : "sauge", new P(0, 0.32, 0), i * 40, 14 + 9 * (i % 3), 0.95, 0.2);
                    m.Pop();
                    break;
                case StallShape.ChoppingBlock:
                    m.Lathe("bois_sombre", 12, true, (0, 0), (0.48, 0), (0.44, 0.75), (0, 0.75));
                    m.Lathe("bois_bout", 12, false, true, (0.44, 0.751), (0, 0.752));
                    m.Stick("bois_clair", new P(-0.05, 0.86, 0), new P(-0.5, 1.45, 0.05), 0.035);
                    m.Push(-0.02, 0.84, 0, 0, 0, 37);
                    m.Plate("fer_clair", 0.06, (-0.08, 0.05), (0.12, 0.1), (0.14, -0.16), (0, -0.22), (-0.12, -0.18));
                    m.Pop();
                    break;
                case StallShape.StoneBlocks:   // blocs bruts, maillet et ciseau
                    m.Box("pierre", -0.22, 0.17, 0, 0.5, 0.34, 0.42);
                    m.Push(0.28, 0.13, 0.04, 14);
                    m.Box("pierre", 0, 0, 0, 0.4, 0.26, 0.36);
                    m.Pop();
                    m.Push(-0.18, 0.44, 0, -9);
                    m.Box("pierre", 0, 0, 0, 0.38, 0.2, 0.32);
                    m.Pop();
                    m.Stick("fer", new P(0.16, 0.28, 0.1), new P(0.4, 0.28, 0), 0.02);
                    m.Stick("bois_clair", new P(0.2, 0.3, -0.04), new P(0.4, 0.3, 0.12), 0.022);
                    m.Stick("bois_sombre", new P(0.13, 0.31, 0), new P(0.23, 0.31, -0.1), 0.06, 0.06, 8);
                    break;
                case StallShape.IceCrate:   // caisse de glace, poissons dessus
                    OpenCrate(m, "planches");
                    m.Surface("glace", 7, 5, (u, v) => new P(-0.44 + 0.88 * u, 0.36 + 0.09 * StallMesh.Hash(u * 9.1 + v * 23.7), -0.29 + 0.58 * v), false, true);
                    foreach ((string f, double z, double yaw) in new[] { ("truite", -0.15, 6), ("gardon", 0.02, -5), ("brochet", 0.17, 3) })
                    {
                        m.Push(0, 0.42, z, yaw, 0, 0, 0.74);
                        Fish(m, f, 0.24, 0.12, 0.09);
                        m.Pop();
                    }
                    break;
                case StallShape.Barrow: Wheelbarrow(m); break;
                case StallShape.Sprig:   // un brin vert : le poisson est du jour
                    for (int i = 0; i < 5; i++) Leaf(m, "feuille", new P(0, 0.02, 0), i * 72, 62, 0.5, 0.26);
                    break;
                case StallShape.FineTag:   // un carton au sceau doré : pièce supérieure ou chef-d'œuvre
                    m.Push(0, 0.42, 0, 0, -16);
                    m.Box("parchemin", 0, 0, 0, 0.9, 0.8, 0.05);
                    m.Push(0, 0, 0.03, 0, 90);
                    m.Lathe("or", 12, true, (0, 0), (0.27, 0), (0.23, 0.08), (0, 0.08));
                    m.Pop();
                    m.Pop();
                    m.Box("bois_sombre", 0, 0.03, -0.04, 0.5, 0.06, 0.4);
                    break;
                default: Bundle(m); break;   // un paquet ficelé : toute pièce sans forme propre reste visible
            }
        }

        // --- Éléments communs ------------------------------------------------------------------------------------------------------------------

        private static void Bundle(StallMesh m)
        {
            m.Box("lin", 0, 0.26, 0, 0.9, 0.52, 0.7);
            m.Box("corde", 0, 0.265, 0, 0.94, 0.545, 0.05);
            m.Box("corde", 0, 0.265, 0, 0.05, 0.545, 0.74);
        }

        private static void Flask(StallMesh m, string glass, double r, double h)
        {
            m.Lathe(glass, 12, false, (0, 0), (r * 0.7, 0), (r, 0.12 * h), (r * 0.96, 0.34 * h), (r * 0.5, 0.6 * h), (r * 0.3, 0.7 * h), (r * 0.3, 0.9 * h), (r * 0.42, 0.93 * h), (r * 0.42, 0.98 * h), (0, 0.98 * h));
            m.Lathe("liege", 8, true, (0, 0.98 * h), (r * 0.26, 0.98 * h), (r * 0.31, 1.13 * h), (0, 1.13 * h));
        }

        internal static void Leaf(StallMesh m, string cell, P foot, double yaw, double lean, double length, double width)
        {
            m.Push(foot.X, foot.Y, foot.Z, yaw, lean);
            m.Surface(cell, 2, 4, (u, v) =>
            {
                double w = width * Math.Sin(Math.PI * Math.Min(1, 0.12 + v * 0.88));   // pointue au bout, pliée le long de sa nervure
                return new P((u - 0.5) * w, v * length, 0.35 * w * Math.Abs(u - 0.5) + 0.12 * length * v * v);
            }, false);
            m.Pop();
        }

        /// <summary>Botte d'herbes couchée, liée d'une ficelle, fleurs au bout.</summary>
        private static void Bunch(StallMesh m, string leaves, string flowers, int seed)
        {
            m.Push(-0.5, 0.09, 0, 90, 90);
            m.Stick(leaves, new P(0, 0, 0), new P(0, 0.3, 0), 0.05, 0.06);
            m.Ring("corde", 0, 0.24, 0, 0.065, 0.02, 10, 5);
            for (int i = 0; i < 9; i++)
            {
                double spread = (i / 8.0 - 0.5) * 50;
                m.Push(0, 0.24, 0, 0, -4 + 8 * StallMesh.Hash(seed + i), spread);
                double length = 0.56 + 0.16 * StallMesh.Hash(seed + i * 3);
                m.Surface(leaves, 2, 4, (u, v) =>
                {
                    double w = 0.15 * Math.Sin(Math.PI * Math.Min(1, 0.1 + v * 0.9));
                    return new P((u - 0.5) * w, v * length, 0.33 * w * Math.Abs(u - 0.5));
                }, false);
                if (i % 2 == 0) m.Ball(flowers, 0, 0.6 + 0.1 * StallMesh.Hash(seed + i * 7), 0, 0.035, 0.07, 0.035, 6);
                m.Pop();
            }
            m.Pop();
        }

        private static void OpenCrate(StallMesh m, string wood)
        {
            m.Box(wood, 0, 0.03, 0, 0.96, 0.05, 0.66);
            for (int i = 0; i < 2; i++)
            {
                double y = 0.14 + 0.2 * i;
                foreach (double z in new[] { -0.33, 0.33 }) m.Box(wood, 0, y, z, 1, 0.16, 0.035);
                foreach (double x in new[] { -0.485, 0.485 }) m.Box(wood, x, y, 0, 0.035, 0.16, 0.63);
            }
            foreach (double x in new[] { -0.45, 0.45 })
                foreach (double z in new[] { -0.295, 0.295 }) m.Box("bois_sombre", x, 0.21, z, 0.05, 0.42, 0.05);
        }

        private static void Board(StallMesh m, string wood, double w, double d, double h, double thick, double leg)
        {
            m.Box(wood, 0, h - thick / 2, 0, w, thick, d);
            foreach (double x in new[] { -1.0, 1.0 })
            {
                foreach (double z in new[] { -1.0, 1.0 }) m.Box("bois_sombre", x * (w / 2 - leg), (h - thick) / 2, z * (d / 2 - leg * 0.7), leg, h - thick, leg);
                m.Box("bois_sombre", x * (w / 2 - leg), h * 0.3, 0, leg * 0.6, leg * 0.7, d - leg * 2);
            }
        }

        private static void Cushion(StallMesh m)
        {
            m.Box("bois_sombre", 0, 0.05, 0, 1, 0.1, 0.9);
            m.Surface("velours", 8, 8, (u, v) =>
            {
                double x = u - 0.5, z = v - 0.5, lift = Math.Pow(Math.Max(0, (1 - 16 * x * x * x * x) * (1 - 16 * z * z * z * z)), 0.5);
                return new P(x * 0.92, 0.09 + 0.13 * lift, z * 0.82);
            }, false);
        }

        /// <summary>Poisson couché sur le flanc : longueur 1 selon x, hauteur h, épaisseur w, queue de demi-largeur tail ; œil et dessin peints.</summary>
        internal static void Fish(StallMesh m, string cell, double h, double w, double tail)
        {
            m.Push(0, w * 0.5, 0, 0, -90);
            double Tall(double t) => h / 2 * Math.Pow(Math.Sin(Math.PI * Math.Pow(Math.Min(1, 0.02 + t * 0.94), 0.72)), 0.75) + 0.016;
            m.Surface(cell, 12, 12, (u, v) =>
            {
                double t = v, a = u >= 1 ? 0 : u * 2 * Math.PI, cap = v <= 0 || v >= 1 ? 0 : 1;
                return new P(-0.5 + 0.84 * t, Tall(t) * Math.Cos(a) * cap, Tall(t) * w / h * Math.Sin(a) * cap);
            }, true, false, (u, v) => (v, 0.5 + 0.48 * Math.Cos(u * 2 * Math.PI)));
            m.Surface(cell, 4, 2, (u, v) => new P(0.31 + 0.19 * v * (0.72 + 0.56 * Math.Abs(u - 0.5)), (u - 0.5) * 2 * (0.03 + (tail + 0.05) * v), 0), false, false, (u, v) => (0.88 + 0.1 * v, 0.3 + 0.55 * u));
            m.Surface(cell, 5, 1, (u, v) => new P(-0.12 + 0.3 * u + 0.05 * v, Tall(0.45 + 0.36 * u) * 0.9 + v * h * 0.24 * (1 - 0.65 * u), 0), false, false, (u, v) => (0.4 + 0.3 * u, 0.82 + 0.16 * v));
            m.Pop();
        }

        private static void Rock(StallMesh m, string cell, int seed)
        {
            m.Surface(cell, 9, 6, (u, v) =>
            {
                double k = u >= 1 ? 0 : u, a = k * 2 * Math.PI, b = (v - 0.5) * Math.PI, r = v <= 0 || v >= 1 ? 0 : Math.Cos(b);
                double lump = 0.76 + 0.34 * StallMesh.Hash(seed * 3.7 + Math.Round(k * 9) * 1.3 + (v <= 0 || v >= 1 ? 0 : Math.Round(v * 6)) * 5.1);
                return new P(0.47 * r * lump * Math.Sin(a), Math.Max(0, 0.3 + 0.36 * lump * Math.Sin(b)), 0.42 * r * lump * Math.Cos(a));
            }, true, true);
        }

        private static void Ingot(StallMesh m, string cell)
        {
            m.Surface(cell, 4, 3, (u, v) =>
            {
                int side = (int)Math.Round(u * 4) % 4, layer = (int)Math.Round(v * 3);
                double inside = layer == 0 || layer == 3 ? 0 : 1, k = layer <= 1 ? 1 : 0.76;
                double x = (side == 0 || side == 3 ? 1 : -1) * (0.5 - (1 - k) * 0.22), z = (side < 2 ? 1 : -1) * 0.22 * k;
                return new P(x * inside, layer <= 1 ? 0 : 0.22, z * inside);
            }, true, true, (u, v) => (u, 0.15 + 0.7 * v));
        }

        private static void Cluster(StallMesh m, string cell, int seed)
        {
            m.Ball("pierre_sombre", 0, 0.05, 0, 0.44, 0.13, 0.4, 9);
            for (int i = 0; i < 6; i++)
            {
                (double x, double z) = i == 0 ? (0, 0) : Arc(0.24, i * 72 + seed * 17);
                double h = (i == 0 ? 0.86 : 0.42 + 0.26 * StallMesh.Hash(seed + i)), r = 0.12 + 0.05 * StallMesh.Hash(seed * 2 + i);
                m.Push(x, 0.05, z, i * 72 + seed * 17, i == 0 ? 4 : 24);
                m.Lathe(cell, 6, true, (0, 0), (r, 0), (r * 0.9, h * 0.72), (0, h));
                m.Pop();
            }
        }

        private static void Anvil(StallMesh m)
        {
            m.Box("suie", 0, 0.06, 0, 0.5, 0.12, 0.34);
            m.Box("suie", 0, 0.2, 0, 0.28, 0.18, 0.18);
            m.Box("fer", -0.05, 0.38, 0, 0.62, 0.19, 0.24);
            m.Box("fer_clair", -0.05, 0.482, 0, 0.62, 0.016, 0.24);
            m.Rod("fer", 5, 8, t => new P(0.24 + 0.32 * t, 0.39 + 0.05 * t, 0), t => (0.115 * (1 - 0.88 * t), 0.09 * (1 - 0.85 * t)), Up);
        }

        /// <summary>Brouette de bois pleine de minerai : roue devant (+x), brancards derrière.</summary>
        private static void Wheelbarrow(StallMesh m)
        {
            foreach (double z in new[] { -0.17, 0.17 })
            {
                m.Stick("poutre", new P(0.4, 0.15, z * 0.45), new P(-0.5, 0.36, z * 1.2), 0.022);
                m.Stick("bois_sombre", new P(-0.2, 0.3, z), new P(-0.24, 0, z * 1.1), 0.02);
            }
            m.Push(0.4, 0.14, 0, 0, 90);
            m.Ring("bois_sombre", 0, 0, 0, 0.12, 0.018, 16, 5, 0.022);
            m.Ring("fer", 0, 0, 0, 0.135, 0.006, 16, 4, 0.024);
            m.Stick("bois_clair", new P(-0.12, 0, 0), new P(0.12, 0, 0), 0.012);
            m.Stick("bois_clair", new P(0, 0, -0.12), new P(0, 0, 0.12), 0.012);
            m.Lathe("bois_sombre", 8, true, (0, -0.06), (0.03, -0.06), (0.03, 0.06), (0, 0.06));
            m.Pop();
            m.Push(0, 0.34, 0, 0, 0, -8);
            m.Box("planches", 0, 0, 0, 0.56, 0.025, 0.36);
            foreach (double z in new[] { -1.0, 1.0 })
            {
                m.Push(0, 0.1, z * 0.2, 0, z * 14);
                m.Box("planches", 0, 0, 0, 0.62, 0.2, 0.022);
                m.Pop();
            }
            foreach (double x in new[] { -1.0, 1.0 })
            {
                m.Push(x * 0.3, 0.1, 0, 0, 0, x * -14);
                m.Box("planches", 0, 0, 0, 0.022, 0.2, 0.42);
                m.Pop();
            }
            for (int i = 0; i < 11; i++)
            {
                double x = -0.2 + 0.13 * (i % 4) + 0.03 * StallMesh.Hash(i), z = -0.11 + 0.11 * (i / 4);
                m.Push(x, 0.08 + 0.05 * StallMesh.Hash(i * 3), z, i * 47, 0, 0, 0.2 + 0.05 * StallMesh.Hash(i * 5));
                Rock(m, i % 4 == 1 ? "minerai_cuivre" : i % 4 == 3 ? "charbon" : "minerai_fer", i);
                m.Pop();
            }
            m.Pop();
        }
    }
}
