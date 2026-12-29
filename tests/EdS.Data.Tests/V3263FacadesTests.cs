using System.Buffers.Binary;
using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;
using EdS.Domain.Space;
using EdS.Runtime;

namespace EdS.Data.Tests;

/// <summary>
/// V3.26.3 (« place vitrine », accord de Damien du 29 décembre 2026) : façades nettes de près et fenêtres du soir des bâtiments de l'atelier. Les images sont
/// relues telles qu'elles sont livrées ; l'effet à l'écran, lui, se juge dans Unity.
/// </summary>
[Trait("Category", "Runtime")]
public class V3263FacadesTests
{
    private static readonly string Root = Lot93UnityPackageTests.Root;
    private static readonly string Images = Path.Combine(Root, FacadeLooks.AssetFolder.Replace('/', Path.DirectorySeparatorChar).Insert(0, "unity" + Path.DirectorySeparatorChar));

    private static string Read(params string[] parts) => File.ReadAllText(Path.Combine(new[] { Root }.Concat(parts).ToArray()));
    private static string Script(string name, string folder = "Game") => Read("unity", "Assets", "EdS", folder, name);

    /// <summary>Lit un PNG de 8 bits par canal ; ligne 0 : le haut de l'image.</summary>
    internal static (int W, int H, int Channels, byte[] Pixels) Png(string file)
    {
        byte[] data = File.ReadAllBytes(file);
        int w = 0, h = 0, channels = 0;
        using var packed = new MemoryStream();
        for (int at = 8; at < data.Length;)
        {
            int length = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(at));
            string kind = System.Text.Encoding.ASCII.GetString(data, at + 4, 4);
            if (kind == "IHDR")
            {
                w = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(at + 8));
                h = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(at + 12));
                Assert.Equal(8, data[at + 16]);
                channels = data[at + 17] switch { 0 => 1, 6 => 4, _ => throw new InvalidDataException(file) };
            }
            else if (kind == "IDAT") packed.Write(data, at + 8, length);
            at += length + 12;
        }
        packed.Position = 0;
        using var raw = new MemoryStream();
        using (var z = new ZLibStream(packed, CompressionMode.Decompress)) z.CopyTo(raw);
        byte[] lines = raw.ToArray(), pixels = new byte[w * h * channels];
        int stride = w * channels;
        for (int y = 0; y < h; y++)
        {
            int filter = lines[y * (stride + 1)];
            for (int x = 0; x < stride; x++)
            {
                int a = x >= channels ? pixels[y * stride + x - channels] : 0, b = y > 0 ? pixels[(y - 1) * stride + x] : 0;
                int c = x >= channels && y > 0 ? pixels[(y - 1) * stride + x - channels] : 0, p = a + b - c;
                int guess = filter switch
                {
                    0 => 0,
                    1 => a,
                    2 => b,
                    3 => (a + b) / 2,
                    _ => Math.Abs(p - a) <= Math.Abs(p - b) && Math.Abs(p - a) <= Math.Abs(p - c) ? a : Math.Abs(p - b) <= Math.Abs(p - c) ? b : c,
                };
                pixels[y * stride + x] = (byte)(lines[y * (stride + 1) + 1 + x] + guess);
            }
        }
        return (w, h, channels, pixels);
    }

    // --- Images livrées -------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Chaque_batiment_a_ses_deux_images_et_le_detail_est_neutre()
    {
        string buildings = Path.Combine(Root, "unity", "Assets", "EdS", "Modeles", "Batiments");
        foreach (string model in FacadeLooks.Windows.Keys)
        {
            Assert.Single(Directory.GetFiles(buildings, model + ".fbx", SearchOption.AllDirectories));
            Assert.True(File.Exists(Path.Combine(Images, model + "_masque.png")), model);
            Assert.True(File.Exists(Path.Combine(Images, model + "_matieres.png")), model);
        }
        string[] files = Directory.GetFiles(Images, "*.png");
        Assert.Equal(2 * FacadeLooks.Windows.Count + 1, files.Length);
        Assert.True(files.Sum(f => new FileInfo(f).Length) < 9_000_000);
        foreach (string f in files) Assert.NotEqual(FacadeImage.None, FacadeLooks.KindOf(FacadeLooks.AssetFolder + "/" + Path.GetFileName(f)));
        // De loin, le détail ne change ni la clarté ni la teinte : chaque canal est au gris moyen.
        var (w, h, channels, pixels) = Png(Path.Combine(Images, "facade_detail.png"));
        Assert.Equal((512, 512, 4), (w, h, channels));
        for (int k = 0; k < 4; k++)
        {
            double mean = 0;
            for (int i = k; i < pixels.Length; i += 4) mean += pixels[i];
            Assert.InRange(mean / (w * h) / 255, 0.495, 0.505);
        }
    }

    [Fact]
    public void Les_rangs_ecrits_dans_les_images_sont_ceux_du_jeu()
    {
        var counted = JsonSerializer.Deserialize<Dictionary<string, int>>(Read("scripts", "atelier", "facades", "fenetres.json"))!;
        Assert.Equal(FacadeLooks.Windows.OrderBy(p => p.Key, StringComparer.Ordinal), counted.OrderBy(p => p.Key, StringComparer.Ordinal));
        foreach ((string model, int count) in FacadeLooks.Windows)
        {
            var (w, h, channels, pixels) = Png(Path.Combine(Images, model + "_matieres.png"));
            Assert.Equal((512, 1024, 1), (w, h, channels));
            int[] ranks = Enumerable.Range(0, count).Select(i => FacadeLooks.RankOf(model, i)).ToArray();
            Assert.Equal(count, ranks.Distinct().Count());   // jamais deux fenêtres qui s'éteignent ensemble
            var seen = pixels.Take(512 * 512).Distinct().Select(v => (int)v).ToHashSet();   // le haut de l'image
            seen.ExceptWith(new[] { 0 });                                                     // la lanterne du modèle, ou un bâtiment sans fenêtre
            Assert.True(seen.IsSubsetOf(ranks), model);
            Assert.True(seen.Count >= count * 0.8, model + " : " + seen.Count + " fenêtres lisibles sur " + count);
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => FacadeLooks.RankOf("maison8_vallons", 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => FacadeLooks.RankOf("inconnue", 0));
    }

    [Fact]
    public void Un_masque_a_des_vitres_la_ou_il_a_des_lueurs()
    {
        foreach ((string model, int count) in FacadeLooks.Windows)
        {
            var (w, h, _, pixels) = Png(Path.Combine(Images, model + "_masque.png"));
            Assert.Equal((1024, 1024), (w, h));
            int glass = 0, lit = 0, dark = 0, shop = 0;
            for (int i = 0; i < pixels.Length; i += 4)
            {
                if (pixels[i] > 2) lit++;
                if (pixels[i] > 128 && pixels[i + 1] <= 25) shop++;   // V3.26.4 : la marque de l'intérieur d'une vitrine (FacadeVitrine)
                if (pixels[i + 1] <= 160) continue;
                glass++;
                if (pixels[i] < 110) dark++;   // une vitre sans lueur ne s'allumerait jamais
            }
            Assert.Equal(count > 0, glass > 200);
            Assert.Equal(count > 0, lit > 200);
            Assert.Equal(model == "mercerie_vallons", shop > 0);
            Assert.True(dark <= glass * 0.02, model + " : " + dark + " px de vitre sans lueur");
        }
    }

    // --- Fenêtres de la nuit --------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Les_fenetres_s_eteignent_peu_a_peu()
    {
        Assert.InRange(FacadeLooks.LitShare(20 * 60 + 30), 0.7, 0.8);
        Assert.True(FacadeLooks.LitShare(23 * 60) < FacadeLooks.LitShare(21 * 60 + 30));
        Assert.InRange(FacadeLooks.LitShare(3 * 60 + 30), 0.05, 0.15);
        Assert.True(FacadeLooks.LitShare(6 * 60) > FacadeLooks.LitShare(4 * 60));
        for (double m = 21.5 * 60; m < 27 * 60; m += 5) Assert.True(FacadeLooks.LitShare(m + 5) <= FacadeLooks.LitShare(m) + 1e-9);   // jamais rallumées avant 3 h
        for (int m = 0; m < 1440; m++)
        {
            Assert.InRange(FacadeLooks.LitShare(m), 0, 1);
            Assert.True(Math.Abs(FacadeLooks.LitShare(m + 1) - FacadeLooks.LitShare(m)) < 0.01);   // sans à-coup, minuit compris
            Assert.True(FacadeLooks.LitShare(m, party: true) >= FacadeLooks.PartyShare);
        }
        Assert.Equal(FacadeLooks.LitShare(0), FacadeLooks.LitShare(1440), 9);
        Assert.Equal(FacadeLooks.LitShare(0), FacadeLooks.LitShare(double.NaN), 9);
    }

    [Fact]
    public void L_auberge_veille_et_personne_n_allume_le_jour()
    {
        Assert.True(FacadeLooks.FloorOf("auberge_vallons") > 0.8);
        Assert.Equal(0, FacadeLooks.FloorOf("maison8_vallons"));
        int inn = Enumerable.Range(0, 28).Count(i => FacadeLooks.RankOf("auberge_vallons", i) / 255.0 < FacadeLooks.FloorOf("auberge_vallons"));
        Assert.InRange(inn, 22, 26);
        Assert.Equal(0, DayCycle.Lamps(12 * 60));   // la lumière des fenêtres est celle des lanternes : nulle le jour
        Assert.Contains("FacadeLight.Show(Lit(WindowNight, StyleWorld.Lamps * StyleWorld.LanternForce));", Script("SpaceView.Night.cs"), StringComparison.Ordinal);
        Assert.Contains("FacadeLight.Party = scene != null;", Script("WeddingView.cs"), StringComparison.Ordinal);
    }

    // --- Détail et réglage --------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Aucun_detail_sur_telephone_et_un_flou_a_la_mesure_des_textures()
    {
        Assert.Equal(0, FacadeLooks.Detail(DeviceTier.Phone));
        Assert.Equal(1, FacadeLooks.Detail(DeviceTier.Modest));
        Assert.Equal(4, FacadeLooks.Blur(2) / FacadeLooks.Blur(0), 9);
        Assert.Equal(FacadeLooks.Blur(0), FacadeLooks.Blur(-1), 9);
        Assert.True(FacadeLooks.Blur(2) < 8.0 / 2048);   // au plus la portée des distances signées
    }

    [Fact]
    public void Reglage_en_direct_borne_et_reversible()
    {
        var s = new FacadeSettings();
        Assert.True(s.Set("detail", 0.5));
        Assert.Equal(0.5, s.Of(0, 1));
        Assert.True(s.Set("nettete", 9));
        Assert.Equal(1, s.Of(1, 0.3));
        Assert.False(s.Set("detail", double.NaN));
        Assert.False(s.Set("inconnu", 1));
        Assert.False(s.Set(null, 1));
        Assert.True(s.Reset("detail"));
        Assert.Equal(1, s.Of(0, 1));
        s.Clear();
        Assert.Equal(0.3, s.Of(1, 0.3));
        Assert.Equal(6, FacadeSettings.Names.Count);
        Assert.Contains("Application.isEditor ? Values : null", Script("FacadeLight.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void Sorte_d_image_d_apres_son_chemin()
    {
        Assert.Equal(FacadeImage.Mask, FacadeLooks.KindOf("Assets\\EdS\\Modeles\\Resources\\Facades\\tour_vallons_masque.png"));
        Assert.Equal(FacadeImage.Matter, FacadeLooks.KindOf(FacadeLooks.AssetFolder + "/tour_vallons_matieres.png"));
        Assert.Equal(FacadeImage.Detail, FacadeLooks.KindOf(FacadeLooks.AssetFolder + "/facade_detail.png"));
        Assert.Equal(FacadeImage.None, FacadeLooks.KindOf("Assets/EdS/Modeles/Batiments/tour/tour_vallons_couleur.jpg"));
        Assert.Equal(FacadeImage.None, FacadeLooks.KindOf(null));
        Assert.True(FacadeLooks.Has("auberge_vallons"));
        foreach (string other in new[] { "carriere_bloc1_m1", "puits_vallons", "etal_legumes_vallons", "moulin_roue", "palissade_camp1" }) Assert.False(FacadeLooks.Has(other));
    }

    // --- Shader et branchement --------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Le_shader_garde_peu_de_variantes_et_les_quatre_passes()
    {
        string shader = Script("Facade.shader");
        foreach (string pass in new[] { "UniversalForward", "ShadowCaster", "DepthOnly", "DepthNormals" }) Assert.Contains("\"LightMode\" = \"" + pass + "\"", shader, StringComparison.Ordinal);
        int written = 1;
        string forward = shader[shader.IndexOf("Name \"Forward\"", StringComparison.Ordinal)..shader.IndexOf("Name \"ShadowCaster\"", StringComparison.Ordinal)];
        foreach (Match m in Regex.Matches(forward, @"#pragma multi_compile(_fragment)? (_ .*)")) written *= m.Groups[2].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
        Assert.Equal(3 * 2 * 2 * 2 * 2, written);   // ombres, douceur, lanternes, grappes, occlusion ; brouillard et instances à part
        Assert.DoesNotContain("shader_feature", shader, StringComparison.Ordinal);
        Assert.DoesNotContain("LIGHTMAP", shader, StringComparison.Ordinal);
        // Un seul bloc de propriétés pour toutes les passes (SRP Batcher).
        Assert.Single(Regex.Matches(shader, "CBUFFER_START"));
        // Le fondu d'un bâtiment qui cache le héros : les propriétés que SpaceView.Transparent règle.
        foreach (string property in new[] { "_Surface", "_Blend", "_SrcBlend", "_DstBlend", "_SrcBlendAlpha", "_DstBlendAlpha", "_ZWrite", "_BaseColor", "_BaseMap" })
            Assert.Contains(" " + property + " (\"", shader, StringComparison.Ordinal);
        Assert.DoesNotContain("_Fade ", shader, StringComparison.Ordinal);   // il passerait pour un feuillage
        // Essai du 29 décembre 2026 : tiré de la position dans le monde (plus de 1 100 m), le détail grésillait.
        Assert.Contains("output.lieu = mul((float3x3)UNITY_MATRIX_M, input.positionOS.xyz);", shader, StringComparison.Ordinal);
        Assert.Contains("float3 lieu = input.lieu;", shader, StringComparison.Ordinal);
        // La neige reste la couche à part.
        Assert.DoesNotContain("_EdsSnow", shader + Script("Facade.hlsl"), StringComparison.Ordinal);
        Assert.Equal(WinterLook.Verdict.Accepted, WinterLook.Judge("auberge", true, false, new[] { ("EdS/Facade", 2000) }));
    }

    [Fact]
    public void Branche_dans_le_jeu_et_emporte_dans_la_construction()
    {
        string view = Script("SpaceView.cs"), look = Script("SpaceView.Facades.cs"), build = Script("EdsBuildShaders.cs", "Editor");
        Assert.Equal(2, Regex.Matches(view, Regex.Escape("FacadeLook(model, own.Model.name);")).Count);
        Assert.Contains("Resources.Load<Material>(FacadeMaterialName)", look, StringComparison.Ordinal);
        Assert.Contains("FacadeMaterialName = \"EdsFacade\"", look, StringComparison.Ordinal);
        Assert.Contains("FacadeName = \"EdsFacade\"", build, StringComparison.Ordinal);
        Assert.Contains("(FacadeName, facade)", build, StringComparison.Ordinal);
        Assert.Contains("!image.isDataSRGB", look, StringComparison.Ordinal);
        Assert.Contains("EdsFacadeTextures.Sort();", Script("EdsStyle.Construction.cs", "Editor"), StringComparison.Ordinal);
        Assert.DoesNotContain(": AssetPostprocessor", Script("EdsFacadeTextures.cs", "Editor"), StringComparison.Ordinal);
        // Les images arrivent après les scripts : on attend la fin de l'import, et on revérifie avant le mode Jeu.
        Assert.Contains("EditorApplication.update += WhenReady;", Script("EdsFacadeTextures.cs", "Editor"), StringComparison.Ordinal);
        Assert.Contains("PlayModeStateChange.ExitingEditMode", Script("EdsFacadeTextures.cs", "Editor"), StringComparison.Ordinal);
    }

    [Fact]
    public void L_apercu_hors_de_Unity_calcule_comme_le_shader()
    {
        string hlsl = Script("Facade.hlsl"), preview = Read("scripts", "atelier", "facades", "apercu.py");
        string[] forces = Regex.Matches(hlsl, @"forces = half2\(([0-9.]+)h, ([0-9.]+)h\)").Select(m => m.Groups[1].Value + ", " + m.Groups[2].Value).Where(f => f != "0.0, 0.0").ToArray();
        Assert.Equal(6, forces.Length);
        foreach (string force in forces) Assert.Contains("(" + force + "))", preview, StringComparison.Ordinal);
        Assert.Contains("FACADE_ECHELLE 0.0078125", hlsl, StringComparison.Ordinal);
        Assert.Contains("ECHELLE = 0.0078125", preview, StringComparison.Ordinal);
        Assert.Contains("PORTEE = 8.0 ", Read("scripts", "atelier", "facades", "masques.py"), StringComparison.Ordinal);
    }
}
