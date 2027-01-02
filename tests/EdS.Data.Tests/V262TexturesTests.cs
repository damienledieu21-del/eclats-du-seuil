using EdS.Runtime;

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
        Assert.Contains("if (EdsTextureFreshness.UpToDate(png, LightSkinRecipe, packDark, light, dark))", humans);
        Assert.Contains("EdsTextureFreshness.Keep(png, LightSkinRecipe, packDark, light, dark);", humans);
        // Relecture indépendante : non lisibles après la lecture des pixels de la peau claire, largeur lue avant le réimport, et même en
        // renonçant (texture manquante, corps illisible).
        int read = humans.IndexOf("Color32[] pixels = src.GetPixels32();", StringComparison.Ordinal);
        Assert.True(read > 0);
        Assert.True(humans.IndexOf("int width = src.width, height = src.height;", read, StringComparison.Ordinal)
            < humans.IndexOf("foreach (string path in new[] { packDark, light, dark }) Unreadable(path);   // V2.62 : pixels lus", read, StringComparison.Ordinal));
        Assert.Contains("foreach (string path in new[] { packDark, light, dark }) Unreadable(path);   // V2.62 : même sans rien faire", humans);
        Assert.Contains("Unreadable(skinPath);   // V2.62 : même en renonçant", humans);
    }

    [Fact]
    public void Couleur_et_transparence_lues_puis_non_lisibles()
    {
        string style = Editor("EdsStyle.cs");
        int read = style.IndexOf("Color32[] rgb = color.GetPixels32(), a = alpha.GetPixels32();", StringComparison.Ordinal);
        Assert.True(read > 0);
        Assert.True(style.IndexOf("Unreadable(colorPath);", read, StringComparison.Ordinal) > read);
        Assert.True(style.IndexOf("int width = color.width, height = color.height;", read, StringComparison.Ordinal)
            < style.IndexOf("Unreadable(colorPath);", read, StringComparison.Ordinal));
        Assert.Contains("new Texture2D(width, height, TextureFormat.RGBA32, true)", style);
        Assert.Contains("if (EdsTextureFreshness.UpToDate(target, WithAlphaRecipe, colorPath, alphaPath))", style);
        Assert.Contains("EdsTextureFreshness.Keep(target, WithAlphaRecipe, colorPath, alphaPath);", style);
    }

    [Fact]
    public void Le_jeu_ne_lit_jamais_les_pixels_de_ces_textures()
    {
        // Rendre ces textures non lisibles n'est sûr que si aucun script du jeu ne lit de pixels de texture importée.
        // Relecture indépendante : tous les dossiers du jeu, et toutes les façons de lire des pixels.
        foreach (string file in Directory.GetFiles(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS"), "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains(Path.DirectorySeparatorChar + "Editor" + Path.DirectorySeparatorChar, StringComparison.Ordinal)) continue;
            string code = File.ReadAllText(file);
            // V3.24.3 : le mode photo encode en PNG la capture de l'écran (texture faite à l'exécution par
            // ScreenCapture.CaptureScreenshotAsTexture, toujours lisible) et sa copie réduite pour l'album (texture neuve lue d'une texture de
            // rendu), jamais une texture importée : ces deux appels seuls sont permis, et seulement là.
            if (Path.GetFileName(file) == "PhotoMode.cs")
            {
                Assert.Contains("shot = ScreenCapture.CaptureScreenshotAsTexture();", code, StringComparison.Ordinal);
                Assert.Contains("Texture2D small = new Texture2D(w, h, TextureFormat.RGBA32, false);", code, StringComparison.Ordinal);
                Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(code, "EncodeToPNG").Count);
                Assert.Contains("shot.EncodeToPNG()", code, StringComparison.Ordinal);
                Assert.Contains("small.EncodeToPNG()", code, StringComparison.Ordinal);
                code = code.Replace("shot.EncodeToPNG()", "", StringComparison.Ordinal).Replace("small.EncodeToPNG()", "", StringComparison.Ordinal);
            }
            // V3.28.1, V3.28.2 : les tournées de photos (éditeur seulement) lisent la texture de rendu où la caméra vient de dessiner, dans une image neuve.
            if (Path.GetFileName(file) == "TourProbe.cs")
            {
                Assert.Contains("var image = new Texture2D(width, height, TextureFormat.RGB24, false);", code, StringComparison.Ordinal);
                foreach (string tour in new[] { "DungeonTour.cs", "CountryTour.cs" })
                    Assert.Contains("if (!Application.isEditor || !Application.isPlaying)", File.ReadAllText(Path.Combine(Path.GetDirectoryName(file)!, tour)), StringComparison.Ordinal);
                Assert.Single(System.Text.RegularExpressions.Regex.Matches(code, "EncodeToJPG"));
                Assert.Single(System.Text.RegularExpressions.Regex.Matches(code, "EncodeToPNG"));
                code = code.Replace("image.EncodeToPNG() : image.EncodeToJPG(90)", "", StringComparison.Ordinal);
            }
            // V3.26.2 : les photos de contrôle de la lumière (éditeur seulement) encodent de même la capture de l'écran : cet appel seul, et seulement là.
            if (Path.GetFileName(file) == "LightTour.cs")
            {
                Assert.Contains("shot = ScreenCapture.CaptureScreenshotAsTexture();", code, StringComparison.Ordinal);
                Assert.Single(System.Text.RegularExpressions.Regex.Matches(code, "EncodeToPNG"));
                code = code.Replace("shot.EncodeToPNG()", "", StringComparison.Ordinal);
            }
            // Correctifs du 21 décembre 2026 (V3.24.7) : la lune fendue cherche l'astre du panorama du ciel dans une réduction faite par la carte
            // graphique (texture neuve lue d'une texture de rendu), jamais dans la texture importée : cet appel seul, et seulement là.
            if (Path.GetFileName(file) == "StyleWorld.cs")
            {
                Assert.Contains("read = new Texture2D(w, h, TextureFormat.RGBAHalf, false, true);", code, StringComparison.Ordinal);
                Assert.Single(System.Text.RegularExpressions.Regex.Matches(code, "GetPixels"));
                code = code.Replace("read.GetPixels()", "", StringComparison.Ordinal);
            }
            foreach (string read in new[] { "GetPixels32(", "GetPixels(", "GetPixel(", "GetPixelData", "GetRawTextureData", "EncodeToPNG", "EncodeToJPG" })
                Assert.False(code.Contains(read, StringComparison.Ordinal), $"{Path.GetFileName(file)} lit des pixels ({read})");
        }
    }

    [Fact]
    public void Empreinte_d_une_texture_faite()
    {
        TextureStamp.Source[] sources = { new("Assets/a.png", 100, 10), new("Assets\\b.png", 200, 20) };
        string stamp = TextureStamp.Of("recette v1", sources);
        Assert.Equal("recette v1\nAssets/a.png|100|10\nAssets/b.png|200|20", stamp);
        Assert.True(TextureStamp.UpToDate(stamp.Replace("\n", "\r\n") + "\n", stamp));   // fins de ligne de Windows
        Assert.False(TextureStamp.UpToDate(null, stamp));                                   // aucune empreinte : à refaire
        Assert.False(TextureStamp.UpToDate(stamp, TextureStamp.Of("recette v2", sources)));   // recette changée
        Assert.False(TextureStamp.UpToDate(stamp, TextureStamp.Of("recette v1", new[] { sources[0], new TextureStamp.Source("Assets/b.png", 201, 20) })));   // taille
        Assert.False(TextureStamp.UpToDate(stamp, TextureStamp.Of("recette v1", new[] { sources[0], new TextureStamp.Source("Assets/b.png", 200, 5) })));    // date, même plus ancienne
        Assert.False(TextureStamp.UpToDate(stamp, TextureStamp.Of("recette v1", new[] { sources[1], sources[0] })));   // sources dans un autre ordre
        Assert.Throws<ArgumentException>(() => TextureStamp.Of("", sources));
    }

    [Fact]
    public void Contexte_d_import_change_l_empreinte()
    {
        var sources = new[] { new TextureStamp.Source("Assets/Style/peau.png", 100, 7) };
        string pc = TextureStamp.Of(TextureStamp.WithContext("peau v1", "StandaloneWindows64", new int?[] { 2048 }), sources);
        string pcAgain = TextureStamp.Of(TextureStamp.WithContext("peau v1", "StandaloneWindows64", new int?[] { 2048 }), sources);
        string android = TextureStamp.Of(TextureStamp.WithContext("peau v1", "Android", new int?[] { 1024 }), sources);
        string androidFull = TextureStamp.Of(TextureStamp.WithContext("peau v1", "Android", new int?[] { 2048 }), sources);
        string pcSmall = TextureStamp.Of(TextureStamp.WithContext("peau v1", "StandaloneWindows64", new int?[] { 1024 }), sources);
        string unknown = TextureStamp.Of(TextureStamp.WithContext("peau v1", "StandaloneWindows64", new int?[] { null }), sources);
        Assert.True(TextureStamp.UpToDate(pc, pcAgain));      // contexte inchangé : gardée
        Assert.False(TextureStamp.UpToDate(android, pc));     // texture faite pour Android, relancée pour le PC : refaite
        Assert.False(TextureStamp.UpToDate(androidFull, pc)); // la cible seule suffit
        Assert.False(TextureStamp.UpToDate(pcSmall, pc));     // la taille maximale seule suffit
        Assert.False(TextureStamp.UpToDate(unknown, pc));
        Assert.Throws<ArgumentException>(() => TextureStamp.WithContext("", "Android", new int?[] { 1024 }));
    }

    [Fact]
    public void L_editeur_complete_la_recette_du_contexte()
    {
        string code = Editor("EdsTextureFreshness.cs");
        Assert.Contains("TextureStamp.Of(Context(recipe, sources)", code);
        Assert.Contains("TextureStamp.WithContext(recipe, target.ToString()", code);
    }
}
