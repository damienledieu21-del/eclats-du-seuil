namespace EdS.Data.Tests;

/// <summary>
/// Sous-lot V2.62 (essai automatique du 29 novembre 2026 : Unity réserve 2,5 Go sur le PC de 4 Go de Damien) : les textures dont la
/// préparation lit les pixels (peaux des corps, couleur et transparence réunies) redeviennent non lisibles une fois lues, pour ne plus garder
/// une copie de leurs pixels en mémoire vive ; une texture déjà faite d'après des sources inchangées n'est pas relue.
/// </summary>
public class V262TexturesTests
{
    private static string Editor(string name) => File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Editor", name));

    [Fact]
    public void Peaux_lues_puis_non_lisibles()
    {
        string humans = Editor("EdsHumans.cs");
        Assert.Contains("Texture2D skin = null;", humans);   // lisible seulement s'il faut peindre une tenue
        Assert.True(humans.IndexOf("Readable(skinPath);", StringComparison.Ordinal) > humans.IndexOf("if (skin == null)", StringComparison.Ordinal));
        Assert.Contains("Unreadable(skinPath);", humans);
        Assert.Contains("foreach (string path in new[] { packDark, light, dark }) Unreadable(path);", humans);
        Assert.Contains("if (EdsTextureFreshness.UpToDate(png, packDark, light, dark))", humans);
        Assert.Contains("importer.isReadable = false;", humans);
    }

    [Fact]
    public void Couleur_et_transparence_lues_puis_non_lisibles()
    {
        string style = Editor("EdsStyle.cs");
        int read = style.IndexOf("Color32[] rgb = color.GetPixels32(), a = alpha.GetPixels32();", StringComparison.Ordinal);
        Assert.True(read > 0);
        Assert.True(style.IndexOf("Unreadable(colorPath);", read, StringComparison.Ordinal) > read);
        Assert.Contains("if (EdsTextureFreshness.UpToDate(target, colorPath, alphaPath))", style);
        Assert.Contains("importer.isReadable = false;", style);
    }

    [Fact]
    public void Le_jeu_ne_lit_jamais_les_pixels_de_ces_textures()
    {
        // Rendre ces textures non lisibles n'est sûr que si aucun script du jeu ne lit de pixels de texture importée.
        foreach (string file in Directory.GetFiles(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game"), "*.cs"))
        {
            string code = File.ReadAllText(file);
            Assert.DoesNotContain("GetPixels32(", code);
            Assert.DoesNotContain("GetPixel(", code);
            Assert.DoesNotContain("GetRawTextureData", code);
        }
    }
}
