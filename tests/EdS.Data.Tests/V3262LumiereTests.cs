using EdS.Domain.Space;
using EdS.Runtime;
using EdS.World;

namespace EdS.Data.Tests;

/// <summary>
/// V3.26.2 (décision de Damien du 29 décembre 2026 : la place du Bourg en deux ambiances, plein jour d'hiver et soir) : la table de la lumière, le rendu des tons
/// et le parcours de photos. Les couleurs sont calculées avec les formules des shaders ; l'image, elle, se juge dans Unity.
/// </summary>
[Trait("Category", "Runtime")]
public class V3262LumiereTests
{
    private static readonly StyleTint SnowAlbedo = LinearColor.ToLinear(new StyleTint(0.93, 0.94, 0.95)), Wood = LinearColor.ToLinear(new StyleTint(0.4, 0.29, 0.2));

    private static string Script(string name, string folder = "Game") =>
        File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", folder, name));

    private static double[] Light(double minute, WeatherKind kind = WeatherKind.Clear, double snow = 1, LightOverrides? tuned = null)
    {
        var v = new double[(int)LightValue.Count];
        DayLight day = DayCycle.At(minute);
        LightTable.Fill(v, day, WeatherCycle.Look(WeatherCycle.Typical(kind), day), snow, tuned);
        return v;
    }

    private static StyleTint Of(double[] v, LightValue first) => new(v[(int)first], v[(int)first + 1], v[(int)first + 2]);

    /// <summary>Couleur d'écran (0 à 255) d'une lumière, exposition et rendu des tons compris.</summary>
    private static (double R, double G, double B) Screen(double[] v, StyleTint light)
    {
        double e = Math.Pow(2, v[(int)LightValue.Exposure]);
        StyleTint s = SceneTones.Shown(new StyleTint(light.R * e, light.G * e, light.B * e));
        return (s.R * 255, s.G * 255, s.B * 255);
    }

    /// <summary>La neige du sol à plat, comme Neige.shader : au soleil ou à l'ombre.</summary>
    private static (double R, double G, double B) Snow(double[] v, double minute, bool lit)
    {
        double wrap = v[(int)LightValue.SnowWrap], face = (Math.Sin(DayCycle.At(minute).Height(45) * Math.PI / 180) + wrap) / (1 + wrap);
        double shade = LinearColor.Light(LinearColor.ToLinear(Of(v, LightValue.UpR))) * 0.9;
        double sun = lit ? LinearColor.Light(LinearColor.ToLinear(Of(v, LightValue.SunR))) * v[(int)LightValue.Sun] * face * 0.85 : 0;
        StyleTint a = LinearColor.Hue(Of(v, LightValue.SnowShadeR)), b = LinearColor.Hue(Of(v, LightValue.SnowSunR));
        return Screen(v, new StyleTint(SnowAlbedo.R * (a.R * shade + b.R * sun), SnowAlbedo.G * (a.G * shade + b.G * sun), SnowAlbedo.B * (a.B * shade + b.B * sun)));
    }

    // --- Espace Linéaire et rendu des tons ----------------------------------------------------------------------------------------------

    [Fact]
    public void Couleurs_portees_en_lumiere()
    {
        foreach (double c in new[] { 0, 0.02, 0.18, 0.5, 1, 1.7 }) Assert.Equal(c, LinearColor.ToScreen(LinearColor.ToLinear(c)), 9);
        Assert.Equal(0, LinearColor.ToLinear(-1));
        Assert.Equal(1, LinearColor.Light(LinearColor.Hue(new StyleTint(1, 0.6, 0.3))), 9);
        Assert.Equal(StyleTint.White, LinearColor.Hue(new StyleTint(0, 0, 0)));
        // Teinte de saison : le gris moyen ne change rien (converti comme une couleur, il ôtait plus de la moitié de la lumière).
        StyleTint none = LinearColor.SeasonFactor(0.5, 0.5, 0.5);
        Assert.Equal((0.5, 0.5, 0.5), (Math.Round(none.R, 9), Math.Round(none.G, 9), Math.Round(none.B, 9)));
        Assert.True(LinearColor.SeasonFactor(0.6, 0.5, 0.4).R > 0.7);
    }

    [Fact]
    public void La_courbe_monte_toujours_et_garde_le_gris_moyen()
    {
        double before = -1;
        for (double x = 0; x <= SceneTones.White; x += 0.002)
        {
            double y = SceneTones.Curve(x);
            Assert.True(y >= before && y <= 1.0000001, $"{x} : {before} → {y}");
            Assert.Equal(x, SceneTones.FromNeutral(SceneTones.Neutral(x)), 5);
            before = y;
        }
        Assert.Equal(1, SceneTones.Curve(SceneTones.White), 6);
        Assert.Equal(0, SceneTones.Curve(0), 6);
        Assert.InRange(SceneTones.White, 4, 4.1);
        StyleTint grey = SceneTones.Shown(new StyleTint(0.18, 0.18, 0.18));
        Assert.Equal((grey.R, grey.G), (grey.G, grey.B));
        Assert.InRange(grey.R * 255, 114, 120);
    }

    [Fact]
    public void Une_lanterne_tres_claire_garde_sa_couleur()
    {
        StyleTint amber = LinearColor.ToLinear(new StyleTint(1, 0.74, 0.42));
        foreach (double force in new[] { 0.5, 1, 2, 3 })
        {
            StyleTint s = SceneTones.Shown(new StyleTint(amber.R * force, amber.G * force, amber.B * force));
            Assert.True(s.R > s.G + 0.03 && s.G > s.B + 0.1, $"force {force} : {s.R:0.00} {s.G:0.00} {s.B:0.00}");
        }
    }

    [Fact]
    public void La_table_de_couleurs_suit_le_calcul()
    {
        const int size = 32;
        float[] table = SceneTones.Lookup(size);
        Assert.Equal(size * size * size * 3, table.Length);
        Assert.All(table, x => Assert.InRange(x, 0f, 1f));
        double At(double r, double g, double b, int channel)   // la lecture d'URP (ApplyLut2D) : entre huit points
        {
            double sum = 0;
            double[] p = { r * (size - 1), g * (size - 1), b * (size - 1) };
            for (int k = 0; k < 8; k++)
            {
                double w = 1;
                var i = new int[3];
                for (int d = 0; d < 3; d++)
                {
                    int low = Math.Min(size - 2, (int)p[d]);
                    double f = p[d] - low;
                    i[d] = low + ((k >> d) & 1);
                    w *= ((k >> d) & 1) == 1 ? f : 1 - f;
                }
                sum += w * table[(i[1] * size * size + i[2] * size + i[0]) * 3 + channel];
            }
            return sum;
        }
        var random = new Random(326);
        double worst = 0;
        for (int n = 0; n < 4000; n++)
        {
            double Stop() => 0.18 * Math.Pow(2, random.NextDouble() * 8 - 4);
            var light = new StyleTint(Stop(), Stop(), Stop());
            StyleTint exact = SceneTones.Shown(light);
            double r = LinearColor.ToScreen(SceneTones.Neutral(light.R)), g = LinearColor.ToScreen(SceneTones.Neutral(light.G)), b = LinearColor.ToScreen(SceneTones.Neutral(light.B));
            worst = Math.Max(worst, Math.Max(Math.Abs(At(r, g, b, 0) - exact.R), Math.Max(Math.Abs(At(r, g, b, 1) - exact.G), Math.Abs(At(r, g, b, 2) - exact.B))));
        }
        Assert.True(worst < 0.025, $"écart {worst}");
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneTones.Lookup(1));
    }

    // --- Les deux ambiances de référence ------------------------------------------------------------------------------------------------

    [Fact]
    public void Plein_jour_neige_blanche_au_soleil_bleutee_a_l_ombre()
    {
        double[] v = Light(12 * 60);
        (double R, double G, double B) sun = Snow(v, 720, true), shade = Snow(v, 720, false);
        Assert.InRange(sun.G, 225, 248);   // blanche, sans être écrasée au blanc de l'écran
        Assert.True(Math.Abs(sun.R - sun.B) < 8, $"{sun}");   // ni beige, ni bleue
        Assert.True(shade.B > shade.R + 25 && shade.G > shade.R, $"{shade}");
        Assert.InRange(shade.G, 140, 200);   // une ombre lisible
        Assert.True(v[(int)LightValue.SunR] > v[(int)LightValue.SunB] + 0.15);   // le soleil, lui, est doré
    }

    [Fact]
    public void Soir_neige_rosee_jamais_orange()
    {
        double[] v = Light(DayCycle.EveningMinute);
        (double R, double G, double B) sun = Snow(v, DayCycle.EveningMinute, true), shade = Snow(v, DayCycle.EveningMinute, false);
        Assert.True(sun.R > sun.G + 12 && sun.B > sun.G, $"{sun}");   // rose : le bleu ne passe pas sous le vert
        Assert.InRange(sun.G, 165, 225);
        Assert.True(shade.B > shade.R, $"{shade}");
        Assert.Equal(1, DayCycle.At(DayCycle.EveningMinute).Lamps);   // fenêtres et lanternes allumées
        Assert.Equal(0, DayCycle.At(19 * 60).Lamps);
        Assert.True(v[(int)LightValue.Shine] > 3 * Light(720)[(int)LightValue.Shine]);
        Assert.True(v[(int)LightValue.FogR] > v[(int)LightValue.FogG] && v[(int)LightValue.GlowR] > v[(int)LightValue.GlowB]);
    }

    [Fact]
    public void Nuit_bleue_lisible_etoilee()
    {
        double[] v = Light(0);
        (double R, double G, double B) sun = Snow(v, 0, true), shade = Snow(v, 0, false);
        Assert.True(sun.B > sun.R + 20 && sun.G > 90 && shade.G > 50 && sun.G < 150, $"{sun} {shade}");
        Assert.Equal(1, v[(int)LightValue.Stars]);
        Assert.Equal(0, Light(720)[(int)LightValue.Stars]);
        Assert.Equal(0, Light(0, WeatherKind.Storm)[(int)LightValue.Stars], 2);
        // La neige de la Nuit Rouge reste sombre : plus terne et moins claire que celle d'une nuit ordinaire.
        StyleTint red = LinearColor.ToLinear(MoonLooks.SnowTint);
        Assert.InRange(LinearColor.Light(red) * MoonLooks.SnowLevel, 0.35, 0.6);
        Assert.Contains("redSnow.R * MoonLooks.SnowLevel", Script("StyleWorld.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void Les_dessous_de_toit_se_lisent_quand_le_sol_est_enneige()
    {
        foreach (double minute in new[] { 720.0, DayCycle.EveningMinute })
        {
            (double R, double G, double B) Under(double snow)
            {
                double[] v = Light(minute, snow: snow);
                StyleTint d = LinearColor.ToLinear(Of(v, LightValue.DownR));
                return Screen(v, new StyleTint(Wood.R * d.R, Wood.G * d.G, Wood.B * d.B));
            }
            Assert.True(Under(1).R > 70, $"{minute} : {Under(1)}");
            Assert.True(Under(1).R > 1.4 * Under(0).R, $"{minute} : {Under(0)} {Under(1)}");
        }
    }

    // --- La journée, le temps ------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Aucun_saut_dans_la_journee()
    {
        double[] before = Light(0);
        for (double m = 0.5; m <= 1440; m += 0.5)
        {
            double[] v = Light(m);
            DayLight day = DayCycle.At(m);
            bool relay = m == DayCycle.MoonSets || m == DayCycle.MoonRises;
            for (int i = 0; i < v.Length; i++)
            {
                if (relay && (i <= (int)LightValue.SunB || i >= (int)LightValue.SnowSunR && i <= (int)LightValue.SnowSunB)) continue;   // lumière éteinte
                double most = i == (int)LightValue.FogStart || i == (int)LightValue.FogEnd ? 3 : i == (int)LightValue.Saturation ? 0.3 : 0.06;
                Assert.True(Math.Abs(v[i] - before[i]) <= most, $"{LightTable.Names[i]} à {m} : {before[i]} → {v[i]}");
            }
            if (relay) Assert.Equal(0, v[(int)LightValue.Sun], 9);
            if (day.Moon) Assert.Equal(LightTable.At("nuit", LightValue.SunR), v[(int)LightValue.SunR]);
            Assert.True(v[(int)LightValue.FogStart] >= 0 && v[(int)LightValue.FogEnd] > v[(int)LightValue.FogStart] + 100);
            before = v;
        }
    }

    [Fact]
    public void Le_temps_couvre_le_ciel_et_adoucit_le_soleil()
    {
        double[] clear = Light(720), cloudy = Light(720, WeatherKind.Cloudy), storm = Light(720, WeatherKind.Storm);
        Assert.True(cloudy[(int)LightValue.Sun] < 0.4 * clear[(int)LightValue.Sun] && storm[(int)LightValue.Sun] < cloudy[(int)LightValue.Sun]);
        Assert.Equal(0, clear[(int)LightValue.Cover], 6);
        Assert.True(clear[(int)LightValue.Panorama] > 0.2);
        Assert.Equal(0, storm[(int)LightValue.Panorama], 2);   // plus de photo de beau temps sous l'orage
        Assert.True(cloudy[(int)LightValue.Cover] > 0.5 && storm[(int)LightValue.Cover] > 0.9);
        Assert.True(storm[(int)LightValue.Shine] >= 0.89);   // sol mouillé
        Assert.True(Snow(storm, 720, false).G > 100);   // le sol se lit sous l'orage en plein jour
        for (int i = 0; i < clear.Length; i++) Assert.False(double.IsNaN(storm[i]) || double.IsInfinity(storm[i]));
    }

    [Fact]
    public void Chaque_reglage_a_son_nom()
    {
        Assert.Equal((int)LightValue.Count, LightTable.Names.Count);
        Assert.Equal(LightTable.Names.Count, LightTable.Names.Distinct().Count());
        Assert.Equal("soleil.force", LightTable.Names[(int)LightValue.Sun]);
        Assert.Equal("ambiance.solneige.b", LightTable.Names[(int)LightValue.SnowDownB]);
        Assert.Equal("brume.fin", LightTable.Names[(int)LightValue.FogEnd]);
        Assert.Equal("ciel.etoiles", LightTable.Names[(int)LightValue.Stars]);
        Assert.Equal("horizon.voile", LightTable.Names[(int)LightValue.HorizonHaze]);
        Assert.Equal("neige.enveloppe", LightTable.Names[(int)LightValue.SnowWrap]);
        Assert.Equal("lanternes.force", LightTable.Names[(int)LightValue.Lanterns]);
        Assert.Throws<ArgumentOutOfRangeException>(() => LightTable.At("midi", LightValue.Sun));
        Assert.Throws<ArgumentException>(() => LightTable.Fill(new double[3], DayCycle.At(0), WeatherLook.Clear, 0));
        Assert.Throws<ArgumentNullException>(() => LightTable.Fill(null!, DayCycle.At(0), WeatherLook.Clear, 0));
    }

    [Fact]
    public void Reglage_en_direct_puis_retour_a_la_table()
    {
        var tuned = new LightOverrides();
        Assert.True(tuned.Set("soleil.force", 9));
        Assert.Equal(9, Light(720, WeatherKind.Storm, 1, tuned)[(int)LightValue.Sun]);   // montré tel quel, temps compris
        Assert.True(tuned.Reset("soleil.force"));
        Assert.Equal(Light(720), Light(720, tuned: tuned));
        Assert.True(tuned.Set("soir.soleil.force", 5));
        Assert.Equal(5, Light(DayCycle.EveningMinute, tuned: tuned)[(int)LightValue.Sun], 9);
        Assert.Equal(Light(720), Light(720, tuned: tuned));
        foreach (string wrong in new[] { "", "soleil", "midi.soleil.force", "soir.soleil", "soir..soleil.force", "xsoleil.force" }) Assert.False(tuned.Set(wrong, 1), wrong);
        Assert.False(tuned.Set("soleil.force", double.NaN));
        tuned.Clear();
        Assert.Equal(Light(DayCycle.EveningMinute), Light(DayCycle.EveningMinute, tuned: tuned));
    }

    // --- Les photos de contrôle ----------------------------------------------------------------------------------------------------------

    [Fact]
    public void Quatre_points_de_vue_libres_et_cinq_ambiances()
    {
        Assert.Equal((4, 5), (LightViews.Views.Count, LightViews.Moments.Count));
        AdventureSession a = AdventureSession.Load(ScenarioTestData.DataDirectory, V3242TestData.Scenarios, Path.Combine(Path.GetTempPath(), "eds_v3262_" + Guid.NewGuid().ToString("N"), "partie.json"));
        Assert.Contains(a.Map.Whole.Obstacles, o => o.Points.Any(p => LightViews.Near(p.X.Raw / 10000.0, p.Z.Raw / 10000.0)));   // les maisons de la place sont bien là
        foreach (LightView view in LightViews.Views)
        {
            Assert.True(LightViews.Near(view.X, view.Z), view.Id);
            Assert.InRange(view.Height, 2, 10);
            foreach (SpaceObstacle o in a.Map.Whole.Obstacles)
            {
                var points = o.Points.Select(p => (X: p.X.Raw / 10000.0, Z: p.Z.Raw / 10000.0)).ToList();
                bool inside = points.Min(p => p.X) - 0.3 < view.X && points.Max(p => p.X) + 0.3 > view.X && points.Min(p => p.Z) - 0.3 < view.Z && points.Max(p => p.Z) + 0.3 > view.Z;
                Assert.False(inside, view.Id + " dans " + o.Id);
            }
        }
        foreach (LightMoment moment in LightViews.Moments) Assert.NotNull(WeatherTrial.KindOf(moment.Weather));
        Assert.Contains(LightViews.Moments, m => m.Minute == 720);
        Assert.Contains(LightViews.Moments, m => m.Minute == DayCycle.EveningMinute);
        Assert.False(LightViews.Near(0, 0));
        Assert.Equal(("essai", "essai", "v3262-a", "secrets", "a-b"),
            (LightViews.Folder(null), LightViews.Folder(".."), LightViews.Folder("v3262-a"), LightViews.Folder("../../secrets"), LightViews.Folder("a b")));
    }

    // --- Branchements lus dans les sources (Unity ne tourne pas ici) ------------------------------------------------------------------------

    [Fact]
    public void Le_jeu_branche_la_table_et_rend_les_autres_ambiances()
    {
        string world = Script("StyleWorld.cs"), season = Script("SeasonView.cs");
        Assert.Contains("LightTable.Fill(Values, light, weather, SeasonView.GroundSnow, LightTuning.Current);", world, StringComparison.Ordinal);
        Assert.Equal(4, world.Split("PlainTones()").Length - 1);   // sa définition, l'Envers, le souvenir, les pièces (et les dessous)
        Assert.Contains("_sky.SetFloat(PanoramaId, 1f);", world, StringComparison.Ordinal);
        Assert.Contains("_tone.mode.value = TonemappingMode.Neutral;", world, StringComparison.Ordinal);
        Assert.DoesNotContain("SetGlobalColor", season, StringComparison.Ordinal);
        Assert.Contains("\"EdS/Ciel\"", Script("EdsBuildShaders.cs", "Editor"), StringComparison.Ordinal);
        foreach (string shader in new[] { "Neige.shader", "Berge.shader", "Herbe.shader", "Eau.shader" })
        {
            string source = Script(shader);
            Assert.Contains("#include \"NeigeLumiere.hlsl\"", source, StringComparison.Ordinal);
            Assert.Contains("EdsNeigeSoleil(sun.color)", source, StringComparison.Ordinal);
        }
        // Le réglage et les photos : éditeur seulement, sans toucher à la sauvegarde ni à l'heure du monde.
        string tuning = Script("LightTuning.cs"), tour = Script("LightTour.cs");
        Assert.Contains("Application.isEditor ? Values : null", tuning, StringComparison.Ordinal);
        Assert.Contains("if (!Application.isEditor || !Application.isPlaying)", tour, StringComparison.Ordinal);
        foreach (string word in new[] { "Save(a", "WorldSave", "AdventureSession", "MoveSave" }) Assert.DoesNotContain(word, tour, StringComparison.Ordinal);
    }
}
