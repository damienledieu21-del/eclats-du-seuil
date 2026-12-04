using EdS.Runtime;

namespace EdS.Data.Tests;

/// <summary>
/// V3.02 (chargement à la demande, accord de Damien du 4 décembre 2026) : (1/n) chargement progressif des mipmaps
/// (<see cref="TextureStreaming"/>) : budget de mémoire des textures, textures concernées.
/// </summary>
[Trait("Category", "Runtime")]
public sealed class V302ChargementTests
{
    [Theory]
    [InlineData(1224, false, 459)]   // GTX 470 de Damien
    [InlineData(512, false, TextureStreaming.MinBudgetMb)]
    [InlineData(0, false, TextureStreaming.MinBudgetMb)]
    [InlineData(-5, false, TextureStreaming.MinBudgetMb)]
    [InlineData(4096, false, 1536)]
    [InlineData(24576, false, TextureStreaming.MaxBudgetMb)]
    [InlineData(int.MaxValue, false, TextureStreaming.MaxBudgetMb)]
    [InlineData(8192, true, TextureStreaming.PhoneBudgetMb)]
    public void Budget_suit_la_memoire_video(int vram, bool phone, int expected) =>
        Assert.Equal(expected, TextureStreaming.BudgetMb(vram, phone));

    [Fact]
    public void Le_budget_croit_avec_la_memoire_video()
    {
        int last = 0;
        for (int vram = 0; vram <= 16384; vram += 64)
        {
            int b = TextureStreaming.BudgetMb(vram, false);
            Assert.InRange(b, TextureStreaming.MinBudgetMb, TextureStreaming.MaxBudgetMb);
            Assert.True(b >= last);
            last = b;
        }
    }

    [Fact]
    public void Lecture_au_lancement_reduite_de_trois_crans() => Assert.Equal(3, TextureStreaming.StartupReduction);

    [Theory]
    [InlineData("Assets/Viking Village/Textures/wood_d.png", TextureStreaming.Kind.Default)]
    [InlineData("Assets/EdS/Modeles/Batiments/moulin_n.png", TextureStreaming.Kind.Normal)]
    [InlineData(@"Assets\Style\Humains\peau.png", TextureStreaming.Kind.Default)]
    public void Texture_des_modeles_progressive(string path, TextureStreaming.Kind kind) =>
        Assert.True(TextureStreaming.Streams(path, kind, usedByModels: true, direct: false, mipmaps: true, readable: false));

    [Theory]
    [InlineData(false, false, true, false, TextureStreaming.Kind.Default)]   // hors des modèles
    [InlineData(true, true, true, false, TextureStreaming.Kind.Default)]    // posée par le code (sol, feuillage, icône)
    [InlineData(true, false, false, false, TextureStreaming.Kind.Default)]   // sans mipmaps
    [InlineData(true, false, true, true, TextureStreaming.Kind.Default)]     // lue par le code
    [InlineData(true, false, true, false, TextureStreaming.Kind.Other)]     // lutin, lumière…
    public void Texture_gardee_entiere(bool used, bool direct, bool mipmaps, bool readable, TextureStreaming.Kind kind) =>
        Assert.False(TextureStreaming.Streams("Assets/Style/x.png", kind, used, direct, mipmaps, readable));

    [Theory]
    [InlineData("Assets/EdS/Resources/EdsInterface/Icones/epee.png")]
    [InlineData("Assets/Fantasy RPG Icons Pack/potion.png")]
    [InlineData(@"Assets\Fantasy Wooden GUI  Free\panel.png")]
    [InlineData("Assets/TextMesh Pro/Fonts/atlas.png")]
    [InlineData("")]
    [InlineData(null)]
    public void Interface_et_chemins_vides_gardes(string? path) =>
        Assert.False(TextureStreaming.Streams(path!, TextureStreaming.Kind.Default, true, false, true, false));
}
