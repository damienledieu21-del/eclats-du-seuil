using EdS.Domain.Space;
using EdS.Runtime;
using static EdS.Data.Tests.V228b2PassageTests;

namespace EdS.Data.Tests;

/// <summary>V2.80 (essai joué du 30 novembre 2026, point 16 : carte noire) : un calcul d'image qui échoue n'est plus silencieux.</summary>
public class V280CarteTests
{
    private static AdventureMap Area() => new(new CombatSpace(At(0, 0), At(40, 40)), Array.Empty<MapPlace>());

    [Fact]
    public void Un_calcul_qui_echoue_garde_son_erreur()
    {
        var images = new MapImages((map, w, h, cancel) => Task.FromException<byte[]>(new InvalidOperationException("peinture impossible")));
        AdventureMap map = Area();
        images.For(map);
        MapImages.Entry entry = images.For(map);   // relève le calcul fini
        Assert.Null(entry.Pixels);
        Assert.NotNull(entry.Error);
        Assert.Equal("peinture impossible", entry.Error!.Message);
        Assert.False(entry.ErrorReported);
    }

    [Fact]
    public void Un_echec_est_signale_une_fois_meme_par_la_mini_carte()
    {
        // Revue Codex de la PR #294 : la mini-carte passe par Shown, qui ne rend que des images prêtes ; l'échec est signalé par l'événement.
        var images = new MapImages((map, w, h, cancel) => Task.FromException<byte[]>(new InvalidOperationException("peinture impossible")));
        var failed = new List<MapImages.Entry>();
        images.Failed += failed.Add;
        AdventureMap map = Area();
        Assert.Null(images.Shown(map));
        Assert.Null(images.Shown(map));   // relève le calcul fini
        Assert.Null(images.Shown(map));
        Assert.Single(failed);
        Assert.Equal("peinture impossible", failed[0].Error!.Message);
    }

    [Fact]
    public void Un_calcul_reussi_n_a_pas_d_erreur()
    {
        var images = new MapImages((map, w, h, cancel) => Task.FromResult(new byte[4]));
        AdventureMap map = Area();
        images.For(map);
        MapImages.Entry entry = images.For(map);
        Assert.NotNull(entry.Pixels);
        Assert.Null(entry.Error);
    }

    [Fact]
    public void La_taille_de_l_image_suit_le_cote_maximal()
    {
        var big = new AdventureMap(new CombatSpace(At(0, 0), At(4000, 3000)), Array.Empty<MapPlace>());
        Assert.Equal((2048, 2048), MapPainter.Size(big));
        Assert.Equal((1024, 1024), MapPainter.Size(big, MapPainter.PixelsPerMeter, MapPainter.Margin, 1024));
        Assert.Throws<ArgumentOutOfRangeException>(() => MapPainter.Size(big, MapPainter.PixelsPerMeter, MapPainter.Margin, 8));
    }

    [Fact]
    public void Les_images_d_un_PC_modeste_sont_plus_petites()
    {
        var big = new AdventureMap(new CombatSpace(At(0, 0), At(4000, 3000)), Array.Empty<MapPlace>());
        var modest = new MapImages((map, w, h, cancel) => Task.FromResult(new byte[4]), 1024);
        MapImages.Entry entry = modest.For(big);
        Assert.Equal((1024, 1024), (entry.Width, entry.Height));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapImages(null, 4));
    }

    [Fact]
    public void La_legende_dit_si_la_carte_se_dessine_ou_si_elle_est_indisponible()
    {
        string book = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "AdventureBook.cs")).Replace("\r\n", "\n");
        Assert.Contains("painted != null ? MapLegend : PaintedMap.Failed(map) ? MapLegend + MapUnavailable : MapLegend + MapPainting;", book, StringComparison.Ordinal);
        Assert.Contains("carte indisponible", book, StringComparison.Ordinal);
    }
}
