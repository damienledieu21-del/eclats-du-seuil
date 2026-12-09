namespace EdS.Data.Tests;

/// <summary>
/// V3.09 : petits défauts de l'essai joué du 8 décembre 2026, soir (jeu construit, PC de Damien). Scripts Unity : vérifiés dans leurs sources.
/// </summary>
[Trait("Category", "World")]
public sealed class V309PetitsDefautsTests
{
    private static string Game(string file) => File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", file));

    [Fact]
    public void La_reprise_apres_une_chute_se_construit_par_morceaux()
    {
        // Défaut 3 : la reprise (même zone, héros à terre à la dernière image) passe par la construction par morceaux sous un écran noir court.
        string game = Game("EdsGame.cs");
        Assert.Contains("bool revive = !zoneChange && _shownZone != null && _wasDefeated;", game);
        Assert.Contains("bool stepped = _shownZone != null;", game);   // V3.11 : toute session après la première (la halte aussi)
        Assert.Contains("if (!revive && a.Travels != _shownTravels) _loading.StartHold(screen, _changeText);", game);
        Assert.Contains("_wasDefeated = a.World.IsDefeated;", game);
        Assert.Contains("_wasDefeated = false;", game);
        // Relecture indépendante : aussi après le monde de l'image (une chute à cette image, reprise prise à la suivante).
        int advance = game.IndexOf("FrameProbe.Lap(\"monde (Advance)\");", StringComparison.Ordinal);
        Assert.True(advance > 0 && game.IndexOf("if (a.Opened == _shownSession) _wasDefeated = a.World.IsDefeated;", advance, StringComparison.Ordinal) > advance);
        int change = game.IndexOf("private void ChangeSession(AdventureSession a)", StringComparison.Ordinal);
        int steps = game.IndexOf("if (stepped)", change, StringComparison.Ordinal);
        int direct = game.IndexOf("ShowAdventureSession();", change, StringComparison.Ordinal);
        Assert.True(change > 0 && steps > change && direct > steps);
    }

    [Fact]
    public void Releve_des_corps_lents_et_fil_de_lecture_en_retrait()
    {
        string arena = Game("ArenaView.cs");
        Assert.Contains("public const double SlowBodyMs = 40.0;", arena);
        Assert.Contains("Corps lent (détail) : ", arena);
        string markers = Game("WorldMarkers.cs");
        Assert.Contains("FrameProbe.Lap(\"repères : corps des PNJ\");", markers);
        string game = Game("EdsGame.cs");
        Assert.Contains("worker.Priority = System.Threading.ThreadPriority.BelowNormal;", game);
        Assert.Contains("worker.Priority = before;", game);
    }
}
