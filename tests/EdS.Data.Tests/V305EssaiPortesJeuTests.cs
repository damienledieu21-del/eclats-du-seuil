using System;
using System.IO;
using EdS.Runtime;

namespace EdS.Data.Tests;

/// <summary>
/// V3.05 (3e partie) : essai des portes dans le jeu construit, demandé par un fichier du dossier des données ; une porte à la fois, la
/// construction finie. Lecture du code Unity.
/// </summary>
[Trait("Category", "Runtime")]
public sealed class V305EssaiPortesJeuTests
{
    private static string Game(string name) => File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", name));

    [Fact]
    public void Essai_des_portes_demande_par_un_fichier_et_jamais_dans_l_editeur()
    {
        string trial = Game("DoorTrial.cs"), game = Game("EdsGame.cs");
        Assert.Contains("if (adventure == null || Application.isEditor) return null;", trial, StringComparison.Ordinal);
        Assert.Contains("File.Delete(trigger);", trial, StringComparison.Ordinal);   // un seul essai par demande
        Assert.Contains("public const string TriggerName = \"essai-portes.txt\";", trial, StringComparison.Ordinal);
        Assert.Contains("_doorTrial = DoorTrial.Requested(_adventure, door => _arrival.ReadyFor(", game, StringComparison.Ordinal);
        Assert.Contains("_doorTrial.Frame(_changing != null || _buildWait >= 0 || _loading.Holding);", game, StringComparison.Ordinal);
        // Le parcours des portes est celui de l'essai de l'éditeur.
        Assert.NotEmpty(EssaiRoutes.Route("sombres"));
    }
}
