using System;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.15.8 (essai en jeu du 11 décembre 2026, build de main a045849) : les rochers du catalogue (<c>StyleSlot.Rock</c>, prefabs
    /// « pf_boulder_… ») apparaissaient presque blancs, crème et lisses au soleil (bassin de la cascade, bord du lac, front de la Grande
    /// carrière, relais du pont). Règle pure, affichage seulement : quelle teinte multiplie la couleur de base des matières d'un rocher.
    /// </summary>
    public static class RockLooks
    {
        /// <summary>
        /// Teinte d'un rocher du catalogue (rouge, vert, bleu). Départ : la teinte des gravats (<see cref="RuinTint"/>, V2.96, 0,62 / 0,60 /
        /// 0,56), déjà jugée bonne pour les pierres de l'atelier ; un peu plus sombre (0,60 contre 0,62 au rouge : le crème est plus clair
        /// que la pierre des ruines) et un peu plus chaude (le bleu baisse plus que le rouge : 0,87 du rouge au lieu de 0,90) pour que la
        /// roche tire sur le brun-gris et non sur le blanc cassé. Une seule teinte, donc une seule matière copiée par matière d'origine.
        /// </summary>
        public static readonly (double R, double G, double B) Tint = (0.60, 0.57, 0.52);

        /// <summary>La teinte des gravats des ruines (V2.96), pour comparaison et pour les rochers qui l'ont déjà.</summary>
        public static readonly (double R, double G, double B) RuinTint = (0.62, 0.60, 0.56);

        /// <summary>Préfixe des identifiants des rochers des gravats d'une ruine (<c>RebuildDecor.RubbleRocks</c>), qui ont leur propre teinte.</summary>
        public const string RubblePrefix = "gravats/";

        /// <summary>
        /// Le rocher d'identifiant <paramref name="id"/> prend-il la teinte <see cref="Tint"/> ? Non pour les gravats des ruines : ils ont déjà
        /// la teinte <see cref="RuinTint"/> (même rendu qu'avant, jamais teintés deux fois). Oui pour tout autre rocher, identifiant vide compris.
        /// </summary>
        public static bool Tinted(string? id) =>
            id == null || !id.StartsWith(RubblePrefix, StringComparison.Ordinal);

        /// <summary>
        /// La teinte à multiplier à un rocher d'identifiant <paramref name="id"/> : <see cref="Tint"/>, ou le blanc (1, 1, 1 : aucun changement)
        /// pour un rocher qui a déjà la sienne.
        /// </summary>
        public static (double R, double G, double B) TintFor(string? id) => Tinted(id) ? Tint : (1.0, 1.0, 1.0);
    }
}
