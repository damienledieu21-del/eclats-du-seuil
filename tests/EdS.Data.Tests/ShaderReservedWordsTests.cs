using System.Text.RegularExpressions;
using Xunit;

namespace EdS.Data.Tests;

/// <summary>
/// La CI ne compile pas les shaders : une variable au nom réservé par HLSL (« pass » dans Berge.shader, vu dans Unity le 23 décembre 2026) ne se
/// voyait qu'à la reconstruction du jeu. Ce test refuse ces noms dans nos shaders.
/// </summary>
[Trait("Category", "Runtime")]
public sealed class ShaderReservedWordsTests
{
    /// <summary>Mots réservés de HLSL qu'on pourrait prendre pour un nom de variable (comparés sans la casse : « Pass », « Texture »…).</summary>
    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "asm", "asm_fragment", "pass", "technique", "technique10", "technique11", "point", "line", "lineadj", "triangle", "triangleadj", "sample",
        "matrix", "vector", "string", "texture", "sampler", "shared", "stateblock", "namespace", "interface", "export", "compile", "discard",
        "volatile", "extern", "uniform", "pixelshader", "vertexshader", "register", "packoffset", "centroid", "precise", "linear",
        "nointerpolation", "noperspective", "groupshared", "cbuffer", "tbuffer", "typedef",
    };

    private static readonly Regex Declared = new(@"\b(?:half|float|int|uint|bool|real|fixed|min16float)(?:[1-4](?:x[1-4])?)?\s+(\w+)\s*[=;,)\[(]");

    private static IEnumerable<string> ReservedNames(string source) =>
        Declared.Matches(Regex.Replace(Regex.Replace(source, @"/\*.*?\*/", "", RegexOptions.Singleline), "//[^\n]*", ""))
            .Select(m => m.Groups[1].Value).Where(Reserved.Contains);

    [Fact]
    public void Aucun_shader_ne_nomme_une_variable_d_un_mot_reserve()
    {
        string root = Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS");
        string[] files = Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Where(f => Path.GetExtension(f) is ".shader" or ".hlsl" or ".cginc" or ".compute").ToArray();
        Assert.True(files.Length >= 10, $"{files.Length} shaders trouvés");
        Assert.Empty(files.SelectMany(f => ReservedNames(File.ReadAllText(f)).Select(n => Path.GetFileName(f) + " : " + n)));
    }

    [Theory]
    [InlineData("half pass = _Snow.x * 2;", "pass")]
    [InlineData("float3 line; // ok", "line")]
    [InlineData("half4 F(float2 point) { return 0; }", "point")]
    public void Un_nom_reserve_est_trouve(string source, string name) => Assert.Equal(new[] { name }, ReservedNames(source));

    [Fact]
    public void Un_nom_libre_ou_un_commentaire_passe() =>
        Assert.Empty(ReservedNames("half neigeDuCol = 1; // half pass = 1;\n/* float line; */ float2 points; half4 passe;"));
}
