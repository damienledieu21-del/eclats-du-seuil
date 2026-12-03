using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EdS.Data.Json;
using EdS.Data.Scenarios;
using EdS.Domain.Combat;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.Simulation.Engine;
using EdS.TestSupport;
using Xunit;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V2.98 (défauts restants après l'essai du 3 décembre 2026) : grilles de navigation préparées d'avance, sur d'autres fils, puis adoptées
/// par leur navigateur ; aucune réponse ne change (grilles identiques, chemins identiques, journal du moteur identique).
/// </summary>
[Trait("Category", "Space")]
public class V298NavigationPrepareeTests
{
    private static long R(double meters) => (long)Math.Round(meters * 1e4);

    private static readonly Lazy<CombatSpace> Sector = new Lazy<CombatSpace>(HomeSectorSpace);

    private static void AssertSameGrid(NavGrid expected, NavGrid actual)
    {
        Assert.Equal((expected.OriginX, expected.OriginZ, expected.Cell, expected.Width, expected.Height),
            (actual.OriginX, actual.OriginZ, actual.Cell, actual.Width, actual.Height));
        Assert.Equal((expected.Radius, expected.Clearance, expected.Count, expected.ComponentCount),
            (actual.Radius, actual.Clearance, actual.Count, actual.ComponentCount));
        for (int c = 0; c < expected.Count; c++)
        {
            Assert.Equal(expected.IsFree(c), actual.IsFree(c));
            if (!expected.IsFree(c)) continue;
            Assert.Equal(expected.Component(c), actual.Component(c));
            for (int d = 0; d < 8; d++) Assert.Equal(expected.Neighbor(c, d), actual.Neighbor(c, d));
        }
    }

    [Fact]
    public void Grille_preparee_identique_a_celle_que_le_moteur_construit()
    {
        Navigator built = Navigator.ForSpace(Sector.Value), prepared = Navigator.ForSpace(Sector.Value);
        foreach (long r in new[] { R(0.35), R(0.6), R(1.2) })
        {
            NavGrid grid = prepared.Prepare(r);
            Assert.False(prepared.HasGrid(r));   // préparer ne touche pas au navigateur
            Assert.True(prepared.Adopt(grid));
            Assert.True(prepared.HasGrid(r));
            Assert.Same(grid, prepared.Grid(r));
            AssertSameGrid(built.Grid(r), grid);
        }
    }

    [Fact]
    public void Adoption_d_une_autre_grille_refusee_ou_sans_effet()
    {
        Navigator nav = Navigator.ForSpace(Sector.Value), other = Navigator.ForSpace(Sector.Value);
        Assert.Throws<ArgumentNullException>(() => nav.Adopt(null!));
        Assert.Throws<ArgumentException>(() => nav.Adopt(other.Prepare(R(0.5))));
        Assert.False(nav.HasGrid(R(0.5)));
        NavGrid own = nav.Grid(R(0.5));
        Assert.False(nav.Adopt(nav.Prepare(R(0.5))));   // le moteur l'avait déjà : la sienne reste
        Assert.Same(own, nav.Grid(R(0.5)));
        Assert.True(nav.HasGrid(R(0.45)));   // même classe d'emprise (0,5 m)
        Assert.False(nav.HasGrid(R(0.55)));
    }

    [Fact]
    public async Task Preparation_sur_d_autres_fils_pendant_les_recherches_du_moteur()
    {
        Navigator nav = Navigator.ForSpace(Sector.Value), reference = Navigator.ForSpace(Sector.Value);
        long[] radii = { R(0.6), R(0.8), R(1.2) };
        Task<NavGrid>[] jobs = radii.Select(r => Task.Run(() => nav.Prepare(r))).ToArray();
        // Pendant ce temps, le fil du moteur cherche des chemins (autre classe : sa grille est construite ici, à la demande).
        NavGrid small = reference.Grid(R(0.4));
        int[] free = Enumerable.Range(0, small.Count).Where(small.IsFree).ToArray();
        var queries = new List<(long Fx, long Fz, long Tx, long Tz)>();
        for (int i = 0; i < 24; i++)
        {
            int a = free[(i * 7919) % free.Length], b = free[(i * 104_729 + 17) % free.Length];
            queries.Add((small.CellX(a), small.CellZ(a), small.CellX(b), small.CellZ(b)));
        }
        foreach ((long fx, long fz, long tx, long tz) in queries)
            Assert.Equal(reference.Cells(R(0.4), fx, fz, tx, tz, out NavStatus s1), nav.Cells(R(0.4), fx, fz, tx, tz, out NavStatus s2));
        NavGrid[] grids = await Task.WhenAll(jobs).WaitAsync(TimeSpan.FromSeconds(120));
        foreach (NavGrid grid in grids) Assert.True(nav.Adopt(grid));
        foreach (long r in radii)
            foreach ((long fx, long fz, long tx, long tz) in queries)
            {
                int[]? expected = reference.Cells(r, fx, fz, tx, tz, out NavStatus se);
                int[]? actual = nav.Cells(r, fx, fz, tx, tz, out NavStatus sa);
                Assert.Equal(se, sa);
                Assert.Equal(expected, actual);
            }
    }

    [Fact]
    public void Moteur_identique_avec_les_grilles_preparees()
    {
        ScenarioLoadResult loaded = ScenarioJsonReader.ReadFile(ScenarioPath("espace_chemins"), ShippedData);
        Assert.True(loaded.IsValid, loaded.Report.ToString());
        CombatSetup setup = loaded.Setup!;
        var plain = new MemoryCombatLog();
        CombatEngine.Run(setup, plain);
        var warmed = new MemoryCombatLog();
        var engine = new CombatEngine(setup, warmed);
        Navigator nav = engine.PathNavigator!;
        IReadOnlyList<long> classes = NavWarmup.Classes(NavWarmup.Radii(setup));
        Assert.NotEmpty(classes);
        foreach (long cls in classes) Assert.True(nav.Adopt(nav.Prepare(cls)));
        while (engine.Step()) { }
        Assert.True(engine.PathSearches > 0);   // le scénario cherche bien des chemins
        Assert.Equal(plain.Lines, warmed.Lines);
    }

    private static void Drain(NavWarmup warm)
    {
        var clock = Stopwatch.StartNew();
        while (warm.Pending > 0 && clock.Elapsed < TimeSpan.FromSeconds(120))
        {
            warm.Poll();
            Thread.Sleep(5);
        }
        Assert.Equal(0, warm.Pending);
    }

    [Fact]
    public void Echauffement_une_preparation_par_classe_puis_adoption()
    {
        Navigator nav = Navigator.ForSpace(Sector.Value);
        var warm = new NavWarmup();
        Assert.Equal(3, warm.Start(nav, new[] { R(0.3), R(0.35), R(0.6), 0, -4, R(0.6) }));   // classes 0,3 ; 0,4 ; 0,6
        Assert.Equal(0, warm.Start(nav, new[] { R(0.3) }));   // déjà en préparation
        Drain(warm);
        Assert.Equal(3, warm.Adopted);
        Assert.Equal(0, warm.Late);
        Assert.True(nav.HasGrid(R(0.3)) && nav.HasGrid(R(0.4)) && nav.HasGrid(R(0.6)));
        Assert.Equal(0, warm.Start(nav, new[] { R(0.3), R(0.38) }));   // déjà là
        Navigator late = Navigator.ForSpace(Sector.Value);
        Assert.Equal(1, warm.Start(late, new[] { R(0.5) }));
        late.Grid(R(0.5));   // le moteur la construit avant que la préparation ne soit adoptée
        Drain(warm);
        Assert.Equal(1, warm.Late);
    }

    [Fact]
    public void Echauffement_oublie_les_navigateurs_quittes()
    {
        Navigator left = Navigator.ForSpace(Sector.Value), current = Navigator.ForSpace(Sector.Value);
        var warm = new NavWarmup();
        warm.Start(left, new[] { R(0.5) });
        warm.Start(current, new[] { R(0.5) });
        warm.Forget(current, null!);
        Assert.Equal(1, warm.Pending);
        Drain(warm);
        Assert.False(left.HasGrid(R(0.5)));
        Assert.True(current.HasGrid(R(0.5)));
        Assert.Throws<ArgumentNullException>(() => warm.Start(null!, new[] { R(0.5) }));
        Assert.Throws<ArgumentNullException>(() => warm.Start(current, null!));
    }

    [Fact]
    public void Classes_des_emprises_des_combattants_places()
    {
        Assert.Equal(new long[] { 1_000, 4_000, 6_000 }, NavWarmup.Classes(new long[] { 1, R(0.35), R(0.4), R(0.6), 0, -1 }));
        ScenarioLoadResult loaded = ScenarioJsonReader.ReadFile(ScenarioPath("espace_chemins"), ShippedData);
        CombatSetup setup = loaded.Setup!;
        Assert.Equal(setup.Combatants.Count(c => c.Placement != null), NavWarmup.Radii(setup).Count);
        Assert.All(NavWarmup.Radii(setup), r => Assert.True(r > 0));
    }
}

/// <summary>V2.98 : clarté de l'Envers et des dessous, texte de la quête, étiquettes qui ne se chevauchent plus, grilles préparées par le jeu.</summary>
[Trait("Category", "Runtime")]
public class V298AffichageTests
{
    private static double Luma((double R, double G, double B) c) => 0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B;

    private static string Source(params string[] path) => File.ReadAllText(Path.Combine(new[] { Lot93UnityPackageTests.Root }.Concat(path).ToArray()));

    [Fact]
    public void Envers_lisible_et_toujours_crepusculaire()
    {
        foreach (EnversLight light in Enumerable.Range(0, 1440).Select(EnversLook.Light))
        {
            Assert.Equal(EnversLook.Exposure, light.Exposure);
            Assert.True(light.Exposure >= 1.0 && light.Exposure <= 2.0);
            Assert.True(light.Contrast <= 0);
            Assert.True(Luma(light.AmbientSky) >= 0.45);
            Assert.True(light.AmbientSky.B > light.AmbientSky.G);   // violet
            Assert.True(light.SunHeight >= 14 && light.SunHeight <= 18);   // toujours bas
            Assert.True(Luma(light.Fog) < Luma(light.AmbientHorizon));   // la brume éclaircie par l'exposition reste plus sombre que la lumière
            Assert.True(light.SkyExposure < 0.25);
        }
        string style = Source("unity", "Assets", "EdS", "Game", "StyleWorld.cs");
        Assert.Contains("_colors.postExposure.value = catalog.Exposure + (float)light.Exposure + BrightnessSetting.ExposureOffset;", style);
    }

    [Fact]
    public void Dessous_lisibles_penombre_gardee()
    {
        Assert.True(CaveLooks.FillIntensity >= 0.8);
        Assert.True(CaveLooks.Exposure > 0 && CaveLooks.Exposure <= 1);
        Assert.True(CaveLooks.Vignette <= 0.1);
        Assert.True(Luma(CaveLooks.Fog) < Luma(CaveLooks.Ambient));
        Assert.True(CaveLooks.FogEnd <= 40 && CaveLooks.LampRange <= CaveLooks.FogEnd);
        string style = Source("unity", "Assets", "EdS", "Game", "StyleWorld.cs");
        Assert.Contains("catalog.Exposure + catalog.IndoorExposure + (float)CaveLooks.Exposure + BrightnessSetting.ExposureOffset", style);
        Assert.Contains("catalog.Vignette + (float)CaveLooks.Vignette", style);
    }

    [Fact]
    public void Quete_dans_son_cadre_et_etiquettes_sans_chevauchement()
    {
        string hud = Source("unity", "Assets", "EdS", "Game", "HudView.cs");
        Assert.Contains("_questStep.ShrinksToFit = true;", hud);
        Assert.Contains("float py = _plateStack.Unstacked(px, under, PlateKeepWidth * _worldScale, PlateKeepHeight * _worldScale);", hud);
        Assert.Contains("if (py != under && CoversPanels(px, py)) py = under;", hud);
        Assert.Contains("_plateStack.Keep(px, py);", hud);
        Assert.Contains("_plateStack.Clear();", hud);
    }

    [Fact]
    public void Etiquette_qui_chevauche_monte_au_dessus()
    {
        var stack = new LabelStack();
        const float W = 170f, H = 42f;
        Assert.Equal(300f, stack.Unstacked(500f, 300f, W, H));   // rien de posé
        stack.Keep(500f, 300f);
        Assert.Equal(258f, stack.Unstacked(560f, 310f, W, H));   // chevauche : juste au-dessus de la première
        stack.Keep(560f, 258f);
        Assert.Equal(216f, stack.Unstacked(520f, 300f, W, H));   // chevauche les deux : au-dessus de la plus haute
        stack.Keep(520f, 216f);
        Assert.Equal(300f, stack.Unstacked(700f, 300f, W, H));   // assez loin à droite : à sa place
        Assert.Equal(400f, stack.Unstacked(500f, 400f, W, H));   // assez loin en dessous : à sa place
        Assert.Equal(3, stack.Count);
        stack.Clear();
        Assert.Equal(0, stack.Count);
        Assert.Equal(300f, stack.Unstacked(500f, 300f, W, H));
        Assert.Throws<ArgumentOutOfRangeException>(() => stack.Unstacked(0f, 0f, 0f, H));
        Assert.Throws<ArgumentOutOfRangeException>(() => stack.Unstacked(0f, 0f, W, float.NaN));
    }

    [Fact]
    public void Etiquettes_d_une_meute_toutes_separees()
    {
        // Huit loups serrés (à 20 px les uns des autres) : chaque étiquette finit à plus d'une hauteur de toutes les autres proches.
        var stack = new LabelStack();
        const float W = 170f, H = 42f;
        var placed = new List<(float X, float Y)>();
        for (int i = 0; i < 8; i++)
        {
            float x = 400f + 20f * (i % 4), y = 500f + 10f * (i / 4);
            float shown = stack.Unstacked(x, y, W, H);
            Assert.True(shown <= y);   // une étiquette ne descend jamais
            stack.Keep(x, shown);
            placed.Add((x, shown));
        }
        for (int i = 0; i < placed.Count; i++)
            for (int j = i + 1; j < placed.Count; j++)
                Assert.False(Math.Abs(placed[i].X - placed[j].X) < W && Math.Abs(placed[i].Y - placed[j].Y) < H - 1e-3f);
    }

    [Fact]
    public void Le_jeu_prepare_les_grilles_de_chaque_nouveau_moteur_et_des_passants()
    {
        string game = Source("unity", "Assets", "EdS", "Game", "EdsGame.cs");
        Assert.Contains("WarmNavigation(a);", game);
        Assert.Contains("_navWarmup.Start(fighters, NavWarmup.Radii(a.World.Zone.Setup));", game);
        Assert.Contains("_navWarmup.Start(walkers, new[] { walks.Radius });", game);
        Assert.Contains("_navWarmup.Poll();", game);
        Assert.Contains("public WalkPaths WalkPaths => _space?.WalkPaths;", Source("unity", "Assets", "EdS", "Game", "ArenaView.cs"));
    }
}
