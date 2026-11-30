using EdS.Runtime;

namespace EdS.Data.Tests;

/// <summary>Sous-lot V2.73 (essai joué du 30 novembre 2026, point 10) : résolution et plein écran de l'écran titre.</summary>
public class V273ReglagesTests
{
    [Fact]
    public void Les_resolutions_sont_distinctes_triees_et_assez_grandes()
    {
        var modes = new[] { (1920, 1080), (640, 480), (1280, 720), (1920, 1080), (1280, 720), (1024, 768) };
        Assert.Equal(new[] { (1024, 768), (1280, 720), (1920, 1080) }, DisplayRules.Distinct(modes));
        Assert.Empty(DisplayRules.Distinct(null!));
    }

    [Fact]
    public void Le_pas_ne_boucle_pas_et_retrouve_la_plus_proche()
    {
        var list = DisplayRules.Distinct(new[] { (1024, 768), (1280, 720), (1920, 1080) });
        Assert.Equal(1, DisplayRules.Step(list, (1024, 768), 1));
        Assert.Equal(0, DisplayRules.Step(list, (1024, 768), -1));
        Assert.Equal(2, DisplayRules.Step(list, (1920, 1080), 1));
        Assert.Equal(1, DisplayRules.Step(list, (1150, 522), 1));   // hors liste : part de la plus proche en surface (1024 × 768), puis un pas
        Assert.Equal(-1, DisplayRules.Step(DisplayRules.Distinct(Array.Empty<(int, int)>()), (1, 1), 1));
    }

    [Fact]
    public void Les_libelles_disent_la_valeur()
    {
        Assert.Equal("Résolution : 1920 × 1080", DisplayRules.ResolutionLabel((1920, 1080)));
        Assert.Equal("Plein écran : oui", DisplayRules.FullscreenLabel(true));
        Assert.Equal("Plein écran : non", DisplayRules.FullscreenLabel(false));
        Assert.Equal("Volume", TitleMenu.Label(TitleAction.Volume));
    }
}
