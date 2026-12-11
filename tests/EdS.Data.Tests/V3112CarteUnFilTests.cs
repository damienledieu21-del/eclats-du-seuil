using EdS.Runtime;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.11.2 (défaut 8 de l'essai joué du 9 décembre 2026 : 10 s d'images lentes au village après la halte, pendant que la carte se repeignait) :
/// la carte peinte par le jeu se calcule sur un seul fil, celui qui est en priorité basse ; mêmes pixels qu'en partage ; le relevé des
/// saccades dit quand une carte se peint.
/// </summary>
[Trait("Category", "World")]
public sealed class V3112CarteUnFilTests
{
    private static string Game(string file) => File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", file));

    private static AdventureMap Map() => AdventureSession.Load(DataDirectory, Path.Combine(AppContext.BaseDirectory, "scenarios"),
        Path.Combine(Path.GetTempPath(), "eds_un_fil_" + Guid.NewGuid().ToString("N"), "sauvegarde.json")).Map;

    [Fact]
    public void Un_seul_fil_memes_pixels()
    {
        AdventureMap map = Map();
        Assert.False(GroundRelief.For(map.Whole).IsFlat);   // relecture indépendante : l'ombrage du relief est aussi calculé
        Assert.Equal(MapPainter.Paint(map, 300, 300), MapPainter.Paint(map, 300, 300, MapPainter.Margin, default, 1));
        Assert.Equal(MapPainter.Paint(map, 300, 300), MapPainter.Paint(map, 300, 300, MapPainter.Margin, default, 3));
    }

    [Fact]
    public void Nombre_de_fils_borne_et_annulation()
    {
        AdventureMap map = Map();
        Assert.Throws<ArgumentOutOfRangeException>(() => MapPainter.Paint(map, 10, 10, MapPainter.Margin, default, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => MapPainter.Paint(map, 10, 10, MapPainter.Margin, default, 65));
        Assert.InRange(MapPainter.DefaultThreads, 1, 64);   // revue Codex de la PR #339
        Assert.Contains("Math.Max(1, Math.Min(64, Environment.ProcessorCount / 2))",
            File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "src", "EdS.Runtime", "MapPainter.cs")), StringComparison.Ordinal);
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() => MapPainter.Paint(map, 50, 50, MapPainter.Margin, cancel.Token, 1));
    }

    [Fact]
    public void Le_jeu_peint_sur_un_fil_et_le_dit()
    {
        string painted = Game("PaintedMap.cs");
        // V3.14.5 : l'image peinte d'une aire entière est ensuite gardée dans le cache du jeu (MapImageCache).
        Assert.Contains("byte[] pixels = LowPriority.Run(() => MapPainter.Paint(map, width, height, MapPainter.Margin, cancel, 1));", painted, StringComparison.Ordinal);
        Assert.Contains("MapImageCache.TryLoad(cache, key, width * height * 4, out byte[] kept)", painted, StringComparison.Ordinal);
        Assert.Contains("Interlocked.Increment(ref _painting);", painted, StringComparison.Ordinal);
        Assert.Contains("Interlocked.Decrement(ref _painting);", painted, StringComparison.Ordinal);
        Assert.Contains("if (PaintedMap.Painting) text.Append(\" · carte en peinture\");", Game("FrameProbe.cs"), StringComparison.Ordinal);
    }
}
