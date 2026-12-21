using System.Collections.Generic;
using EdS.Domain.Time;
using EdS.Runtime;

namespace EdS.Tools.Saves
{
    /// <summary>
    /// V3.24.7 (« Nuits de lune fendue », décision 1 de Damien du 19 décembre 2026) : lieu d'essai « lune », sur la place du Bourg, à côté
    /// de la place du colporteur de l'Envers, un quart d'heure du monde (moins de deux minutes) avant la nuit. La Nuit Rouge suit la DATE
    /// RÉELLE (une fois par mois) : dans Unity, le menu « Essais → Lune fendue → Nuit Rouge » donne au jeu un instant de la prochaine Nuit
    /// Rouge (<see cref="RedNightProbe"/> pour les tests) ; à 22 h du monde, la nuit de lune fendue commence : le colporteur arrive, les failles
    /// de la lune s'ouvrent (l'une à 22 m du colporteur), les reflets marchent sur les routes, les Échos de la brume sortent, les boutiques
    /// ferment (sauf l'auberge). Outil seulement : aucune règle ni donnée ne change.
    /// </summary>
    public static partial class EssaiSave
    {
        public const string MoonPlace = "lune";

        /// <summary>La place du colporteur de l'Envers (donnée de <c>story.json</c>, vérifiée par les tests).</summary>
        public const double PeddlerX = -1094.0, PeddlerZ = -39.5;

        /// <summary>Minute du monde du lieu : 21 h 45, un quart d'heure avant la nuit (la fabrication joue 3 s, sans date : rien ne se juge).</summary>
        public const int MoonMinute = 21 * 60 + 45;

        /// <summary>Un instant de la Nuit Rouge de janvier 2027 (le 7, dix minutes après 19 h à Paris) : celui que les tests donnent au jeu.</summary>
        public static readonly long RedNightProbe = LunarCalendar.RedNightOf(2027, 1).StartUtc + 600;

        internal static IEnumerable<EssaiPlace> MoonPlaces() => new[]
        {
            new EssaiPlace(MoonPlace, AdventureSession.ZoneId, "place_du_bourg",
                "sur la place du Bourg, à la place du colporteur de l'Envers, à 21 h 45 du monde : à 22 h, la Nuit Rouge (lune rouge et fendue, failles de la lune — l'une à 22 m —, "
                + "reflets sur les routes, Échos de la brume, boutiques fermées sauf l'auberge, villageois derrière leur porte, colporteur de l'Envers)",
                new EssaiTarget("place du colporteur de l'Envers", PeddlerX, PeddlerZ, 3), Minute: MoonMinute,
                Condition: "la Nuit Rouge suit la DATE RÉELLE (une fois par mois, vers 19 h à Paris) : dans Unity, menu « Éclats du Seuil → Essais → Lune fendue → Nuit Rouge », "
                    + "puis attendre 22 h du monde (moins de deux minutes) ; « Veille » montre l'annonce (lune qui rosit), « Date réelle » revient à l'heure vraie"),
        };

        /// <summary>Ligne du résumé : la prochaine Nuit Rouge à la date réelle <paramref name="nowUtcSeconds"/> (heure de Paris).</summary>
        internal static string MoonLine(long nowUtcSeconds) =>
            LunarCalendar.NextRedNight(nowUtcSeconds) is RedNight next
                ? $"Nuit Rouge à la date réelle : la prochaine commence le {ParisText(next.StartUtc * 1000)} et dure 3 h 07 (en jeu : les nuits du monde qui la touchent)."
                : "Nuit Rouge : aucune après la fin du calendrier.";
    }
}
