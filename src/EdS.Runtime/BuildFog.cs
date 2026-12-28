using System;
using System.Collections.Generic;
using System.Linq;

namespace EdS.Runtime
{
    /// <summary>
    /// Essai du 28 décembre 2026 (« aucune brume dans le jeu construit ») : les variantes de brume que la construction doit garder, sans Unity. Par
    /// défaut, Unity ne garde que les modes de brume allumés dans les scènes construites ; la scène du jeu est vide, sa brume est posée en jouant :
    /// toutes les variantes de brume étaient retirées. <c>EdsBuildFog</c> pose ces réglages avant chaque construction, puis compte ce qui a été gardé.
    /// </summary>
    public static class BuildFog
    {
        /// <summary>Réglage « Fog Modes » des <c>GraphicsSettings</c> : 1 pour « Custom » (0 : « Automatic », d'après les scènes).</summary>
        public const string Stripping = "m_FogStripping";

        public const int Custom = 1;

        /// <summary>Modes gardés ou non : linéaire (dehors, grottes, Envers, « Noir complet »), exponentiel (le souvenir) ; le troisième ne sert pas.</summary>
        public static IReadOnlyList<(string Property, bool Keep)> Modes { get; } =
            new[] { ("m_FogKeepLinear", true), ("m_FogKeepExp", true), ("m_FogKeepExp2", false) };

        /// <summary>Mots-clés de shader que ces modes demandent.</summary>
        public static IReadOnlyList<string> Keywords { get; } = new[] { "FOG_LINEAR", "FOG_EXP" };

        /// <summary>Shaders regardés pendant la construction : le décor, le sol, la neige, l'herbe.</summary>
        public static IReadOnlyList<string> Watched { get; } =
            new[] { "Universal Render Pipeline/Lit", "Universal Render Pipeline/Terrain/Lit", "EdS/Neige", "EdS/Herbe" };

        /// <summary>
        /// Ce qui ne va pas après une construction, ou null. <paramref name="set"/> : les réglages sont posés ; <paramref name="kept"/> : pour chaque
        /// shader regardé que la construction a compilé, les mots-clés de brume gardés (vide quand Unity a tout repris de la construction d'avant).
        /// </summary>
        public static string? Problem(bool set, IReadOnlyDictionary<string, ISet<string>> kept)
        {
            if (kept is null) throw new ArgumentNullException(nameof(kept));
            if (!set)
                return "le réglage de la brume n'a pas pu être posé : le jeu construit n'aura sans doute pas de brume. Dans Unity : Edit → Project Settings → "
                    + "Graphics → Fog Modes → Custom, cocher Linear et Exponential, puis reconstruire.";
            List<string> lacking = kept.OrderBy(k => k.Key, StringComparer.Ordinal).Where(k => Keywords.Any(w => !k.Value.Contains(w)))
                .Select(k => k.Key + " (" + string.Join(", ", Keywords.Where(w => !k.Value.Contains(w))) + ")").ToList();
            return lacking.Count == 0 ? null : "le jeu construit n'a pas toute sa brume, il manque des variantes à : " + string.Join(" ; ", lacking) + ".";
        }
    }
}
