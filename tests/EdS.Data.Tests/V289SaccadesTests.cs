using EdS.Runtime;

namespace EdS.Data.Tests;

/// <summary>
/// V2.89 (essais automatiques du 29 novembre au 1er décembre 2026 : dehors, une image de plus de 100 ms environ toutes les 2,0 s) : relevé
/// des étapes d'une image (<see cref="HitchLog"/>) et recherche de la neige posée étalée sur plusieurs images (<c>SnowCover</c>).
/// </summary>
[Trait("Category", "Runtime")]
public sealed class V289SaccadesTests
{
    [Fact]
    public void Image_ordinaire_rien_et_etapes_remises_a_zero()
    {
        var log = new HitchLog();
        log.Lap("monde", 12);
        Assert.Null(log.Close(0.05, 0, "zone.vallons", ""));
        Assert.Equal(0, log.Count);
    }

    [Fact]
    public void Saccade_les_etapes_les_plus_longues_et_le_reste()
    {
        var log = new HitchLog();
        log.Lap("monde", 4);
        log.Lap("neige posée", 60);
        log.Lap("monde", 2);   // la même étape s'additionne
        log.Lap("interface", 0.2);   // trop courte pour être nommée
        string? line = log.Close(0.150, 1, "zone.vallons", "16:20:01.5");
        Assert.Equal("16:20:01.5 · zone.vallons · image 150.0 ms · jeu 66.2 ms · reste (rendu, éditeur, autre) 83.8 ms · ramassages de la mémoire : 1"
            + " · neige posée 60.0, monde 6.0", line);
        Assert.Equal(0, log.Count);
    }

    [Fact]
    public void Etapes_bornees_et_durees_negatives_a_zero()
    {
        var log = new HitchLog();
        for (int i = 0; i < HitchLog.MaxLaps + 10; i++) log.Lap("étape " + i, 1);
        Assert.Equal(HitchLog.MaxLaps, log.Count);
        log.Lap("étape 0", -5);
        log.Lap("étape 1", double.NaN);
        Assert.Contains("jeu 58.0 ms", log.Close(0.2, 0, "", ""));
        Assert.Throws<ArgumentNullException>(() => log.Lap(null!, 1));
    }

    [Fact]
    public void La_neige_posee_ne_parcourt_plus_tout_le_decor_d_un_coup()
    {
        string snow = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "SnowCover.cs"));
        Assert.DoesNotContain("GetComponentsInChildren", snow, StringComparison.Ordinal);
        Assert.Contains("_clock.Elapsed.TotalMilliseconds >= WinterLook.ScanBudgetMs", snow, StringComparison.Ordinal);
        Assert.True(WinterLook.ScanBudgetMs > 0 && WinterLook.ScanBudgetMs <= 3);
        string game = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "EdsGame.cs"));
        // V3.10 : l'image se compte depuis FrameEdges (avant tout autre script), ajouté par le jeu au lancement.
        Assert.Contains("gameObject.AddComponent<FrameEdges>();", game, StringComparison.Ordinal);
        string edges = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "FrameEdges.cs"));
        Assert.Contains("FrameProbe.Frame();", edges, StringComparison.Ordinal);
    }
}
