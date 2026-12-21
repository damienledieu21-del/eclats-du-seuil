using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using EdS.Data.Json;
using EdS.Data.Zones;
using EdS.Runtime;
using EdS.Tools.Saves;
using EdS.World;
using Xunit;

namespace EdS.Data.Tests;

/// <summary>Rendu de la météo qui compte (essai dans Unity du 21 décembre 2026) : règles d'affichage du champ, du seau, de la crue, de la foudre, du feuillage.</summary>
public class RenduMeteoTests
{
    private static readonly string Root = FindRoot();

    private static string FindRoot()
    {
        for (DirectoryInfo? d = new(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "EdS.sln"))) return d.FullName;
        throw new InvalidOperationException("racine du dépôt introuvable");
    }

    private static string Game(string file) => File.ReadAllText(Path.Combine(Root, "unity", "Assets", "EdS", "Game", file));

    private static readonly Lazy<AdventureSession> Summer = new(() =>
    {
        string data = Path.Combine(Root, "data", "v0"), scenarios = Path.Combine(Root, "scenarios");
        string path = Path.Combine(Path.GetTempPath(), "eds_rendu_meteo_" + Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(path, EssaiSave.Build(data, scenarios, "incendie").Text);
        return AdventureSession.LoadAt(data, scenarios, path, new DateTimeOffset(2027, 7, 15, 10, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds());
    });

    private static WorldEventFire Field => Summer.Value.World.FireEvent!.Fire!;

    private static IReadOnlyList<StyleField> Plots => Summer.Value.Map!.AreaFields(Summer.Value.Map.Roads);

    // --- Le champ -------------------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(FireCellState.Green, false, FieldCellLook.Wheat)]
    [InlineData(FireCellState.Green, true, FieldCellLook.Threatened)]
    [InlineData(FireCellState.Burning, true, FieldCellLook.Burning)]
    [InlineData(FireCellState.Burnt, true, FieldCellLook.Charred)]
    [InlineData(FireCellState.Doused, true, FieldCellLook.Soaked)]
    [InlineData(FireCellState.Cut, true, FieldCellLook.Mown)]
    public void Chaque_etat_a_son_allure(FireCellState state, bool near, FieldCellLook look) => Assert.Equal(look, MeteoLooks.Look(state, near));

    [Fact]
    public void Les_six_allures_se_distinguent_d_un_coup_d_oeil()
    {
        static double Far((double R, double G, double B) a, (double R, double G, double B) b) => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);
        foreach (FieldCellLook a in MeteoLooks.AllLooks)
            foreach (FieldCellLook b in MeteoLooks.AllLooks.Where(x => x > a))
                Assert.True(Far(MeteoLooks.Stems(a).Tip, MeteoLooks.Stems(b).Tip) > 0.2 || Math.Abs(MeteoLooks.StemScale(a) - MeteoLooks.StemScale(b)) > 0.3, a + " et " + b);
        Assert.Equal((MeteoLooks.WheatRoot, MeteoLooks.WheatTip), MeteoLooks.Stems(FieldCellLook.Wheat));
        // Seuls le feu et l'eau marquent le sol ; fauché ou debout, il reste celui du champ.
        Assert.Equal(new[] { FieldCellLook.Burning, FieldCellLook.Charred, FieldCellLook.Soaked }, MeteoLooks.AllLooks.Where(l => MeteoLooks.Ground(l).Alpha > 0));
        Assert.True(MeteoLooks.StemScale(FieldCellLook.Mown) < 0.35 && MeteoLooks.StemScale(FieldCellLook.Charred) < 0.35);
        Assert.Equal(1, MeteoLooks.StemScale(FieldCellLook.Threatened));   // le blé menacé est encore debout
    }

    [Fact]
    public void Une_case_en_feu_s_affaisse_et_noircit_par_paliers()
    {
        Assert.Equal(new[] { 0, 0, 0, 1, 1, 2, 2, 2, 3, 3, 3 }, Enumerable.Range(0, 11).Select(m => MeteoLooks.BurnStage(m, 10)));
        Assert.Equal(0, MeteoLooks.BurnStage(-5, 10));
        Assert.Equal(0, MeteoLooks.BurnStage(5, 0));
        Assert.Equal(3, MeteoLooks.BurnStage(long.MaxValue / 8, 10));
        for (int s = 1; s < MeteoLooks.BurnStages; s++)
        {
            Assert.True(MeteoLooks.StemScale(FieldCellLook.Burning, s) < MeteoLooks.StemScale(FieldCellLook.Burning, s - 1));
            Assert.True(MeteoLooks.StemShare(FieldCellLook.Burning, s) < MeteoLooks.StemShare(FieldCellLook.Burning, s - 1));
            Assert.True(MeteoLooks.Ground(FieldCellLook.Burning, s).Alpha > MeteoLooks.Ground(FieldCellLook.Burning, s - 1).Alpha);
        }
        Assert.InRange(MeteoLooks.Ground(FieldCellLook.Burning, 99).Alpha, 0, 1);
    }

    [Theory]
    [InlineData(0.32)]
    [InlineData(0.45)]
    [InlineData(0.6)]
    public void Le_ble_du_champ_garde_les_touffes_des_parcelles_et_remplit_chaque_case_en_un_lot(double step)
    {
        var cells = MeteoLooks.Wheat(Field, Plots, step);
        Assert.Equal(16, cells.Count);
        var area = MeteoLooks.Area(Field);
        Assert.Equal((-56.0, -68.0, -32.0, -44.0), area);
        for (int i = 0; i < cells.Count; i++)
        {
            // Un seul lot de la carte graphique par case, aucune case vide ; la case 12, aux deux tiers sur un labour, garde sa bande de blé.
            Assert.InRange(cells[i].Count, i == 12 ? 20 : 60, 511);
            double x0 = area.MinX + 6 * (i % 4), z0 = area.MinZ + 6 * (i / 4);
            Assert.All(cells[i], s => Assert.True(s.X >= x0 - 1e-9 && s.X < x0 + 6 + 1e-9 && s.Z >= z0 - 1e-9 && s.Z < z0 + 6 + 1e-9));
        }
        // Les touffes des parcelles déjà dessinées là restent, à la même place : le blé ne bouge pas quand le feu prend.
        var all = cells.SelectMany(c => c).ToHashSet();
        var standing = Plots.Where(p => p.Crop != 2).SelectMany(p => TownShapes.CropSpots(p, step))
            .Where(s => s.X >= area.MinX && s.X < area.MaxX && s.Z >= area.MinZ && s.Z < area.MaxZ).ToList();
        Assert.NotEmpty(standing);
        Assert.All(standing, s => Assert.Contains(s, all));
        Assert.Equal(cells.Sum(c => c.Count), all.Count);   // aucun doublon
        // Relecture indépendante de la PR #420 : aucune touffe sur un labour, dont le coin (x -56 à -52, z -50 à -44) est dans le champ.
        StyleField[] ploughed = Plots.Where(p => p.Crop == 2 && p.MaxX > area.MinX && p.MinX < area.MaxX && p.MaxZ > area.MinZ && p.MinZ < area.MaxZ).ToArray();
        Assert.Equal((-58.0, -50.0, -52.0, -42.0), Assert.Single(ploughed) is var l ? (l.MinX, l.MinZ, l.MaxX, l.MaxZ) : default);
        Assert.DoesNotContain(all, s => ploughed.Any(p => s.X >= p.MinX && s.X <= p.MaxX && s.Z >= p.MinZ && s.Z <= p.MaxZ));
        // Le sol noirci y passe au-dessus des billons : la case qui brûle reste lisible.
        Assert.Equal(TownShapes.FurrowHeight, MeteoLooks.FurrowLift(Plots, -54, -47));
        Assert.Equal(0, MeteoLooks.FurrowLift(Plots, -36, -50));
        Assert.Equal(0, MeteoLooks.FurrowLift(null, -54, -47));
        Assert.Equal(cells.SelectMany(c => c), MeteoLooks.Wheat(Field, Plots, step).SelectMany(c => c));
    }

    [Fact]
    public void Les_touffes_gardees_sont_reparties_et_toujours_les_memes()
    {
        Assert.All(Enumerable.Range(0, 200), i => Assert.True(MeteoLooks.Keeps(i, 1)));
        Assert.All(Enumerable.Range(0, 200), i => Assert.False(MeteoLooks.Keeps(i, 0)));
        Assert.InRange(Enumerable.Range(0, 200).Count(i => MeteoLooks.Keeps(i, 0.4)), 76, 84);
        // Celles qui restent à un palier étaient déjà là au précédent.
        Assert.All(Enumerable.Range(0, 200).Where(i => MeteoLooks.Keeps(i, 0.4)), i => Assert.True(MeteoLooks.Keeps(i, 0.7)));
    }

    [Fact]
    public void Le_sol_noirci_est_plein_au_milieu_et_nul_au_bord()
    {
        for (int seed = 0; seed < 16; seed++)
        {
            Assert.Equal(1, MeteoLooks.PatchAlpha(0, 0, seed), 6);
            for (double t = -1; t <= 1; t += 0.125)
            {
                Assert.Equal(0, MeteoLooks.PatchAlpha(1, t, seed));
                Assert.Equal(0, MeteoLooks.PatchAlpha(t, -1, seed));
                Assert.InRange(MeteoLooks.PatchAlpha(t, t * 0.5, seed), 0, 1);
            }
        }
        Assert.Equal(0, MeteoLooks.PatchAlpha(double.NaN, 0, 1));
    }

    // --- Budgets --------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Particules_bornees_quel_que_soit_le_nombre_de_cases()
    {
        MeteoBudget full = MeteoLooks.Budget(false, 1), modest = MeteoLooks.Budget(false, 0.6), phone = MeteoLooks.Budget(true, 1);
        Assert.Equal((830, 3), (full.Total, full.Lights));
        Assert.Equal((498, 1), (modest.Total, modest.Lights));
        Assert.Equal((170, 0, 1), (phone.Total, phone.Embers, phone.Lights));
        Assert.Equal(full.Total, MeteoLooks.Budget(false, double.NaN).Total);
        Assert.Equal(full.Total, MeteoLooks.Budget(false, 50).Total);
        for (int cells = 0; cells <= 16; cells++)
        {
            double rate = MeteoLooks.Rate(cells, 26, 1.0, full.Flames);
            Assert.True(rate * 1.0 <= full.Flames);
            Assert.True(rate >= MeteoLooks.Rate(Math.Max(0, cells - 1), 26, 1.0, full.Flames));
        }
        Assert.Equal(0, MeteoLooks.Rate(0, 26, 1, 100));
        Assert.Equal(0, MeteoLooks.Rate(4, 26, 1, 0));
        Assert.Equal(0, MeteoLooks.Rate(4, double.NaN, 1, 100));
        Assert.Equal(0, MeteoLooks.Glow(0));
        Assert.InRange(MeteoLooks.Glow(16), MeteoLooks.Glow(1), 2 * LakeLooks.CampfireIntensity);
        Assert.InRange(MeteoLooks.Crackle(1), 0.4, MeteoLooks.Crackle(16));
        Assert.Equal((16, 0), MeteoLooks.FloodBudget(true, 1));
        Assert.Equal((90, 40), MeteoLooks.FloodBudget(false, 1));
    }

    // --- Le seau --------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Le_seau_est_un_petit_seau_avec_son_anse_et_son_eau()
    {
        (StyleMesh wood, StyleMesh iron, StyleMesh water) = MeteoLooks.Bucket();
        var staves = wood.Bounds();
        Assert.Equal(0, staves.Min.Y, 6);
        Assert.Equal(MeteoLooks.BucketHeight, staves.Max.Y, 6);
        Assert.InRange(staves.Max.X - staves.Min.X, 0.28, 0.32);   // un seau que l'on porte, pas un tonneau
        Assert.InRange(iron.Bounds().Max.Y, MeteoLooks.BucketHang - 0.02, MeteoLooks.BucketHang + 0.02);   // le haut de l'anse est dans la main
        Assert.All(water.Vertices, v => Assert.Equal(MeteoLooks.BucketWater, v.Y, 6));
        Assert.True(water.Bounds().Max.X < staves.Max.X);
        foreach (StyleMesh m in new[] { wood, iron, water })
        {
            Assert.Equal(m.Vertices.Count, m.Uvs.Count);
            Assert.All(m.Vertices, v => Assert.False(double.IsNaN(v.X + v.Y + v.Z)));
        }
        Assert.InRange((wood.Triangles.Count + iron.Triangles.Count + water.Triangles.Count) / 3, 100, 500);
    }

    [Fact]
    public void Le_jet_part_devant_puis_revient_et_l_eau_retombe_sur_la_case()
    {
        Assert.Equal((0, 0), MeteoLooks.Throw(0));
        Assert.True(MeteoLooks.Throw(0.45).Tilt > 90 && MeteoLooks.Throw(0.45).Forward > 0.4);
        Assert.Equal((0, 0), MeteoLooks.Throw(1));
        foreach (double distance in new[] { 1.0, 3.0, 4.5 })
        {
            (double flat, double up) = MeteoLooks.Splash(distance, 0.8);
            double air = (up + Math.Sqrt(up * up + 2 * 9.81 * 0.8)) / 9.81;
            Assert.Equal(distance, flat * air, 6);
        }
        Assert.Equal(9, MeteoLooks.Splash(60, 0.8).Flat);
        Assert.True(MeteoLooks.Splash(0, -3).Flat > 0);
    }

    // --- La crue et les épaves -----------------------------------------------------------------------------------------------------

    [Fact]
    public void La_nappe_de_la_crue_couvre_le_gue_et_plonge_sous_ses_bords()
    {
        Assert.InRange(MeteoLooks.FloodLevel(0, 0), 0.5, 0.75);
        for (double t = -1; t <= 1; t += 0.1)
        {
            Assert.Equal(-0.45, MeteoLooks.FloodLevel(1, t), 6);
            Assert.Equal(-0.45, MeteoLooks.FloodLevel(t, -1), 6);
            Assert.InRange(MeteoLooks.FloodLevel(t, t * 0.7), -0.46, 0.8);
        }
        // La bande du gué elle-même (3 m de large, sur 9,4 m de nappe ; 7,3 m de long, sur 25 m) est sous l'eau partout.
        for (double u = -0.31; u <= 0.31; u += 0.062)
            for (double v = -0.29; v <= 0.29; v += 0.058) Assert.True(MeteoLooks.FloodLevel(u, v) > 0.4);
        Assert.Equal(0, MeteoLooks.FloodRisen(0));
        Assert.Equal(1, MeteoLooks.FloodRisen(MeteoLooks.FloodRise));
        Assert.True(MeteoLooks.FloodRisen(1) < MeteoLooks.FloodRisen(2));
        Assert.Equal(1, MeteoLooks.Downstream(3, 1, 1));
        Assert.Equal(-1, MeteoLooks.Downstream(1, 3, -1));
        Assert.Equal(-1, MeteoLooks.Downstream(1, 1, 1));   // à plat : vers le sud
        Assert.Equal(1, MeteoLooks.Downstream(1, 1, -1));
    }

    [Fact]
    public void Les_debris_suivent_le_courant_et_plongent_aux_deux_bouts()
    {
        for (int i = 0; i < MeteoLooks.FloodDebris; i++)
            for (double t = 0; t < 40; t += 0.05)
            {
                var a = MeteoLooks.Drift(i, t, 25);
                var b = MeteoLooks.Drift(i, t + 0.05, 25);
                Assert.InRange(a.Along, -1, 1);
                Assert.InRange(a.Across, -0.7, 0.7);
                if (b.Along < a.Along) Assert.True(a.Sink > 0.75 && b.Sink > 0.75, "le retour au départ se fait sous l'eau");
                else Assert.InRange(b.Along - a.Along, 0, 0.02);
            }
    }

    [Fact]
    public void Chaque_epave_des_donnees_a_ses_pieces_et_son_grand_modele()
    {
        foreach (string id in new[] { "epave_gue_sud", "epave_gue_nord" })
        {
            Assert.Contains(id, File.ReadAllText(Path.Combine(Root, "data", "v0", "world", "seasons.json")));
            IReadOnlyList<WreckPiece> pieces = MeteoLooks.Wreck(id);
            Assert.InRange(pieces.Count, 4, 6);
            Assert.All(pieces, p => Assert.True(Math.Abs(p.X) < 2.5 && Math.Abs(p.Z) < 2.5 && p.Length > 0.5 && p.Sink >= 0));
        }
        Assert.Contains(MeteoLooks.Wreck("epave_gue_sud"), p => p.Kind == WreckPieceKind.Boat);
        Assert.Contains(MeteoLooks.Wreck("epave_gue_nord"), p => p.Kind == WreckPieceKind.Log);
        Assert.NotEmpty(MeteoLooks.Wreck(null));
        string resources = Path.Combine(Root, "unity", "Assets", "EdS", "Modeles", "Resources");
        foreach (string model in new[] { LakeLooks.Folder + LakeLooks.BoatAshoreModel, ValleyLooks.Folder + ValleyLooks.LogModel, FortMineLooks.Folder + FortMineLooks.StoneModel })
            Assert.True(File.Exists(Path.Combine(resources, model + ".fbx")), model);
    }

    // --- La foudre ------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void L_eclair_tombe_sur_la_pierre_en_trait_brise_toujours_le_meme()
    {
        foreach (long seed in new long[] { 0, 1, 30_241, long.MaxValue })
        {
            var bolt = MeteoLooks.Bolt(seed);
            Assert.Equal(1 + MeteoLooks.BoltBranches, bolt.Count);
            Assert.Equal((0.0, 0.0, 0.0), bolt[0][^1]);
            Assert.Equal(MeteoLooks.BoltHeight, bolt[0][0].Y);
            for (int i = 1; i < bolt[0].Count; i++) Assert.True(bolt[0][i].Y < bolt[0][i - 1].Y);
            Assert.Contains(bolt[0], p => Math.Abs(p.X) > 0.5 || Math.Abs(p.Z) > 0.5);
            Assert.All(bolt.Skip(1), b => Assert.Contains(b[0], bolt[0]));
            Assert.Equal(bolt.SelectMany(b => b), MeteoLooks.Bolt(seed).SelectMany(b => b));
        }
        Assert.NotEqual(MeteoLooks.Bolt(1)[0], MeteoLooks.Bolt(2)[0]);
        Assert.Equal(1, MeteoLooks.BoltFlash(0));
        Assert.True(MeteoLooks.BoltFlash(0.1) < MeteoLooks.BoltFlash(0.15));   // deux coups
        Assert.Equal(0, MeteoLooks.BoltFlash(MeteoLooks.BoltSeconds));
        Assert.Equal(0, MeteoLooks.BoltFlash(double.NaN));
        Assert.Contains("\"id\": \"" + MeteoLooks.StormStoneKey.Substring("stone/".Length) + "\"", File.ReadAllText(Path.Combine(Root, "data", "v0", "world", "exploration.json")));
    }

    [Fact]
    public void Le_Fils_de_l_Orage_a_le_rendu_d_un_echo()
    {
        Assert.Equal(EchoKind.Night, EchoLooks.Of("echo_rare_fils_orage"));   // bleu froid qui luit
        Assert.Equal(EchoKind.Night, EchoLooks.Of("echo_rare_fils_orage_v2", slainBefore: true));
        Assert.Equal(EchoKind.Returned, EchoLooks.Of("echo_rare_dame_grise"));
    }

    // --- Le feuillage ---------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Les_feuilles_vertes_au_soleil_ne_montent_plus_au_blanc()
    {
        const double Green = 0.08;
        double last = 0;
        for (double peak = 0.01; peak < 3; peak += 0.01)
        {
            double shown = peak * MeteoLooks.LeafRolloff(peak, Green, 0, 1);
            Assert.True(shown > last && shown <= MeteoLooks.LeafLimit + 1e-9);   // toujours croissant : les feuilles gardent leur relief
            last = shown;
        }
        Assert.Equal(1, MeteoLooks.LeafRolloff(MeteoLooks.LeafKnee, Green, 0, 1));   // l'ombre et la nuit : inchangées
        Assert.Equal(1, MeteoLooks.LeafRolloff(1, 0, 0, 1));       // écorce
        Assert.Equal(1, MeteoLooks.LeafRolloff(1, -0.1, 0, 1));    // feuilles rousses
        Assert.Equal(1, MeteoLooks.LeafRolloff(1, Green, SeasonLook.WinterSnow, 1));   // neige
        // Relecture indépendante de la PR #420 : en été seulement, fondu avec les textures (de 7 jours en 7 jours).
        Assert.Equal(new[] { 0.0, 1, 0, 0 }, Enumerable.Range(0, 4).Select(s => MeteoLooks.LeafSummer(s, 1)));
        Assert.Equal((0.25, 0.75, 0.0, 0.0), (MeteoLooks.LeafSummer(1, 0.25), MeteoLooks.LeafSummer(2, 0.25), MeteoLooks.LeafSummer(0, 0.25), MeteoLooks.LeafSummer(3, 0.25)));
        Assert.Equal(1, MeteoLooks.LeafRolloff(1, Green, 0, MeteoLooks.LeafSummer(0, 1)));   // printemps
        Assert.Equal(1, MeteoLooks.LeafRolloff(1, Green, 0, MeteoLooks.LeafSummer(2, 1)));   // conifères verts d'automne
        // Le shader porte les mêmes nombres.
        string shader = Game("Feuillage.shader");
        string knee = MeteoLooks.LeafKnee.ToString("0.0#", CultureInfo.InvariantCulture) + "h", room = (MeteoLooks.LeafLimit - MeteoLooks.LeafKnee).ToString("0.0#", CultureInfo.InvariantCulture) + "h";
        Assert.Contains("half soft = (" + knee + " + " + room + " * (1.0h - exp(-(peak - " + knee + ") / " + room + "))) / peak;", shader, StringComparison.Ordinal);
        Assert.Contains("(albedo.g - albedo.r) * 25.0h", shader, StringComparison.Ordinal);
        Assert.Contains("half summer = abs(_EdsSeason.x - 1.0) < 0.5 ? blend : abs(_EdsSeason.x - 2.0) < 0.5 ? 1.0h - blend : 0.0h;", shader, StringComparison.Ordinal);
    }

    [Fact]
    public void L_ete_n_a_ni_neige_ni_givre_meme_venu_de_l_hiver()
    {
        // La cause des feuilles pâles n'est pas l'hiver : la neige montrée en été est nulle, même avec de la neige fraîche encore posée.
        SeasonLook summer = Summer.Value.SeasonShown;
        Assert.Equal((1, 0f, 0f), (summer.Season, summer.Snow, summer.PassSnow));
        Assert.Equal((0.0, 0.0), SnowfallLooks.Ground(summer, SnowfallLooks.FreshCap, true));
    }

    // --- Unity ----------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void L_incendie_n_a_plus_de_formes_provisoires_et_partage_ses_couleurs()
    {
        string field = Game("MeteoView.Field.cs");
        Assert.DoesNotContain("PrimitiveType", field, StringComparison.Ordinal);
        Assert.DoesNotContain("AddComponent<ParticleSystem>", field, StringComparison.Ordinal);   // cinq systèmes partagés, aucun par case
        Assert.DoesNotContain("PrimitiveType", Game("MeteoView.Bucket.cs"), StringComparison.Ordinal);
        Assert.DoesNotContain("PrimitiveType", Game("MeteoView.Bolt.cs"), StringComparison.Ordinal);
        Assert.Contains("MeteoLooks.WheatTip", Game("SpaceView.cs"), StringComparison.Ordinal);
        // Relecture indépendante de la PR #420 : la pâtisserie ne s'efface que devant le seau montré.
        Assert.Contains("_meteo != null && _meteo.CarriesBucket ? null : HeldPastries.For(", Game("EdsGame.cs"), StringComparison.Ordinal);
        string manifest = File.ReadAllText(Path.Combine(Root, "unity", "Packages", "manifest.json"));
        foreach (string module in new[] { "particlesystem", "audio", "terrain" }) Assert.Contains("com.unity.modules." + module, manifest, StringComparison.Ordinal);
    }
}
