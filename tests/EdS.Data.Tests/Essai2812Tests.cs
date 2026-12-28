using EdS.Data.Stalls;
using EdS.Runtime;
using Xunit;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>Essai en jeu du 28 décembre 2026 : la brume du jeu construit, la fumée, les étals (docs/ESSAI_JOUE_2026-12-28.md).</summary>
[Trait("Category", "Runtime")]
public sealed class Essai2812Tests
{
    private static string Script(string file, string folder) =>
        File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", folder, file)).Replace("\r\n", "\n");

    [Fact]
    public void La_construction_garde_chaque_mode_de_brume_du_jeu()
    {
        // Tout mode de brume posé par un script du jeu a sa variante gardée : un nouveau mode oublié ici disparaîtrait du jeu construit.
        string game = Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game");
        string[] used = Directory.EnumerateFiles(game, "*.cs").SelectMany(f => System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(f), @"fogMode = FogMode\.(\w+)")
            .Select(m => m.Groups[1].Value)).Distinct().OrderBy(m => m, StringComparer.Ordinal).ToArray();
        Assert.Equal(new[] { "Exponential", "Linear" }, used);
        Assert.Equal(new[] { "m_FogKeepLinear", "m_FogKeepExp" }, BuildFog.Modes.Where(m => m.Keep).Select(m => m.Property));
        Assert.Equal(new[] { "FOG_LINEAR", "FOG_EXP" }, BuildFog.Keywords);
        // Les passes regardées des shaders du jeu existent sous ce nom et ont la brume ; les autres (profondeur) ne sont pas comptées.
        foreach ((string own, string pass) in BuildFog.Watched.Where(w => w.Shader.StartsWith("EdS/", StringComparison.Ordinal)))
        {
            string[] passes = Script(own.Substring(4) + ".shader", "Game").Split("            Name \"").Skip(1).ToArray();
            Assert.Contains("#pragma multi_compile_fog", Assert.Single(passes, p => p.StartsWith(pass + "\"", StringComparison.Ordinal)), StringComparison.Ordinal);
            foreach (string other in passes.Select(p => p.Substring(0, p.IndexOf('"'))).Where(n => n != pass)) Assert.False(BuildFog.Carries(own, other), other);
        }
        Assert.True(BuildFog.Carries("Universal Render Pipeline/Lit", "ForwardLit"));
        Assert.False(BuildFog.Carries("Universal Render Pipeline/Lit", "ShadowCaster") || BuildFog.Carries("EdS/Crue", "Crue") || BuildFog.Carries(null, null));
        string fog = Script("EdsBuildFog.cs", "Editor");
        Assert.Contains("mode.intValue = BuildFog.Custom;", fog, StringComparison.Ordinal);
        Assert.Contains("BuildFog.Carries(shader.name, snippet.passName)", fog, StringComparison.Ordinal);
        string prepare = Script("EdsStyle.Construction.cs", "Editor");
        int at = prepare.IndexOf("EdsBuildFog.Prepare();", StringComparison.Ordinal);
        Assert.True(at > 0 && at < prepare.IndexOf("if (!AssetDatabase.IsValidFolder(Root))", StringComparison.Ordinal), "avant toute sortie anticipée");
        Assert.Contains("EdsBuildFog.Problem != null", Script("EdsPcBuild.cs", "Editor"), StringComparison.Ordinal);
    }

    [Fact]
    public void Une_brume_absente_de_la_construction_est_dite()
    {
        var kept = new Dictionary<string, ISet<string>>();
        Assert.Null(BuildFog.Problem(true));
        Assert.Contains("Fog Modes", BuildFog.Problem(false), StringComparison.Ordinal);
        Assert.Null(BuildFog.Lacking(kept));   // rien de recompilé : la construction d'avant est reprise
        kept["EdS/Neige"] = new HashSet<string> { "FOG_LINEAR", "FOG_EXP" };
        Assert.Null(BuildFog.Lacking(kept));
        kept["EdS/Herbe"] = new HashSet<string> { "FOG_LINEAR" };
        kept["Universal Render Pipeline/Lit"] = new HashSet<string>();
        string problem = BuildFog.Lacking(kept)!;
        Assert.Contains("EdS/Herbe (FOG_EXP)", problem, StringComparison.Ordinal);
        Assert.Contains("Universal Render Pipeline/Lit (FOG_LINEAR, FOG_EXP)", problem, StringComparison.Ordinal);
        Assert.DoesNotContain("Neige", problem, StringComparison.Ordinal);
        Assert.Throws<ArgumentNullException>(() => BuildFog.Lacking(null!));
    }

    [Fact]
    public void Les_matieres_allumees_en_jouant_ont_leur_modele()
    {
        string build = Script("EdsBuildShaders.cs", "Editor");
        foreach (string model in new[] { "Fondu.mat", "Lueur.mat", "Voile.mat" }) Assert.Contains("TemplateName + \"" + model + "\"", build, StringComparison.Ordinal);
    }

    [Fact]
    public void La_fumee_des_cheminees_est_celle_du_jeu()
    {
        string shops = Script("ShopsView.cs", "Game");
        Assert.Contains("chimney.Pack = Effects.Smoke(_root.transform, chimney.Top, chimney.Strength);", shops, StringComparison.Ordinal);
        Assert.DoesNotContain("StyleVfx.ForgeSmoke", shops, StringComparison.Ordinal);
        // Relecture indépendante de la PR #432 : four froid à l'arrivée, puis allumé : la fumée éteinte par SetActive doit repartir. (Unity ne tourne pas
        // ici : le test lit l'ordre des gestes, il ne voit pas la fumée.)
        int off = shops.IndexOf("c.Pack.SetActive(lit);", StringComparison.Ordinal), play = shops.IndexOf("smoke.Play();", StringComparison.Ordinal);
        Assert.True(off > 0 && play > off && play < shops.IndexOf("Smoke(c, lit, deltaTime);", StringComparison.Ordinal));
        string effects = Script("Effects.cs", "Game"), smoke = effects.Substring(effects.IndexOf("public static GameObject Smoke(", StringComparison.Ordinal));
        smoke = smoke.Substring(0, smoke.IndexOf("return go;", StringComparison.Ordinal));
        Assert.Contains("main.playOnAwake = true;", smoke, StringComparison.Ordinal);
        Assert.DoesNotContain("playOnAwake = false", smoke, StringComparison.Ordinal);
    }

    [Fact]
    public void Aucune_plante_dans_un_etal_ni_son_decor()
    {
        AdventureSession a = AdventureSession.Load(DataDirectory, Path.Combine(AppContext.BaseDirectory, "scenarios"),
            Path.Combine(Path.GetTempPath(), "eds_essai2812_" + Guid.NewGuid().ToString("N"), "sauvegarde.json"));
        StallGround ground = a.Map.Stalls;
        Assert.Equal(7, ground.Count);
        Assert.Equal(7, a.Map.Whole.Stalls.Count);
        foreach (ArtisanStall s in a.StallsBook!.Stalls)
        {
            foreach ((double x, double z) in new[] { (0.0, 0.0), (-1.46, 0.92), (1.46, 0.92), (-1.46, -0.92), (1.46, -0.92) })
            {
                (double wx, double wz) = StallClients.World(s, x, z);
                Assert.True(ground.Covers(wx, wz, 0.001), $"{s.Id} : ({x}, {z})");
            }
            foreach (StallPiece p in StallLooks.Props(s.Profession, false).Where(p => p.Y == 0))
            {
                (double wx, double wz) = StallClients.World(s, p.X, p.Z);
                Assert.True(ground.Covers(wx, wz, 0), $"{s.Id} : {p.Shape}");
            }
            // À côté du décor, hors de la marge : les plantes reviennent (le seul étal, sans ses voisins).
            var alone = new StallGround(new[] { s });
            (double fx, double fz) = StallClients.World(s, 0, 4);
            Assert.False(alone.Covers(fx, fz, StallGround.PlantMargin));
            (double nx, double nz) = StallClients.World(s, 0, 2);
            Assert.True(alone.Covers(nx, nz, StallGround.PlantMargin) && !alone.Covers(nx, nz, 0));
        }
        Assert.False(StallGround.None.Covers(0, 0, 100));
        Assert.Throws<ArgumentNullException>(() => new StallGround(null!));
        string space = Script("SpaceView.cs", "Game");
        Assert.Equal(2, space.Split("|| OnStall(x, z) ||").Length - 1);   // les deux semis
    }
}
