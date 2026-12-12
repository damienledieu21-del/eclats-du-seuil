using System;
using System.IO;
using EdS.Data.Zones;
using EdS.Runtime;
using Xunit;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V2.96 (essai joué du 2 décembre 2026, défauts 35 et 29 ; essai automatique du 3 décembre 2026) : le Bourg à 12 images/s venait du
/// relief affiché (« Bourg posé par lots » à 100 ms par image : chaque dalle demandait la hauteur d'un millier de sommets, et chaque
/// hauteur parcourait toutes les eaux, deux fois, et tous les replats de l'aire entière) ; la grande carte presque vide, de la carte peinte
/// oubliée à chaque porte puis repeinte (des minutes sur le PC de l'essai). Sur les vraies données des Vallons.
/// </summary>
[Trait("Category", "World")]
public sealed class V296PerformanceTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v296_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private static string Game(string name) => File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", name));

    private AdventureMap Vallons()
    {
        AdventureSession a = AdventureSession.Load(DataDirectory, Path.Combine(AppContext.BaseDirectory, "scenarios"), Path.Combine(_folder, "partie.json"));
        a.Advance(0.05);
        return a.RegionMap.Whole;
    }

    private static bool Same(double a, double b) => BitConverter.DoubleToInt64Bits(a) == BitConverter.DoubleToInt64Bits(b);

    [Fact]
    public void Le_relief_range_rend_exactement_les_hauteurs_d_avant()
    {
        AdventureMap map = Vallons();
        GroundRelief fast = GroundRelief.For(map), reference = GroundRelief.Reference(map);
        Assert.False(fast.IsFlat);
        Assert.Equal(reference.Pads.Count, fast.Pads.Count);
        for (int i = 0; i < fast.Pads.Count; i++) Assert.True(Same(reference.Pads[i].Level, fast.Pads[i].Level), fast.Pads[i].Id);
        // Points tirés sur toute l'aire et au-delà (collines du bord), et serrés là où se posent les dalles : place du marché, rues du Bourg,
        // pont et rivière du village, bords des replats et des eaux.
        var random = new Random(2961203);
        int checkedPoints = 0;
        void Check(double x, double z)
        {
            Assert.True(Same(reference.Height(x, z), fast.Height(x, z)), FormattableString.Invariant($"hauteur en ({x}, {z})"));
            Assert.True(Same(reference.Base(x, z), fast.Base(x, z)), FormattableString.Invariant($"base en ({x}, {z})"));
            Assert.True(Same(reference.Water(x, z), fast.Water(x, z)), FormattableString.Invariant($"eau en ({x}, {z})"));
            checkedPoints++;
        }
        for (int k = 0; k < 20000; k++) Check(map.MinX - 300 + random.NextDouble() * (map.MaxX - map.MinX + 600), map.MinZ - 300 + random.NextDouble() * (map.MaxZ - map.MinZ + 600));
        foreach ((double x0, double z0) in new[] { (-1040.0, -110.0), (-20.0, -20.0), (480.0, 830.0) })
            for (int i = 0; i < 80; i++)
                for (int j = 0; j < 80; j++) Check(x0 + i * 0.7, z0 + j * 0.7);
        foreach (ReliefPad p in fast.Pads)
        {
            double reach = p.Core + fast.Settings.PadBlend;
            Check(p.MinX - reach, p.MinZ - reach);   // coin exact de la boîte élargie (comparaisons au sens large)
            Check(p.MaxX + reach, p.MaxZ + reach);
            Check(p.MinX - reach - 1e-9, p.CenterZ);
            Check(p.CenterX, p.MaxZ + reach + 1e-9);
        }
        Assert.True(checkedPoints > 39000);
    }

    [Fact]
    public void Le_sol_plat_reste_plat()
    {
        Assert.True(GroundRelief.Flat.IsFlat);
        Assert.Equal(0, GroundRelief.Flat.Height(12, -40));
        Assert.Equal(0, GroundRelief.Flat.Base(12, -40));
        Assert.Equal(double.MaxValue, GroundRelief.Flat.Water(12, -40));
    }

    [Fact]
    public void Les_dalles_du_Bourg_lisent_une_grille_de_hauteurs_gardee_et_les_cartes_peintes_survivent_aux_portes()
    {
        string bourg = Game("SpaceView.Bourg.cs");
        Assert.Contains("w.y += DrapeHeight(w.x, w.z) + lift;", bourg, StringComparison.Ordinal);
        Assert.Contains("if (!_drapeHeights.TryGetValue(key, out float h))", bourg, StringComparison.Ordinal);
        Assert.Contains("private const float DrapeGrid = 0.5f;", bourg, StringComparison.Ordinal);
        // Relecture indépendante de la PR #312 : une case raide (fossé, rive) garde la hauteur exacte de chaque sommet.
        Assert.Contains("if (!DrapeCellSmooth(i, j)) return StyleWorld.StandHeight(x, z);", bourg, StringComparison.Ordinal);
        Assert.Contains("smooth = Mathf.Abs(center - estimate) <= DrapeTolerance;", bourg, StringComparison.Ordinal);
        // Relecture : la même inclinaison n'est pas recalculée deux fois dans une image ; un appui commencé pendant l'entrée du titre
        // n'est pas un clic.
        // V3.16 : à la même orientation aussi (la vue peut tourner autour d'un mur).
        Assert.Contains("if (pitch == _clearPitch && _viewYaw == _clearYaw) return _clearAtPitch;", Game("CameraRig.cs"), StringComparison.Ordinal);
        Assert.Contains("if (!_menuRead) _downSeen = Input.GetMouseButton(0) || up;", Game("TitleView.cs"), StringComparison.Ordinal);   // V3.01 : up = Input ou IMGUI
        string game = Game("EdsGame.cs");
        // Plus d'oubli des cartes à chaque porte (seulement pour une nouvelle aventure) ; celle de la zone se peint dès qu'elle est montrée.
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(game, @"PaintedMap\.Forget\(\);"));
        Assert.Contains("PaintedMap.For(_adventure.RegionMap);", game, StringComparison.Ordinal);
        Assert.Equal(2, MapImages.MaxWholes);
        // Les ruines devant les portes : la pierre de l'atelier assombrie (blanche au soleil).
        string rebuilds = Game("SpaceView.Rebuilds.cs");
        Assert.Contains("RuinLook(model);", rebuilds, StringComparison.Ordinal);
        Assert.Contains("ArenaView.ApplyColor(tinted, StyleLook.BaseColor(source) * RuinTint);", rebuilds, StringComparison.Ordinal);
    }
}
