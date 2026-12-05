using System;
using System.IO;

namespace EdS.Data.Tests;

/// <summary>
/// V3.05 (accord de Damien du 5 décembre 2026, « Fait 1 et 2 ») : un changement de zone se construit par morceaux, une image après l'autre,
/// sous l'écran de chargement (essai automatique du même jour : 4 à 18 s d'une seule image en revenant dans les Vallons). Lecture du code Unity.
/// </summary>
[Trait("Category", "Runtime")]
public sealed class V305PortesTests
{
    private static string Script(string folder, string name) =>
        File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", folder, name));

    [Fact]
    public void Changement_de_zone_par_morceaux()
    {
        string game = Script("Game", "EdsGame.cs");
        int change = game.IndexOf("private void ChangeSession(AdventureSession a)", StringComparison.Ordinal);
        int stepwise = game.IndexOf("_changing = ShowAdventureSessionSteps(true).GetEnumerator();", change, StringComparison.Ordinal);
        Assert.True(change > 0 && stepwise > change);
        // Chaque image : un morceau d'au plus ChangeSliceMs, puis rien d'autre de l'aventure (ni commande, ni monde qui avance).
        int update = game.IndexOf("private void UpdateAdventure()", StringComparison.Ordinal);
        int step = game.IndexOf("if (_changing != null)\n            {\n                StepChange();", update, StringComparison.Ordinal);
        int preview = game.IndexOf("PreviewLook();", update, StringComparison.Ordinal);
        Assert.True(update > 0 && step > update && preview > step);
        Assert.Contains("while (more && slice.Elapsed.TotalMilliseconds < ChangeSliceMs);", game, StringComparison.Ordinal);
        // Les repères de la nouvelle zone aussi, et l'interface cachée pendant la construction.
        Assert.Contains("_markers = new WorldMarkers(_adventure, stepwiseMarkers);", game, StringComparison.Ordinal);
        Assert.Contains("&& !TalentsOpen && _changing == null;", game, StringComparison.Ordinal);
        // Quitter l'aventure arrête une construction en cours ; l'essai automatique attend la fin d'une construction.
        Assert.Contains("if (_changing != null)   // V3.05 : une construction de zone en cours s'arrête avec l'aventure", game, StringComparison.Ordinal);
        Assert.Contains("if (EdsGame.ZoneChanging) return;", Script("Editor", "EdsAutoTrial.cs"), StringComparison.Ordinal);
    }
}
