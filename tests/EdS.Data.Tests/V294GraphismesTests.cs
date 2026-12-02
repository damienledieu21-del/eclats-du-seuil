using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using EdS.Runtime;
using Xunit;

namespace EdS.Data.Tests;

/// <summary>
/// V2.94 (essai joué du 2 décembre 2026, défaut 18 : modèles Sketchfab tout blancs) : lecture des images intégrées d'un FBX binaire
/// (<see cref="FbxEmbeddedMedia"/>), sur des fichiers fabriqués ici (versions 7.4 et 7.5), et refus propre des fichiers mal formés.
/// </summary>
[Trait("Category", "Runtime")]
public sealed class V294GraphismesTests
{
    private static readonly byte[] Png = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4 };
    private static readonly byte[] Jpeg = { 0xFF, 0xD8, 0xFF, 0xE0, 5, 6, 7 };

    /// <summary>Nœud FBX à écrire : nom, propriétés (long, short, bool, int, float, string, byte[], double[] ou Packed pour un tableau), enfants.</summary>
    private sealed record N(string Name, object[] Props, params N[] Children);

    /// <summary>Tableau compressé (encodage 1) : octets quelconques, jamais décompressés par le lecteur.</summary>
    private sealed record Packed(int Count, byte[] Bytes);

    private static byte[] Fbx(int version, params N[] top)
    {
        var s = new MemoryStream();
        var w = new BinaryWriter(s);
        w.Write(Encoding.ASCII.GetBytes("Kaydara FBX Binary  \0"));
        w.Write((byte)0x1A);
        w.Write((byte)0x00);
        w.Write(version);
        bool wide = version >= 7500;
        foreach (N n in top) Write(w, n, wide);
        w.Write(new byte[wide ? 25 : 13]);   // fin de la liste
        w.Write(new byte[16]);   // pied (ignoré)
        return s.ToArray();
    }

    private static void Write(BinaryWriter w, N n, bool wide)
    {
        long start = w.BaseStream.Position;
        w.Write(new byte[wide ? 24 : 12]);   // en-tête complété ensuite
        w.Write((byte)n.Name.Length);
        w.Write(Encoding.ASCII.GetBytes(n.Name));
        long propsStart = w.BaseStream.Position;
        foreach (object p in n.Props)
        {
            switch (p)
            {
                case long l: w.Write((byte)'L'); w.Write(l); break;
                case short y: w.Write((byte)'Y'); w.Write(y); break;
                case bool c: w.Write((byte)'C'); w.Write((byte)(c ? 1 : 0)); break;
                case int i: w.Write((byte)'I'); w.Write(i); break;
                case float f: w.Write((byte)'F'); w.Write(f); break;
                case Packed packed: w.Write((byte)'i'); w.Write((uint)packed.Count); w.Write(1u); w.Write((uint)packed.Bytes.Length); w.Write(packed.Bytes); break;
                case string str: { byte[] b = Encoding.UTF8.GetBytes(str); w.Write((byte)'S'); w.Write((uint)b.Length); w.Write(b); break; }
                case byte[] raw: w.Write((byte)'R'); w.Write((uint)raw.Length); w.Write(raw); break;
                case double[] array:
                    w.Write((byte)'d'); w.Write((uint)array.Length); w.Write(0u); w.Write((uint)(array.Length * 8));
                    foreach (double d in array) w.Write(d);
                    break;
                default: throw new ArgumentException("type");
            }
        }
        long propsLength = w.BaseStream.Position - propsStart;
        foreach (N c in n.Children) Write(w, c, wide);
        if (n.Children.Length > 0) w.Write(new byte[wide ? 25 : 13]);
        long end = w.BaseStream.Position;
        w.BaseStream.Position = start;
        if (wide) { w.Write((ulong)end); w.Write((ulong)n.Props.Length); w.Write((ulong)propsLength); }
        else { w.Write((uint)end); w.Write((uint)n.Props.Length); w.Write((uint)propsLength); }
        w.BaseStream.Position = end;
    }

    /// <summary>Un modèle converti comme ceux de Sketchfab : un matériau, sa couleur (PNG) et son relief (JPEG), images « Image_n » sans extension.</summary>
    private static byte[] Converted(int version) => Fbx(version,
        new N("FBXHeaderExtension", new object[0], new N("FBXVersion", new object[] { 7400L })),
        new N("Objects", new object[0],
            new N("Geometry", new object[] { 9L, "corps\0\u0001Geometry", "Mesh" }, new N("Vertices", new object[] { new double[] { 0, 1, 2 } })),
            new N("Material", new object[] { 1L, "material\0\u0001Material", "" }),
            new N("Texture", new object[] { 2L, "base_color_texture\0\u0001Texture", "" }, new N("RelativeFilename", new object[] { "Vache.fbm/Image_0" })),
            new N("Texture", new object[] { 3L, "normalmap_texture\0\u0001Texture", "" }, new N("RelativeFilename", new object[] { "Vache.fbm/Image_2" })),
            new N("Video", new object[] { 4L, "Image_0\0\u0001Video", "Clip" },
                new N("RelativeFilename", new object[] { "Vache.fbm/Image_0" }), new N("Content", new object[] { Png })),
            new N("Video", new object[] { 5L, "Image_2\0\u0001Video", "Clip" },
                new N("RelativeFilename", new object[] { "Vache.fbm/Image_2" }), new N("Content", new object[] { Jpeg }))),
        new N("Connections", new object[0],
            new N("C", new object[] { "OO", 4L, 2L }),
            new N("C", new object[] { "OO", 5L, 3L }),
            new N("C", new object[] { "OP", 2L, 1L, "DiffuseColor" }),
            new N("C", new object[] { "OP", 3L, 1L, "NormalMap" })));

    [Theory]
    [InlineData(7400)]
    [InlineData(7500)]
    public void Les_images_integrees_sont_lues_avec_leur_materiau_leur_role_et_leur_format(int version)
    {
        IReadOnlyList<FbxEmbeddedImage> images = FbxEmbeddedMedia.Read(Converted(version));
        Assert.Equal(2, images.Count);
        FbxEmbeddedImage color = images.Single(i => i.IsBase), relief = images.Single(i => i.IsNormal);
        Assert.Equal("material", color.Material);
        Assert.Equal("DiffuseColor", color.Slot);
        Assert.Equal(".png", color.Extension);
        Assert.Equal(Png, color.Content);
        Assert.Equal("Vache.fbm/Image_0", color.File);
        Assert.True(color.UnreadableByUnity);
        Assert.Equal("NormalMap", relief.Slot);
        Assert.Equal(".jpg", relief.Extension);
        Assert.Equal(Jpeg, relief.Content);
    }

    [Theory]
    [InlineData("Vache.fbm/Image_0", true)]
    [InlineData("Image_3", true)]
    [InlineData("textures\\pelage.PNG", false)]
    [InlineData("pelage.jpeg", false)]
    [InlineData("dossier.v2/Image_1", true)]
    public void Unity_ne_lit_pas_une_image_sans_extension(string file, bool unreadable) =>
        Assert.Equal(unreadable, new FbxEmbeddedImage("m", "DiffuseColor", file, Png, ".png").UnreadableByUnity);

    [Fact]
    public void Le_format_vient_des_octets()
    {
        Assert.Equal(".png", FbxEmbeddedMedia.ExtensionOf(Png));
        Assert.Equal(".jpg", FbxEmbeddedMedia.ExtensionOf(Jpeg));
        Assert.Null(FbxEmbeddedMedia.ExtensionOf(new byte[] { 0x42, 0x4D, 0, 0 }));
        Assert.Null(FbxEmbeddedMedia.ExtensionOf(new byte[0]));
        Assert.Equal("material", FbxEmbeddedMedia.CleanName("material\0\u0001Material"));
        Assert.Equal("sans_classe", FbxEmbeddedMedia.CleanName("sans_classe"));
    }

    [Fact]
    public void Un_fichier_tronque_ne_leve_jamais_d_exception_et_un_fichier_illisible_donne_une_liste_vide()
    {
        byte[] good = Converted(7400);
        for (int cut = 0; cut < good.Length; cut += 7)
            Assert.NotNull(FbxEmbeddedMedia.Read(good.Take(cut).ToArray()));   // jamais d'exception (une coupure après les liaisons lit tout)
        Assert.Empty(FbxEmbeddedMedia.Read(good.Take(good.Length / 2).ToArray()));   // coupé dans les objets : rien
        Assert.Empty(FbxEmbeddedMedia.Read(Encoding.ASCII.GetBytes("; FBX 7.4.0 project file (texte)")));
        Assert.Empty(FbxEmbeddedMedia.Read(new byte[0]));
        Assert.Empty(FbxEmbeddedMedia.Read(null!));
        byte[] broken = (byte[])good.Clone();
        broken[27] = 0xFF; broken[28] = 0xFF; broken[29] = 0xFF; broken[30] = 0x7F;   // fin du premier nœud hors du fichier
        Assert.Empty(FbxEmbeddedMedia.Read(broken));
    }

    [Fact]
    public void Une_texture_sans_video_ou_sans_octets_est_ignoree()
    {
        byte[] fbx = Fbx(7400,
            new N("Objects", new object[0],
                new N("Material", new object[] { 1L, "m\0\u0001Material", "" }),
                new N("Texture", new object[] { 2L, "t\0\u0001Texture", "" }),
                new N("Texture", new object[] { 3L, "u\0\u0001Texture", "" }),
                new N("Video", new object[] { 4L, "v\0\u0001Video", "Clip" }, new N("Content", new object[] { new byte[0] }))),
            new N("Connections", new object[0],
                new N("C", new object[] { "OO", 4L, 3L }),
                new N("C", new object[] { "OP", 2L, 1L, "DiffuseColor" }),
                new N("C", new object[] { "OP", 3L, 1L, "DiffuseColor" })));
        Assert.Empty(FbxEmbeddedMedia.Read(fbx));
    }

    [Fact]
    public void La_brume_d_une_cicatrice_ne_s_inverse_plus()
    {
        // Distance de vue d'un PC modeste (900 m) : début reculé à 35 %, fin à 900 m (V2.27).
        (double start, double end) clear = FogRules.Range(315, 900, 1, 1, 1, 0);
        Assert.Equal((315.0, 900.0), clear);   // par temps clair, rien ne change
        (double start, double end) scar = FogRules.Range(315, 900, 1, 1, 1, 1);
        Assert.Equal(270, scar.end, 6);   // cicatrice : fin à 30 %, comme avant
        Assert.True(scar.start < scar.end);   // avant la V2.94 : début 315 m, après la fin (écran tout gris)
        Assert.Equal(270 * FogRules.StartShareOfEnd, scar.start, 6);
        (double start, double end) mist = FogRules.Range(315, 900, 1, 0.2, 0.5, 0.5);
        Assert.True(mist.start < mist.end && mist.end >= FogRules.NearestEnd);
    }

    [Theory]
    [InlineData(0.0, 0.0, 1.0, 1.0, 1.0, 0.0)]
    [InlineData(500.0, 10.0, 1.0, 1.0, 1.0, 1.0)]
    [InlineData(30.0, 180.0, 2.0, 0.01, 0.01, 1.0)]
    [InlineData(-5.0, 180.0, 1.0, 1.0, 1.0, double.NaN)]
    [InlineData(30.0, double.NaN, 1.0, 1.0, 1.0, 0.0)]
    public void La_brume_garde_toujours_un_debut_avant_sa_fin(double start, double end, double ws, double we, double feast, double scar)
    {
        (double s, double e) = FogRules.Range(start, end, ws, we, feast, scar);
        Assert.True(s >= 0 && s < e && e >= FogRules.NearestEnd && !double.IsNaN(s) && !double.IsNaN(e));
    }

    [Theory]
    [InlineData(7400)]
    [InlineData(7500)]
    public void Les_autres_proprietes_et_les_tableaux_compresses_sont_sautes_et_une_video_peut_servir_deux_textures(int version)
    {
        byte[] fbx = Fbx(version,
            new N("Objects", new object[0],
                new N("Geometry", new object[] { 9L, "g\0\u0001Geometry", "Mesh", (short)3, true, 42, 1.5f },
                    new N("PolygonVertexIndex", new object[] { new Packed(3, new byte[] { 0x78, 0x9C, 1, 2, 3, 4, 5 }) }),
                    new N("Vide", new object[0])),
                new N("Material", new object[] { 1L, "corps\0\u0001Material", "" }),
                new N("Material", new object[] { 2L, "yeux\0\u0001Material", "" }),
                new N("Texture", new object[] { 3L, "t1\0\u0001Texture", "" }),
                new N("Texture", new object[] { 4L, "t2\0\u0001Texture", "" }),
                new N("Video", new object[] { 5L, "Image_0\0\u0001Video", "Clip" },
                    new N("RelativeFilename", new object[] { "m.fbm/Image_0" }), new N("Content", new object[] { Png }))),
            new N("Connections", new object[0],
                new N("C", new object[] { "OO", 5L, 3L }),
                new N("C", new object[] { "OO", 5L, 4L }),
                new N("C", new object[] { "OP", 3L, 1L, "DiffuseColor" }),
                new N("C", new object[] { "OP", 4L, 2L, "DiffuseColor" })));
        IReadOnlyList<FbxEmbeddedImage> images = FbxEmbeddedMedia.Read(fbx);
        Assert.Equal(new[] { "corps", "yeux" }, images.Select(i => i.Material).ToArray());
        Assert.All(images, i => Assert.Equal(Png, i.Content));
    }

    [Fact]
    public void L_essai_automatique_et_l_outil_d_extraction_sont_branches()
    {
        string script = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Editor", "EdsAutoTrial.cs"));
        Assert.Contains("\"materiaux.txt\"", script);
        Assert.Contains("words.Contains(\"remettre\")", script);
        string tool = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Editor", "EdsEmbeddedTextures.cs"));
        Assert.Contains("FbxEmbeddedMedia.Read", tool);
        Assert.Contains("AddRemap", tool);
    }
}
