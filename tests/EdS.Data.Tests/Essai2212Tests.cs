using EdS.Runtime;
using EdS.World;
using Xunit;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>Essai en jeu du 22 décembre 2026 : la crue, les berges, l'orage, la neige de la Nuit Rouge, l'interface (docs/ESSAI_JOUE_2026-12-22.md).</summary>
[Trait("Category", "Runtime")]
public sealed class Essai2212Tests
{
    private static readonly Lazy<AdventureMap> Whole = new(() => AdventureSession.Load(DataDirectory, Path.Combine(AppContext.BaseDirectory, "scenarios"),
        Path.Combine(Path.GetTempPath(), "eds_essai2212_" + Guid.NewGuid().ToString("N"), "sauvegarde.json")).Map.Whole);

    private static readonly Lazy<GroundRelief> Relief = new(() => GroundRelief.For(Whole.Value));

    private static IReadOnlyList<(double X, double Z)> Strip(string id) =>
        Whole.Value.Obstacles.Single(o => o.Id == id).Points.Select(p => (p.X.Raw / 10000.0, p.Z.Raw / 10000.0)).ToList();

    private static readonly Lazy<FloodCourse> Course = new(() =>
        Assert.Single(FloodCourse.Build(FloodCourse.Waters(Whole.Value.Obstacles), new[] { Strip("riviere_vallee_gue_sud"), Strip("riviere_vallee_gue_nord") })));

    private static string Script(params string[] path) =>
        File.ReadAllText(Path.Combine(new[] { Lot93UnityPackageTests.Root, "unity", "Assets", "EdS" }.Concat(path).ToArray())).Replace("\r\n", "\n");

    // --- 1. La crue --------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void La_crue_suit_la_riviere_loin_des_deux_gues_et_coule_vers_l_aval()
    {
        FloodCourse c = Course.Value;
        Assert.Equal(2, c.Fords.Count);
        Assert.True(c.Length > 500, $"{c.Length} m");   // l'ancienne nappe : 25 m
        Assert.True(c.Axis[0].Z > c.Axis[^1].Z, "de la cascade vers la plaine");
        Assert.True(c.Length - c.Fords[1] > 150, "le gué sud a plus de 150 m de crue en aval");
        // L'axe reste au milieu du lit : tout point est dans un bras de la rivière, sans recul ni saut.
        var waters = FloodCourse.Waters(Whole.Value.Obstacles);
        for (int i = 0; i < c.Axis.Count; i++)
        {
            if (i > 1 && i < c.Axis.Count - 2)   // les deux bouts sont au bord même des bras ; à un raccord, deux bras se partagent le lit
                Assert.True(waters.Max(w => StyleRules.InsideDistance(c.Axis[i].X, c.Axis[i].Z, w)) > -0.3, $"hors du lit en {c.Axis[i]}");
            if (i == 0) continue;
            double dx = c.Axis[i].X - c.Axis[i - 1].X, dz = c.Axis[i].Z - c.Axis[i - 1].Z;
            Assert.InRange(Math.Sqrt(dx * dx + dz * dz), FloodCourse.Step * 0.9, FloodCourse.Step * 1.01);
        }
        // Les gués sont là où sont leurs bandes.
        foreach ((string id, int k) in new[] { ("riviere_vallee_gue_nord", 0), ("riviere_vallee_gue_sud", 1) })
        {
            var p = Strip(id);
            (double along, double across) = c.Locate(p.Average(q => q.X), p.Average(q => q.Z));
            Assert.Equal(c.Fords[k], along, 6);
            Assert.InRange(Math.Abs(across), 0, 0.5);
        }
    }

    [Fact]
    public void La_crue_s_arrete_avant_le_pont_suspendu_qui_reste_ouvert()
    {
        var bridge = Strip("riviere_vallee_pont_suspendu_chute");
        FloodSheet s = Course.Value.Sheet((x, z) => Relief.Value.Height(x, z));
        for (int i = 0; i < s.X.Length; i++)
            if (StyleRules.InsideDistance(s.X[i], s.Z[i], bridge) > -1) Assert.True(s.Shown[i] < 0.1, "de l'eau sur le tablier");
    }

    [Fact]
    public void Le_bord_de_la_crue_suit_le_terrain()
    {
        FloodCourse c = Course.Value;
        FloodSheet s = c.Sheet((x, z) => Relief.Value.Height(x, z));
        Assert.Equal(c.Axis.Count, s.Rows);
        Assert.True(s.X.Length < 65000, "un seul maillage à indices courts");
        var widths = new List<double>();
        for (int r = 0; r < s.Rows; r++)
        {
            int row = r * s.Columns, middle = row + s.Columns / 2;
            Assert.True(s.Depth[row] <= 0 && s.Depth[row + s.Columns - 1] <= 0, "jamais de bord droit : la grille finit à sec");
            // Au bout de la grille, c'est la pente de l'eau qui l'arrête, pas la coupe.
            Assert.True(s.Depth[row + 1] <= 0 && s.Depth[row + s.Columns - 2] <= 0, $"la crue touche le bord de la grille, rangée {r}");
            Assert.True(s.Depth[middle] > 0, "de l'eau au milieu du lit");
            if (c.Full(r * FloodCourse.Step) > 0.99) widths.Add(Enumerable.Range(0, s.Columns).Count(k => s.Depth[row + k] > 0) * FloodCourse.AcrossStep);
        }
        Assert.InRange(widths.Average(), 10, 24);
        Assert.True(widths.Max() - widths.Min() > 4, "un bord irrégulier");
        // Aux deux bouts, elle se fond dans la rivière.
        Assert.All(Enumerable.Range(0, s.Columns), k => Assert.Equal(0, s.Shown[k]));
        Assert.All(Enumerable.Range(0, s.Columns), k => Assert.Equal(0, s.Shown[(s.Rows - 1) * s.Columns + k]));
        // Aux gués, pleine et rapide dans le passage fermé ; les pieds dans l'eau seulement à la halte.
        foreach (double ford in c.Fords)
        {
            Assert.Equal(1, c.Full(ford), 6);
            Assert.Equal(1, c.Churn(ford, 0), 6);
        }
        (double haltAlong, double haltAcross) = c.Locate(342.5, 646);
        Assert.True(c.Surface(haltAlong, haltAcross, 342.5, 646) - Relief.Value.Height(342.5, 646) < 0.25);
        Assert.True(FloodCourse.Current(0) > 0.99 && FloodCourse.Current(1.5) > 0.9 && FloodCourse.Current(4.2) < 0.2, "l'eau vive est là où l'on ne passe pas");
    }

    [Fact]
    public void Les_triangles_de_la_crue_regardent_le_ciel()
    {
        FloodSheet s = Course.Value.Sheet((x, z) => Relief.Value.Height(x, z));
        int[] t = s.Triangles();
        Assert.True(t.Length > 0 && t.Length % 3 == 0);
        for (int i = 0; i < t.Length; i += 3)
        {
            int a = t[i], b = t[i + 1], c = t[i + 2];
            double up = (s.Z[b] - s.Z[a]) * (s.X[c] - s.X[a]) - (s.X[b] - s.X[a]) * (s.Z[c] - s.Z[a]);
            Assert.True(up > 0, "face vers le bas");
            Assert.True(Math.Max(s.Depth[a], Math.Max(s.Depth[b], s.Depth[c])) > 0);
        }
    }

    [Fact]
    public void Un_seul_gue_sans_riviere_autour_ne_casse_rien()
    {
        var ford = new[] { (0.0, 0.0), (3.0, 0.0), (3.0, 7.0), (0.0, 7.0) };
        FloodCourse c = Assert.Single(FloodCourse.Build(new List<IReadOnlyList<(double X, double Z)>>(), new[] { ford }));
        Assert.InRange(c.Length, 5, 7);
        Assert.Empty(FloodCourse.Build(new[] { ford }, new List<IReadOnlyList<(double X, double Z)>>()));
        // Une eau carrée (un bassin) n'est pas un bras.
        Assert.Empty(FloodCourse.Build(new List<IReadOnlyList<(double X, double Z)>>(), new[] { new[] { (0.0, 0.0), (5.0, 0.0), (5.0, 5.0), (0.0, 5.0) } }));
        Assert.Throws<ArgumentNullException>(() => FloodCourse.Build(null!, new[] { ford }));
        FloodSheet s = c.Sheet((_, _) => 0);
        Assert.All(s.Y, y => Assert.False(float.IsNaN(y)));
    }

    [Fact]
    public void Les_epaves_du_lendemain_sont_sur_la_berge()
    {
        foreach ((double x, double z, string id) in new[] { (347.0, 660.0, "epave_gue_sud"), (512.0, 945.0, "epave_gue_nord") })
        {
            foreach (WreckPiece p in MeteoLooks.Wreck(id))
                Assert.True(FloodCourse.Waters(Whole.Value.Obstacles).Max(w => StyleRules.InsideDistance(x + p.X, z + p.Z, w)) < -0.4, $"{id} : une pièce dans l'eau");
            // Et là où l'eau est montée la veille.
            (double along, double across) = Course.Value.Locate(x, z);
            Assert.True(Course.Value.Surface(along, across, x, z) > Relief.Value.Height(x, z), $"{id} : hors d'atteinte de la crue");
        }
        // La vase : rien au-dessus de l'eau, entière à un mètre du bord ; au gué nord, sa tache (3,4 m) atteindrait la rivière sans cela.
        Assert.Equal(0, MeteoLooks.MudShare(0.5));
        Assert.Equal(0, MeteoLooks.MudShare(0));
        Assert.Equal(1, MeteoLooks.MudShare(-1));
        Assert.Equal(1, MeteoLooks.MudShare(double.NegativeInfinity));
        Assert.True(MeteoLooks.MudShare(-0.4) < MeteoLooks.MudShare(-0.8));
        Assert.True(FloodCourse.Waters(Whole.Value.Obstacles).Max(w => StyleRules.InsideDistance(512, 945, w)) > -3.4);
    }

    // --- 2. Les berges -----------------------------------------------------------------------------------------------------------------

    /// <summary>Largeur d'eau visible (m) entre le bord du lit et la rive <paramref name="side"/> : où la berge passe sous l'eau.</summary>
    private static double Dry(double x, double z, int side)
    {
        for (double land = 0; land > -RiverDecor.BankOverlap; land -= 0.01)
            if (RiverDecor.BankLift(land, x, z, side) < StyleRules.WaterLevel) return -land;
        return RiverDecor.BankOverlap;
    }

    [Fact]
    public void Les_berges_se_perdent_dans_l_herbe_et_le_filet_d_eau_serpente()
    {
        var alphas = new HashSet<int>();
        var widths = new List<double>();
        var middles = new List<double>();
        // Le long de la rivière de la vallée, au-dessus du gué sud : le lit a 3 m, ses deux rives sont à 1,5 m de l'axe.
        for (double t = 0; t < 140; t += 0.5)
        {
            double x = 338 + 0.493 * t, z = 655 + 0.87 * t;
            Assert.True(RiverDecor.BankAlpha(-0.4, x, z) > 0.99, "de la terre au bord de l'eau");
            Assert.True(RiverDecor.BankAlpha(RiverDecor.BankWidth, x, z) <= 0, "rien au bord de la bande");
            alphas.Add((int)(Math.Max(0, RiverDecor.BankAlpha(0.5, x, z)) * 10));
            foreach (int side in new[] { -1, 1 })
            {
                Assert.True(RiverDecor.BankLift(-RiverDecor.BankOverlap, x, z, side) < -StyleRules.ChannelDepth(RiverDecor.BankOverlap), "la tranche est sous le lit");
                for (double land = -RiverDecor.BankOverlap; land <= 0; land += 0.05) Assert.True(RiverDecor.BankLift(land, x, z, side) <= 0.1, "jamais plus haut que le pré");
            }
            double left = Dry(x + 0.87 * 1.5, z - 0.493 * 1.5, 1), right = Dry(x - 0.87 * 1.5, z + 0.493 * 1.5, -1);
            widths.Add(3 - left - right);
            middles.Add((right - left) / 2);
        }
        Assert.True(alphas.Count >= 6, "largeur de terre variable");
        Assert.True(widths.Min() > 0.7, $"l'eau ne se ferme jamais : {widths.Min():0.00} m");
        Assert.InRange(widths.Average(), 1.3, 2.4);
        Assert.True(middles.Max() - middles.Min() > 0.6, $"le filet d'eau va d'une rive à l'autre : {middles.Min():0.00} à {middles.Max():0.00} m");
    }

    [Fact]
    public void La_riviere_du_village_et_les_lacs_gardent_leur_largeur()
    {
        var all = Whole.Value.Obstacles.Where(o => o.Low && o.Id.StartsWith("riviere", StringComparison.Ordinal)).ToList();
        IReadOnlyList<(double X, double Z)> Of(EdS.Domain.Space.SpaceObstacle o) => o.Points.Select(p => (p.X.Raw / 10000.0, p.Z.Raw / 10000.0)).ToList();
        var open = FloodCourse.Waters(Whole.Value.Obstacles);
        var sides = new HashSet<int>();
        foreach (string id in new[] { "riviere_nord", "riviere_lac", "riviere_vallee5" })
        {
            var water = Of(all.Single(o => o.Id == id));
            foreach (var strip in StyleRules.RiverBanks(new[] { water }, RiverDecor.BankWidth, RiverDecor.BankOverlap, 2))
            {
                if (strip.Count <= 3) continue;   // le bout d'un bras, là où le suivant commence : pas une rive (RiverBanks l'ôte de la réunion)
                int side = RiverDecor.SideOf(strip, open);
                if (id != "riviere_vallee5")
                {
                    Assert.Equal(0, side);
                    // Elle ne descend pas à plus de 0,2 m dans l'eau (comme avant l'essai), et reste au ras du lit creusé.
                    foreach (var v in RiverDecor.Bank(strip, (_, _) => 0, side))
                    {
                        double inside = StyleRules.InsideDistance(v.X, v.Z, water);
                        Assert.True(inside < RiverDecor.NarrowOverlap + 1e-6);
                        Assert.InRange(v.Y, 0.04 - StyleRules.ChannelDepth(RiverDecor.NarrowOverlap) - 1e-6, 0.04 + 1e-6);
                    }
                    continue;
                }
                if (strip.Count > 5) sides.Add(side);
            }
        }
        Assert.Equal(new[] { -1, 1 }, sides.OrderBy(v => v));   // les deux longues rives de la vallée, une de chaque côté
    }

    [Fact]
    public void Pierres_et_roseaux_laissent_les_passages_libres()
    {
        IReadOnlyList<RiverStone> stones = RiverDecor.Stones(Whole.Value);
        Assert.InRange(stones.Count, 200, 1500);
        var reeds = RiverDecor.Reeds(Whole.Value);
        var tufts = RiverDecor.Tufts(Whole.Value);
        Assert.InRange(reeds.Count, 500, 8000);
        Assert.InRange(tufts.Count, 2000, 15000);
        var fords = new[] { Strip("riviere_vallee_gue_sud"), Strip("riviere_vallee_gue_nord") };
        var rivers = FloodCourse.Waters(Whole.Value.Obstacles);
        foreach (RiverStone s in stones)
        {
            Assert.True(TownRules.RoadAt(s.X, s.Z, Whole.Value.Roads).Edge > 1, "une pierre sur un chemin");
            Assert.All(fords, f => Assert.True(StyleRules.InsideDistance(s.X, s.Z, f) < -0.3, "une pierre dans un gué"));
            // Un rocher qui dépasse est dans l'eau, où l'on ne marche pas ; sur la berge, rien que des galets.
            bool inside = rivers.Any(r => StyleRules.InsideDistance(s.X, s.Z, r) > 0);
            Assert.True(inside || s.Top < 0.35, $"pierre de {s.Top:0.00} m sur la berge");
        }
        // Toujours les mêmes, et une forme fermée tournée vers dehors.
        Assert.Equal(stones.Select(s => (s.X, s.Z, s.Radius)), RiverDecor.Stones(Whole.Value).Select(s => (s.X, s.Z, s.Radius)));
        StyleMesh shape = RiverDecor.Shape(stones[0]);
        Assert.True(shape.Vertices.Max(v => v.Y) <= stones[0].Top + 0.05);
        Assert.Equal(0, shape.Triangles.Count % 3);
    }

    // --- 3. L'orage --------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Le_ciel_d_orage_est_noir_et_celui_du_beau_temps_ne_change_pas()
    {
        DayLight noon = DayCycle.At(12 * 60);
        foreach (WeatherKind kind in new[] { WeatherKind.Clear, WeatherKind.Cloudy, WeatherKind.Mist })
            Assert.Equal((0, 0), WeatherCycle.StormSky(WeatherCycle.Look(WeatherCycle.Typical(kind), noon)));
        (double cover, double dark) = WeatherCycle.StormSky(WeatherCycle.Look(WeatherCycle.Typical(WeatherKind.Storm), noon));
        Assert.Equal((1, 1), (cover, dark));
        (double showerCover, double showerDark) = WeatherCycle.StormSky(WeatherCycle.Look(WeatherCycle.Typical(WeatherKind.Shower), noon));
        Assert.True(showerCover > 0.9 && showerDark < 0.2, "une averse est grise, pas noire");
        // La partie de l'essai (jour 37 affiché, 17 h 52) : l'orage est bien là, son ciel aussi.
        WeatherState trial = WorldWeather.At(AdventureSession.ZoneId, 36, 17 * 60 + 52);
        Assert.Equal(WeatherKind.Storm, trial.Kind);
        (double trialCover, double trialDark) = WeatherCycle.StormSky(WeatherCycle.Look(trial, DayCycle.At(17 * 60 + 52)));
        Assert.True(trialCover > 0.99 && trialDark > 0.9);
    }

    [Fact]
    public void La_pluie_et_la_neige_se_comptent_depuis_le_sol()
    {
        // La cause : au Cercle des pierres levées, le sol est à 37 m. Comptée depuis 0, la neige y naissait à 44 m et mettait plus de 30 s à
        // arriver ; depuis le sol, la colonne est celle de partout.
        double ground = Relief.Value.Height(1565, -625);
        Assert.InRange(ground, 30, 45);
        double slow = SnowfallLooks.Profile(DeviceTier.Full).MinSpeed;
        Assert.True(SnowfallLooks.Column(ground + 3, slow).Lifetime > 45);
        Assert.True(SnowfallLooks.Column(3, slow).Lifetime < 12);
        // La même colonne à 3 m au-dessus du sol, au cercle, au col comme au village.
        foreach (double height in new[] { ground, 231.0, 0.0 })
        {
            Assert.Equal(3, WeatherCycle.AboveGround(height + 3, height), 9);
            Assert.Equal(WeatherCycle.RainColumn(3), WeatherCycle.RainColumn(Math.Round(WeatherCycle.AboveGround(height + 3, height), 9)));
        }
        Assert.Equal(0, WeatherCycle.AboveGround(1, 5));
        Assert.Equal(0, WeatherCycle.AboveGround(double.NaN, 5));
        string view = Script("Game", "StyleWeather.cs");
        Assert.Contains("WeatherCycle.AboveGround(camera.y, StyleWorld.GroundHeight(camera.x, camera.z))", view, StringComparison.Ordinal);
        Assert.Contains("WeatherCycle.RainColumn(above)", view, StringComparison.Ordinal);
        Assert.Contains("SnowfallLooks.Column(above,", view, StringComparison.Ordinal);
        Assert.DoesNotContain("Column(camera.y", view, StringComparison.Ordinal);
    }

    [Fact]
    public void L_eclair_se_voit_sans_agresser()
    {
        Assert.Equal(0, WeatherCycle.SkyFlash(-1));
        Assert.Equal(0, WeatherCycle.SkyFlash(double.NaN));
        Assert.Equal(0, WeatherCycle.SkyFlash(WeatherCycle.FlashSeconds));
        int peaks = 0;
        double before = 0, previous = 0;
        for (double t = 0; t <= WeatherCycle.FlashSeconds; t += 0.005)
        {
            double v = WeatherCycle.SkyFlash(t);
            Assert.InRange(v, 0, 1);
            if (previous > before && previous > v) peaks++;
            if (t > 0.06) Assert.True(previous - v < 0.06, "pas de coupure brusque");
            before = previous;
            previous = v;
        }
        Assert.InRange(peaks, 1, 2);   // jamais plus de trois battements par seconde
        Assert.Equal((1, 0), WeatherCycle.Gale(0));
        Assert.True(WeatherCycle.Gale(1).Speed > 2 && WeatherCycle.Gale(1).Tilt < 45);
    }

    // --- 4. La Nuit Rouge --------------------------------------------------------------------------------------------------------------

    [Fact]
    public void La_neige_de_la_Nuit_Rouge_est_d_un_rouge_sombre_et_terne()
    {
        StyleTint t = MoonLooks.SnowTint;
        // Essai du 23 décembre 2026 (« rouge tomate ») : un peu plus sombre qu'avant, et bien plus terne : les réglages de l'image creusent l'écart.
        // Essai du 28 décembre 2026 (« brun sable ») : entre les deux teintes déjà vues (2,4 ; 0,7 et 1,12 ; 0,69), et du côté froid, sans rose.
        Assert.InRange(0.2126 * t.R + 0.7152 * t.G + 0.0722 * t.B, 0.8, 0.95);
        Assert.InRange(t.B / t.G, 1.02, 1.2);
        Assert.InRange(t.G / t.R, 0.35, 0.48);
        Assert.InRange(MoonLooks.SnowShare, 0.8, 1);
        // Le rose de la capture (linéaire) devient un rouge sombre : même clarté, plus de bleu que de vert nulle part.
        var pink = new StyleTint(0.3, 0.045, 0.114);
        double Light(StyleTint c) => 0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B;
        StyleTint snow = MoonLooks.RedSnow(pink, 1, 1);
        Assert.InRange(Light(snow) / Light(pink), 0.8, 0.95);
        Assert.True(pink.B > 2 * pink.G && snow.B < 1.2 * snow.G, $"{snow.R:0.000} {snow.G:0.000} {snow.B:0.000}");
        Assert.True(snow.R < pink.R);
        // Rien les autres nuits, ni sans neige ; à proportion de la neige entre les deux.
        foreach (StyleTint same in new[] { MoonLooks.RedSnow(pink, 1, 0), MoonLooks.RedSnow(pink, 0, 1) })
            Assert.Equal((pink.R, pink.G, pink.B), (same.R, same.G, same.B));
        Assert.InRange(MoonLooks.RedSnow(pink, 0.5, 1).B, snow.B, pink.B);
        // Un seul calcul pour tout ce qui blanchit : sol et toits, berges, herbe givrée, feuillage, neige sur le lac gelé.
        Assert.Contains("half3(0.2126h, 0.7152h, 0.0722h)) * _EdsRedSnow.rgb, _EdsRedSnow.a * saturate(neige)", Script("Game", "NeigeRouge.hlsl"), StringComparison.Ordinal);
        foreach (string shader in new[] { "Neige.shader", "Berge.shader", "Herbe.shader", "Feuillage.shader", "Eau.shader" })
        {
            string source = Script("Game", shader);
            Assert.Contains("#include \"NeigeRouge.hlsl\"", source, StringComparison.Ordinal);
            Assert.Contains("EdsNeigeRouge(", source, StringComparison.Ordinal);
        }
        Assert.Contains("Shader.SetGlobalVector(RedSnowId", Script("Game", "StyleWorld.cs"), StringComparison.Ordinal);
    }

    // --- 5 et 6. L'interface -----------------------------------------------------------------------------------------------------------

    [Fact]
    public void L_interface_attend_que_l_ecran_titre_s_efface()
    {
        Assert.True(TitleScreen.GameUiShown(false, -1));    // en jeu
        Assert.False(TitleScreen.GameUiShown(true, -1));    // titre montré, partie prête derrière lui
        Assert.True(TitleScreen.GameUiShown(true, 0));      // « Continuer » : le titre s'efface sur le jeu
        string game = Script("Game", "EdsGame.cs");
        Assert.Contains("bool title = !_title.ShowsGameUi;", game, StringComparison.Ordinal);
        Assert.Contains("shown = shown && !title;", game, StringComparison.Ordinal);
    }

    [Fact]
    public void L_avis_de_la_chute_a_une_marge()
    {
        const string text = "Tu es tombé. Rien de ce que tu as acquis n'est perdu.";
        Assert.Contains(text, File.ReadAllText(Path.Combine(DataDirectory, "world", "texts", "fr.json")), StringComparison.Ordinal);
        PlateFit fit = HudPlates.Notice(text);
        Assert.Equal(text, fit.Text);
        Assert.Equal(HudPlates.NoticeSize, fit.Size);
        Assert.Equal(2, fit.Lines);
        Assert.InRange(fit.Width, 520, HudPlates.NoticeWidth);
        Assert.Equal(1, HudPlates.Notice("Pause").Lines);
    }

    [Fact]
    public void Un_haut_fait_en_grand_reste_sous_la_boussole_et_l_heure()
    {
        var layout = new HudLayoutV21();
        layout.Update(1920f, 1080f, UiInsets.None, false, HudMode.Adventure, true);
        UiBox compass = layout[HudPart.Compass], state = layout[HudPart.WorldState], notes = layout[HudPart.Toasts];
        float y = layout.NewsHeight(100, 40);
        Assert.True(y - 20 > compass.Bottom && y - 20 > state.Bottom && y - 20 > notes.Bottom);
        Assert.Equal(900, layout.NewsHeight(900, 40));   // plus bas, il reste où il est
    }
}
