using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Story;

namespace EdS.Data.Zones
{
    /// <summary>
    /// Correctifs du 21 décembre 2026 (l'écran affichait « En cours : text.event.lune_faille_bourg.name ») : les textes que le jeu demande pour un
    /// événement du monde, quelle que soit sa source (zone, caravane, faille de la lune…) : son nom, et ce qu'il dit à chaque moment par où il
    /// peut passer. Un moment se dit par le texte de la variante (<c>text.event.&lt;id&gt;.&lt;variante&gt;.&lt;moment&gt;</c>), sinon par celui de
    /// l'événement (<c>text.event.&lt;id&gt;.&lt;moment&gt;</c>), comme le lit <c>AdventureSession.EventText</c>.
    /// </summary>
    public static class EventTexts
    {
        /// <summary>Clé du nom de l'événement <paramref name="id"/> (bandeau « En cours : … »).</summary>
        public static string NameKey(string id) => "text.event." + id + ".name";

        /// <summary>Moments que l'événement peut annoncer (hors de son nom et de ses cicatrices).</summary>
        public static IReadOnlyList<string> Moments(WorldEventDefinition e)
        {
            if (e is null) throw new ArgumentNullException(nameof(e));
            var list = new List<string>();
            if (e.AnnounceMinutes > 0) list.Add("annonce");
            list.Add("debut");
            if (e.Waves > 1) list.Add("vague");
            if (!e.Settles) list.Add("fin");
            else
            {
                list.Add("victoire");
                // Une faille de la lune ne se perd jamais : ni échec, ni absence à dire (V3.24.7).
                if (!e.RedNight)
                {
                    list.Add("defaite");
                    list.Add("absence");
                }
                if (e.GuardsPercent > 0 || e.Kind == WorldEventKind.Fire) list.Add("passee");
            }
            if (e.Reward != null) list.AddRange(new[] { "recompense", "attente", "merci" });
            return list;
        }

        /// <summary>Moments d'une cicatrice (<see cref="WorldEventDefinition.Scar"/>), dits par un texte commun à toutes ses places.</summary>
        public static readonly IReadOnlyList<string> ScarMoments = new[]
        {
            "cicatrice", "cicatrice_grandit", "cicatrice_recule", "cicatrice_guerie", "cicatrice_purifiee", "cicatrice_rode", "cicatrice_propagee",
        };

        /// <summary>Clés absentes de <paramref name="texts"/> pour l'événement <paramref name="e"/> (la clé commune d'un moment sans texte propre), dans l'ordre ; vide : il a tous ses textes.</summary>
        public static IReadOnlyList<string> Missing(WorldEventDefinition e, TextCatalog texts)
        {
            if (texts is null) throw new ArgumentNullException(nameof(texts));
            var missing = new List<string>();
            if (!texts.Has(NameKey((e ?? throw new ArgumentNullException(nameof(e))).Id))) missing.Add(NameKey(e.Id));
            string prefix = "text.event." + e.Id + ".";
            foreach (string moment in Moments(e))
                if (!texts.Has(prefix + moment) && (e.Groups.Count == 0 || !e.Groups.All(g => g.Id.Length > 0 && texts.Has(prefix + g.Id + "." + moment))))
                    missing.Add(prefix + moment);
            if (e.Scar != null)
            {
                foreach (string moment in ScarMoments)
                    if (!texts.Has(prefix + moment)) missing.Add(prefix + moment);
                foreach (WorldEventGroup g in e.Groups)
                    if (!texts.Has(prefix + "lieu." + g.Id)) missing.Add(prefix + "lieu." + g.Id);
            }
            return missing;
        }
    }
}
