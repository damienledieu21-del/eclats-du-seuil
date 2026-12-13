using EdS.Runtime;

namespace EdS.Data.Tests;

/// <summary>
/// V3.18 (décision de Damien du 11 décembre 2026 : au moins huit sortes de monstres par donjon) : reconnaît une créature ajoutée par ce
/// chantier, pour que les tests des chantiers d'origine (V2.46 à V2.50.1) gardent leurs créatures et leurs chefs.
/// </summary>
internal static class V318TestData
{
    /// <summary>Espèces d'avant posées dans un nouveau lieu par le V3.18 (début de l'identifiant).</summary>
    public static readonly string[] OldSpeciesNewPlace = { "rat_crypte", "rat_geant_crypte", "moine_echo_chapelle", "araignee_cristal_grotte", "araignee_cristal_mine" };

    /// <summary>La créature <paramref name="id"/> est-elle une créature ajoutée par le V3.18 (espèce nouvelle, ou espèce d'avant dans un nouveau lieu) ?</summary>
    /// <remarks>
    /// V3.22 : une rare nommée (« _rare_ » dans l'identifiant) compte aussi comme ajoutée : les tests des chantiers d'origine la laissent de
    /// côté, ceux du V3.18 aussi (elle a ses propres tests, V322AreneRaresTests).
    /// </remarks>
    public static bool Added(string id) => id.Contains("_rare_") ||
        (DungeonCreatures.IsNew(id) || OldSpeciesNewPlace.Any(p => id.StartsWith(p, StringComparison.Ordinal)));
}
