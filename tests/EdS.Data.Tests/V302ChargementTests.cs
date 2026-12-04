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

    [Fact]
    public void Empreinte_des_fichiers()
    {
        var a = new[] { ("Assets/m.mat", 10L, 11L), ("Assets/t.png", 20L, 21L) };
        string stamp = TextureStreaming.Stamp(a);
        Assert.Equal(stamp, TextureStreaming.Stamp(a.Reverse()));   // l'ordre ne compte pas
        Assert.Equal(stamp, TextureStreaming.Stamp(new[] { ("Assets\\m.mat", 10L, 11L), ("Assets/t.png", 20L, 21L) }));
        Assert.NotEqual(stamp, TextureStreaming.Stamp(new[] { ("Assets/m.mat", 12L, 11L), ("Assets/t.png", 20L, 21L) }));   // matériau changé
        Assert.NotEqual(stamp, TextureStreaming.Stamp(new[] { ("Assets/m.mat", 10L, 11L), ("Assets/t.png", 20L, 22L) }));   // importation
        Assert.NotEqual(stamp, TextureStreaming.Stamp(a.Take(1)));   // fichier retiré
        Assert.StartsWith("0:", TextureStreaming.Stamp(Array.Empty<(string, long, long)>()));
        Assert.Throws<ArgumentNullException>(() => TextureStreaming.Stamp(null!));
    }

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

/// <summary>V3.02 (2/n) : sol gardé sur le disque (<see cref="GroundFile"/>).</summary>
[Trait("Category", "Runtime")]
public sealed class V302SolTests
{
    private static (float[,] H, float[,,] M) Sample(int side = 5, int res = 4, int layers = 3)
    {
        var h = new float[side, side];
        var m = new float[res, res, layers];
        for (int i = 0; i < side; i++)
            for (int j = 0; j < side; j++)
                h[i, j] = i * 0.1f - j * 0.01f;
        for (int i = 0; i < res; i++)
            for (int j = 0; j < res; j++)
                for (int k = 0; k < layers; k++)
                    m[i, j, k] = (i + j + k) / 10f;
        return (h, m);
    }

    [Fact]
    public void Aller_retour_exact()
    {
        (float[,] h, float[,,] m) = Sample();
        byte[] data = GroundFile.Write("guid|vallons|1", h, m);
        Assert.True(GroundFile.TryRead(data, "guid|vallons|1", out float[,]? h2, out float[,,]? m2));
        Assert.Equal(h, h2);
        Assert.Equal(m, m2);
        Assert.Equal(data, GroundFile.Write("guid|vallons|1", h2, m2));
    }

    [Fact]
    public void Ecriture_dans_un_flux_identique()
    {
        (float[,] h, float[,,] m) = Sample();
        using var stream = new MemoryStream();
        GroundFile.Write(stream, "k", h, m);
        Assert.Equal(GroundFile.Write("k", h, m), stream.ToArray());
        using var refused = new MemoryStream();
        Assert.Throws<ArgumentException>(() => GroundFile.Write(refused, "k", new float[1, 1], m));
        Assert.Equal(0, refused.Length);
        Assert.Throws<ArgumentNullException>(() => GroundFile.Write(null!, "k", h, m));
    }

    [Fact]
    public void Autre_cle_refusee()
    {
        (float[,] h, float[,,] m) = Sample();
        byte[] data = GroundFile.Write("guid-a|vallons", h, m);
        Assert.False(GroundFile.TryRead(data, "guid-b|vallons", out float[,]? h2, out float[,,]? m2));
        Assert.Null(h2);
        Assert.Null(m2);
    }

    [Fact]
    public void Fichier_tronque_ou_allonge_refuse()
    {
        (float[,] h, float[,,] m) = Sample();
        byte[] data = GroundFile.Write("k", h, m);
        for (int cut = 0; cut < data.Length; cut += 7)
            Assert.False(GroundFile.TryRead(data.Take(cut).ToArray(), "k", out _, out _));
        Assert.False(GroundFile.TryRead(data.Concat(new byte[] { 0 }).ToArray(), "k", out _, out _));
        Assert.False(GroundFile.TryRead(null!, "k", out _, out _));
        Assert.False(GroundFile.TryRead(data, "", out _, out _));
    }

    [Fact]
    public void Nombre_non_fini_refuse()
    {
        (float[,] h, float[,,] m) = Sample();
        h[2, 3] = float.NaN;
        byte[] data = GroundFile.Write("k", h, m);
        Assert.False(GroundFile.TryRead(data, "k", out _, out _));
    }

    [Fact]
    public void Dimensions_hors_bornes()
    {
        Assert.Throws<ArgumentException>(() => GroundFile.Write("k", new float[1, 5], new float[2, 2, 1]));
        Assert.Throws<ArgumentException>(() => GroundFile.Write("k", new float[3, 3], new float[2, 2, GroundFile.MaxLayers + 1]));
        Assert.Throws<ArgumentException>(() => GroundFile.Write("", new float[3, 3], new float[2, 2, 1]));
        // En-tête qui annonce une grille démesurée : refusé sans rien allouer.
        (float[,] h, float[,,] m) = Sample();
        byte[] data = GroundFile.Write("k", h, m);
        int at = data.Length - (5 * 5 + 4 * 4 * 3) * 4 - 5 * 4;   // première dimension
        BitConverter.GetBytes(GroundFile.MaxSide + 1).CopyTo(data, at);
        Assert.False(GroundFile.TryRead(data, "k", out _, out _));
    }

    [Fact]
    public void Nom_de_fichier_stable_et_distinct()
    {
        Assert.Equal(GroundFile.FileName("a|b"), GroundFile.FileName("a|b"));
        Assert.NotEqual(GroundFile.FileName("a|b"), GroundFile.FileName("a|c"));
        Assert.Matches("^sol-[0-9a-f]{16}\\.bin$", GroundFile.FileName("é|ü"));
        Assert.Throws<ArgumentException>(() => GroundFile.FileName(""));
    }
}
