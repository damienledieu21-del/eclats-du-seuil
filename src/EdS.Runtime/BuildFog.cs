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

        /// <summary>
        /// Shaders regardés pendant la construction (le décor, le sol, la neige, l'herbe) et leur passe à brume. Relecture indépendante de la PR #432 : les
        /// passes d'ombre et de profondeur n'ont jamais de brume ; seules, elles auraient fait croire qu'il en manque.
        /// </summary>
        public static IReadOnlyList<(string Shader, string Pass)> Watched { get; } = new[]
        {
            ("Universal Render Pipeline/Lit", "ForwardLit"), ("Universal Render Pipeline/Terrain/Lit", "ForwardLit"), ("EdS/Neige", "Neige"), ("EdS/Herbe", "Herbe"),
            ("EdS/Facade", "Forward"), ("EdS/Sol", "Sol"), ("EdS/Dessous", "Forward"),
            ("EdS/Objet", "Forward"), ("EdS/EauDessous", "Forward"),   // V3.28.1 : les dessous
        };

        /// <summary>La passe <paramref name="pass"/> de <paramref name="shader"/> doit-elle garder la brume ?</summary>
        public static bool Carries(string? shader, string? pass) => Watched.Any(w => w.Shader == shader && w.Pass == pass);

        /// <summary>Ce qui empêchera sûrement la brume, ou null : le réglage n'a pas pu être posé (<paramref name="set"/> faux).</summary>
        public static string? Problem(bool set) => set ? null
            : "le réglage de la brume n'a pas pu être posé : le jeu construit n'aura sans doute pas de brume. Dans Unity : Edit → Project Settings → "
                + "Graphics → Fog Modes → Custom, cocher Linear et Exponential, puis reconstruire.";

        /// <summary>
        /// Les variantes de brume qui semblent manquer, ou null. <paramref name="kept"/> : pour chaque shader dont la passe à brume a été compilée, les mots-clés
        /// gardés (vide quand Unity a tout repris de la construction d'avant). Un indice, pas une preuve : dit dans la Console seulement.
        /// </summary>
        public static string? Lacking(IReadOnlyDictionary<string, ISet<string>> kept)
        {
            if (kept is null) throw new ArgumentNullException(nameof(kept));
            List<string> lacking = kept.OrderBy(k => k.Key, StringComparer.Ordinal).Where(k => Keywords.Any(w => !k.Value.Contains(w)))
                .Select(k => k.Key + " (" + string.Join(", ", Keywords.Where(w => !k.Value.Contains(w))) + ")").ToList();
            return lacking.Count == 0 ? null : "le jeu construit n'a peut-être pas toute sa brume ; variantes absentes : " + string.Join(" ; ", lacking)
                + ". Regarder la brume dans le jeu construit.";
        }
    }
}
