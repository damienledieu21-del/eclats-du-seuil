using System.Text.RegularExpressions;
using EdS.Runtime;

namespace EdS.Data.Tests;

/// <summary>
/// V3.26.5 (« place vitrine », accord de Damien du 29 décembre 2026) : le sol de la place du Bourg et l'herbe : images calculées, plan de la place tiré des
/// données du jeu, réglages, replis. L'aspect à l'écran, lui, se juge dans Unity.
/// </summary>
[Trait("Category", "Runtime")]
public class V3265SolTests
{
    private static string Script(string name, string folder = "Game") => File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", folder, name));

    // --- Images ---------------------------------------------------------------------------------------------------------------------------

    private static double Mean(byte[] pixels, int channel)
    {
        double sum = 0;
        for (int i = channel; i < pixels.Length; i += 4) sum += pixels[i];
        return sum / (pixels.Length / 4) / 255;
    }

    /// <summary>Écart moyen entre deux colonnes (ou deux rangs) voisines : <paramref name="at"/> et la suivante, en faisant le tour.</summary>
    private static double Step(byte[] pixels, int side, int channel, int at, bool rows)
    {
        double sum = 0;
        for (int k = 0; k < side; k++)
        {
            int a = rows ? at * side + k : k * side + at, b = rows ? (at + 1) % side * side + k : k * side + (at + 1) % side;
            sum += Math.Abs(pixels[a * 4 + channel] - pixels[b * 4 + channel]);
        }
        return sum / side;
    }

    [Fact]
    public void Les_images_du_sol_se_repetent_sans_couture_et_restent_neutres()
    {
        foreach ((string name, byte[] pixels, int side) in new[]
        {
            ("bruit", GroundImages.Noise(), GroundImages.NoiseSide), ("pavés", GroundImages.Cobbles(), GroundImages.CobbleSide), ("traces", GroundImages.Tracks(), GroundImages.TrackSide),
        })
        {
            Assert.Equal(side * side * 4, pixels.Length);
            for (int channel = 0; channel < 4; channel++)
                foreach (bool rows in new[] { false, true })
                {
                    double most = 0;
                    for (int at = 0; at < side - 1; at++) most = Math.Max(most, Step(pixels, side, channel, at, rows));
                    Assert.True(Step(pixels, side, channel, side - 1, rows) <= most * 1.05 + 0.5, $"{name} : couture du canal {channel}, rangs {rows}");
                }
        }
        byte[] noise = GroundImages.Noise();
        for (int channel = 0; channel < 4; channel++) Assert.InRange(Mean(noise, channel), 0.49, 0.51);
        // Les pentes se compensent : de loin, ni les pavés ni les traces ne penchent la lumière.
        foreach (byte[] pixels in new[] { GroundImages.Cobbles(), GroundImages.Tracks() })
            for (int channel = 0; channel < 2; channel++) Assert.InRange(Mean(pixels, channel), 0.498, 0.502);
        Assert.Equal(noise, GroundImages.Noise());   // les mêmes à chaque lancement
    }

    [Fact]
    public void Un_pave_garde_un_seul_numero_et_les_joints_sont_creux()
    {
        byte[] p = GroundImages.Cobbles();
        int side = GroundImages.CobbleSide, high = 0, low = 0;
        for (int i = 0; i < p.Length; i += 4)
        {
            if (p[i + 2] > 130) high++;
            else if (p[i + 2] < 40) low++;
        }
        Assert.InRange(high / (double)(side * side), 0.40, 0.80);
        Assert.InRange(low / (double)(side * side), 0.05, 0.35);
        // En haut des pavés, deux points voisins ont le même numéro : un pavé manque ou change de teinte en entier.
        int same = 0, other = 0;
        for (int i = 0; i + 4 < p.Length; i += 4)
            if (p[i + 2] > 130 && p[i + 6] > 130)
            {
                if (p[i + 3] == p[i + 7]) same++;
                else other++;
            }
        Assert.True(other < same / 2000.0, $"{other} changements pour {same}");
    }

    // --- Plan de la place -------------------------------------------------------------------------------------------------------------------

    private static readonly Lazy<AdventureMap> Vallons = new(() => AdventureSession.Load(Path.Combine(Lot93UnityPackageTests.Root, "data", "v0"),
        Path.Combine(Lot93UnityPackageTests.Root, "scenarios"), Path.Combine(Path.GetTempPath(), "eds_v3265_" + Guid.NewGuid().ToString("N"), "sauvegarde.json")).Map.Whole);

    private static readonly Lazy<GroundPlan> Plan = new(() => GroundPlan.For(Vallons.Value)!);

    [Fact]
    public void Le_plan_dit_le_bord_des_paves_les_passages_et_les_murs()
    {
        GroundPlan plan = Plan.Value;
        Assert.Equal(GroundPlan.Side * GroundPlan.Side * 4, plan.Pixels.Length);
        Assert.InRange(plan.Size / GroundPlan.Side, 0.1, 0.3);
        var paved = Vallons.Value.Roads.Where(r => r.Paved).ToList();
        for (double x = -1112; x < -1068; x += 1.7)
            for (double z = -46; z < -24; z += 1.3)
            {
                double inside = Math.Clamp(-TownRules.RoadAt(x, z, paved).Edge, -GroundPlan.Reach, GroundPlan.Reach);
                Assert.InRange((plan.At(x, z, 0) - 0.5) * 2 * GroundPlan.Reach, inside - 0.3, inside + 0.3);
            }
        // On passe au milieu de la place et dans la rue du marché ; pas dans le pré derrière l'auberge.
        Assert.True(plan.At(-1081, -35, 1) > 0.7);
        Assert.True(plan.At(-1070, -35, 1) > 0.4);
        Assert.True(plan.At(-1101, -10, 1) < 0.1);
        // Au pied nord de la chapelle (x de -1109 à -1101, z de -56 à -42) : contre un mur, à l'ombre à midi ; au pied sud de l'auberge, au soleil.
        Assert.True(plan.At(-1105, -41.8, 2) > 0.6);
        Assert.True(plan.At(-1105, -40.5, 3) > 0.6);
        Assert.True(plan.At(-1101, -30.5, 3) < 0.4);
        Assert.Equal(0, plan.At(-900, 200, 2));
    }

    [Fact]
    public void Les_touffes_et_cailloux_de_bord_sont_peu_nombreux_et_hors_des_murs_et_des_chemins()
    {
        GroundPlan plan = Plan.Value;
        Assert.InRange(plan.Spots.Count, 200, GroundPlan.MostSpots);
        Assert.InRange(plan.Spots.Count(s => s.Stones), 40, plan.Spots.Count / 2);
        var houses = Vallons.Value.Obstacles.Where(o => TownRules.WallHeight(TownRules.BuildingFor(o.Id)) > 0)
            .Select(o => (IReadOnlyList<(double X, double Z)>)o.Points.Select(p => (p.X.Raw / 10000.0, p.Z.Raw / 10000.0)).ToList()).ToList();
        foreach (GroundSpot s in plan.Spots)
        {
            Assert.True(plan.At(s.X, s.Z, 1) < 0.36);
            Assert.All(houses, h => Assert.True(StyleRules.InsideDistance(s.X, s.Z, h) <= 0));
            Assert.InRange(s.Scale, 0.2, 1.5);
        }
        Assert.Equal(1, GroundLooks.SpotStep(PerfRules.Scene(DeviceTier.Full).Grass));
        Assert.Equal(2, GroundLooks.SpotStep(PerfRules.Scene(DeviceTier.Modest).Grass));
        // Relecture : rien devant les portes, et le plan ne se refait pas quand l'heure déplace les PNJ.
        foreach (MapDoor d in Vallons.Value.Doors)
            Assert.DoesNotContain(Plan.Value.Spots, p => (p.X - d.X) * (p.X - d.X) + (p.Z - d.Z) * (p.Z - d.Z) < GroundPlan.DoorReach * GroundPlan.DoorReach);
        Assert.StartsWith(Vallons.Value.ReliefSignature, GroundPlan.KeyOf(Vallons.Value), StringComparison.Ordinal);
        Assert.Contains("GroundPlan.KeyOf(whole)", Script("GroundSkin.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void Sans_rue_pavee_pas_de_plan_et_le_meme_plan_a_chaque_fois()
    {
        var none = Array.Empty<IReadOnlyList<(double X, double Z)>>();
        var dirt = new StyleRoad("chemin", new[] { (0.0, 0.0), (20.0, 0.0) }, 4, false);
        Assert.Null(GroundPlan.Build(new[] { dirt }, none, none, Array.Empty<(double, double)>()));
        var paved = new StyleRoad("place", new[] { (0.0, 0.0), (20.0, 0.0) }, 10, true);
        GroundPlan a = GroundPlan.Build(new[] { paved, dirt }, none, none, new[] { (10.0, 20.0) })!, b = GroundPlan.Build(new[] { paved, dirt }, none, none, new[] { (10.0, 20.0) })!;
        Assert.Equal(a.Pixels, b.Pixels);
        Assert.Equal(a.Spots.Count, b.Spots.Count);
        Assert.True(a.At(10, 12, 1) > 0.15);   // on va de la place jusqu'au but, tout droit
        // Un but enfermé dans un mur, un mur sur la place : ni blocage ni erreur.
        var box = new[] { (IReadOnlyList<(double X, double Z)>)new[] { (-3.0, -3.0), (3.0, -3.0), (3.0, 3.0), (-3.0, 3.0) } };
        Assert.NotNull(GroundPlan.Build(new[] { paved }, box, box, new[] { (0.0, 0.0), (500.0, 0.0) }));
    }

    // --- Réglages, shaders, replis ------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Les_reglages_se_remplacent_par_leur_nom_dans_leurs_bornes()
    {
        var tuned = new GroundSettings();
        for (int i = 0; i < GroundSettings.Names.Count; i++)
        {
            Assert.Equal(0.25, tuned.Of(i, 0.25));
            Assert.True(tuned.Set(GroundSettings.Names[i], 99));
            Assert.InRange(tuned.Of(i, 0.25), 1, 3);
            Assert.True(tuned.Reset(GroundSettings.Names[i]));
            Assert.Equal(0.25, tuned.Of(i, 0.25));
        }
        Assert.False(tuned.Set("inconnu", 1));
        Assert.False(tuned.Set("bords", double.NaN));
        Assert.True(tuned.Set("bords", -4));
        Assert.Equal(0, tuned.Of(GroundSettings.Names.ToList().IndexOf("bords"), 1));
        tuned.Clear();
        Assert.Equal(1, tuned.Of(GroundSettings.Names.ToList().IndexOf("bords"), 1));
        string skin = Script("GroundSkin.cs");
        for (int i = 0; i < GroundSettings.Names.Count; i++) Assert.Contains("Of(tuned, " + i + ", ", skin, StringComparison.Ordinal);
    }

    [Fact]
    public void Le_shader_du_sol_suit_les_images_et_n_ajoute_aucun_mot_cle()
    {
        string calcul = Script("Sol.hlsl"), shader = Script("Sol.shader");
        double Define(string name) => double.Parse(Regex.Match(calcul, @"#define " + name + @" (\d+\.\d+)").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(GroundImages.CobbleMeters, Define("SOL_PAVES"));
        Assert.Equal(GroundImages.TrackMeters, Define("SOL_TRACES"));
        Assert.Equal(GroundImages.SlopeMost, Define("SOL_PENTE"));
        Assert.Equal(GroundPlan.Reach, Define("SOL_PORTEE"));
        Assert.StartsWith("Shader \"" + GroundLooks.ShaderName + "\"", shader.Substring(shader.IndexOf("Shader \"", StringComparison.Ordinal)), StringComparison.Ordinal);
        // Que des mots-clés d'URP, les mêmes que les façades, sans instances ; la neige, la pluie et le terrain lointain sont des valeurs.
        var known = new[] { "_", "_MAIN_LIGHT_SHADOWS", "_MAIN_LIGHT_SHADOWS_CASCADE", "_SHADOWS_SOFT", "_ADDITIONAL_LIGHTS", "_CLUSTER_LIGHT_LOOP", "_SCREEN_SPACE_OCCLUSION" };
        foreach (Match m in Regex.Matches(shader, @"#pragma multi_compile\w* ([^\r\n]*)")) Assert.All(m.Groups[1].Value.Split(' '), w => Assert.Contains(w, known));
        Assert.DoesNotContain("shader_feature", shader, StringComparison.Ordinal);
        Assert.DoesNotContain("multi_compile_instancing", shader, StringComparison.Ordinal);
        Assert.Contains("UnityPerMaterial", shader, StringComparison.Ordinal);
        // Leçon de la V3.26.3 : jamais de dérivée d'une position du monde, à plus de 1 100 m de l'origine.
        foreach (string text in new[] { shader, calcul }) Assert.DoesNotMatch(@"dd[xy]\((input\.)?(positionWS|monde)", text);
        // Lu tel quel par le rendu de contrôle : ni conversion à la C, ni fonction d'URP dans le calcul.
        Assert.DoesNotMatch(@"\((half|float)[234]?\)", calcul + Script("SolTeinte.hlsl"));
        Assert.DoesNotContain("Packages/", calcul + Script("SolTeinte.hlsl"), StringComparison.Ordinal);
    }

    [Fact]
    public void Le_sol_porte_sa_neige_et_la_construction_l_emporte()
    {
        Assert.Contains(GroundLooks.ShaderName, WinterLook.SkippedShaders);
        Assert.Contains(GroundLooks.ShaderName, EssaiManifest.GameShaders);
        Assert.True(BuildFog.Carries(GroundLooks.ShaderName, "Sol"));
        Assert.Contains("(SolName, sol)", Script("EdsBuildShaders.cs", "Editor"), StringComparison.Ordinal);
        Assert.Contains("if (GroundSkin.Ours(terrain.materialTemplate)) return;", Script("SnowCover.cs"), StringComparison.Ordinal);
        // La cause de la ligne droite du bord de la place : deux couches de neige à demi transparentes sur les pavés, une à côté. Là où la nappe reste
        // (téléphone, ancien sol), un point de l'image n'en reçoit plus qu'une.
        Assert.Matches(@"Stencil \{ Ref 2 ReadMask 2 WriteMask 2 Comp NotEqual Pass Replace \}", Script("Neige.shader"));
    }

    [Fact]
    public void Le_telephone_et_un_shader_absent_gardent_l_ancien_sol()
    {
        Assert.False(GroundLooks.Wanted(DeviceTier.Phone));
        Assert.True(GroundLooks.Wanted(DeviceTier.Modest));
        Assert.True(GroundLooks.Wanted(DeviceTier.Full));
        string world = Script("StyleWorld.cs"), view = Script("SpaceView.cs");
        Assert.Contains("else if (catalog.Terrain != null) terrain.materialTemplate = catalog.Terrain;", world, StringComparison.Ordinal);
        Assert.Contains("if (_paved) return;", view, StringComparison.Ordinal);
        Assert.Contains("GroundSkin.Release(terrain.materialTemplate);", world, StringComparison.Ordinal);
        Assert.Contains("exclude_renderers gles3", Script("Sol.shader"), StringComparison.Ordinal);
    }

    [Fact]
    public void Les_touffes_prennent_la_couleur_et_la_normale_du_sol_le_ble_garde_les_siennes()
    {
        string grass = Script("StyleGrass.cs"), shader = Script("Herbe.shader");
        Assert.Contains("SolHerbe(grand, moyen", shader, StringComparison.Ordinal);
        Assert.Contains("#include \"SolTeinte.hlsl\"", Script("Sol.hlsl"), StringComparison.Ordinal);
        Assert.Contains("[HideInInspector] _SolPart", shader, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(grass, "\"_SolPart\""));   // l'herbe du pré seulement (Begin), pas les champs (CropMaterial)
        Assert.Contains("EdsNeigeRouge", shader, StringComparison.Ordinal);
        Assert.Contains("EdsSeason(", shader, StringComparison.Ordinal);
        Assert.Contains("Tilted", grass, StringComparison.Ordinal);   // l'herbe gardée sur le disque avant la V3.26.5 n'est pas reprise
    }
}
