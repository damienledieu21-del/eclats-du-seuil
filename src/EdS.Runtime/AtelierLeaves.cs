using System;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.29.2 : la couleur des feuillages de l'atelier, de près et de loin. Les imposteurs (<see cref="AtelierTrees.ImpostorColumn"/>) sont des arbres peints avec leurs
    /// ombres : éclairés une seconde fois, ils faisaient des silhouettes bleu-noir. Chacun reçoit un facteur de lumière qui lui rend la couleur moyenne de l'arbre qu'il
    /// remplace, dans chaque saison ; mesuré hors de Unity par <c>scripts/atelier/campagne/arbres.py imposteurs</c>, avec les textures et les maillages livrés.
    /// </summary>
    public static class AtelierLeaves
    {
        /// <summary>Printemps, été, automne, hiver, dans l'ordre de <see cref="TreeEssence"/>.</summary>
        private static readonly (double R, double G, double B)[,] Gains =
        {
            { (1.78, 2.09, 1.07), (2.63, 3.53, 2.87), (2.86, 2.5, 1.75), (0.53, 0.54, 0.76) },   // chene
            { (1.5, 1.8, 0.99), (2.12, 2.82, 2.31), (2.23, 2.03, 1.7), (0.94, 0.82, 0.88) },   // hetre
            { (1.71, 2.01, 1.24), (2.8, 3.6, 3.36), (2.66, 2.5, 2.08), (0.45, 0.46, 0.62) },   // chataignier
            { (1.77, 2.29, 1.13), (2.43, 3.12, 2.81), (2.72, 2.4, 1.39), (0.92, 0.92, 1.19) },   // bouleau
            { (3.47, 3.6, 2.91), (3.03, 3.6, 3.48), (3.43, 3.6, 3.6), (2.65, 2.83, 2.44) },   // epicea
            { (0.76, 1.2, 0.95), (0.56, 1.01, 1.03), (0.58, 1.02, 1.03), (0.64, 1, 1) },   // pin
            { (2.13, 3.6, 0.96), (1.09, 1.94, 0.96), (2.77, 2.29, 1.08), (0.56, 0.61, 1.21) },   // saule
            { (1.54, 1.78, 0.98), (2.09, 2.81, 1.82), (2.35, 2.23, 1.79), (0.47, 0.48, 0.69) },   // aulne
            { (3.6, 3.4, 3.6), (3.6, 3.6, 3.6), (3.6, 3.6, 3.6), (2.72, 2.64, 3.6) },   // cypres
            { (2, 3.22, 0.98), (2.12, 2.94, 1.99), (2.59, 2.12, 1.27), (0.53, 0.48, 0.64) },   // pommier
            { (3, 3.6, 2.12), (1.96, 2.71, 1.99), (2.21, 1.83, 1.29), (0.45, 0.45, 0.56) },   // poirier
            { (0.45, 0.45, 0.45), (0.45, 0.45, 0.45), (0.45, 0.45, 0.45), (0.45, 0.45, 0.45) },   // mort
            { (0.45, 0.45, 0.46), (0.45, 0.45, 0.47), (0.45, 0.45, 0.47), (0.45, 0.45, 0.47) },   // foudroye
            { (0.49, 0.49, 0.66), (0.49, 0.49, 0.67), (0.49, 0.49, 0.66), (0.49, 0.49, 0.66) },   // corrompu
        };

        /// <summary>
        /// La correction de l'imposteur d'une essence dans une saison (0 printemps à 3 hiver), et sa portée (<c>FeuilleImposteur</c>) : 1, ce qui est vert seulement ; 2,
        /// tout l'arbre (feuillage roux, rameaux nus, arbre mort).
        /// </summary>
        public static (double R, double G, double B, double Reach) ImpostorGain(TreeEssence essence, int season)
        {
            int s = AtelierTrees.Season(season);
            var g = Gains[(int)essence, s];
            bool dead = essence == TreeEssence.Mort || essence == TreeEssence.Foudroye || essence == TreeEssence.Corrompu;
            bool whole = dead || essence == TreeEssence.Pin || s >= 2 && essence != TreeEssence.Epicea && essence != TreeEssence.Cypres;
            return (g.R, g.G, g.B, whole ? 2 : 1);
        }

        /// <summary>
        /// Facteur de lumière d'un feuillage peint trop pâle : les saules (presque gris), le bouleau et les fruitiers d'été, les jeunes feuilles du printemps ; 1 ailleurs.
        /// </summary>
        public static StyleTint LeafTint(TreeEssence essence, int season)
        {
            int s = AtelierTrees.Season(season);
            bool bare = essence == TreeEssence.Mort || essence == TreeEssence.Foudroye || essence == TreeEssence.Corrompu;
            bool evergreen = essence == TreeEssence.Epicea || essence == TreeEssence.Pin || essence == TreeEssence.Cypres;
            if (bare || evergreen || s >= 2) return StyleTint.White;
            if (s == 0) return new StyleTint(0.76, 0.80, 0.62);
            return essence switch
            {
                TreeEssence.Saule => new StyleTint(0.50, 0.66, 0.50),
                TreeEssence.Bouleau => new StyleTint(0.76, 0.84, 0.72),
                TreeEssence.Pommier => new StyleTint(0.72, 0.82, 0.70),
                TreeEssence.Poirier => new StyleTint(0.85, 0.90, 0.80),
                TreeEssence.Aulne => new StyleTint(1.0, 0.98, 0.70),
                _ => StyleTint.White,
            };
        }
    }
}
