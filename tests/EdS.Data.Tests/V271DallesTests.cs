using EdS.Runtime;

namespace EdS.Data.Tests;

/// <summary>
/// Sous-lot V2.71 (essai joué du 30 novembre 2026, point 7) : toutes les dalles de la place du marché sont couchées sur un seul plan.
/// </summary>
public class V271DallesTests
{
    private static readonly (double X, double Z, double Yaw)[] Square =
        Enumerable.Range(0, 4).SelectMany(i => Enumerable.Range(0, 3).Select(j => (100.0 + 6 * i, -40.0 + 6 * j, 0.0))).ToArray();

    [Fact]
    public void Terrain_plat_et_pente_donnent_le_meme_plan_que_le_sol()
    {
        var flat = BourgGround.SharedPlane((x, z) => 12.5, BourgModels.Paving, Square)!.Value;
        Assert.Equal(12.5 + BourgGround.Clearance, flat.Y, 9);
        Assert.Equal((0.0, 1.0, 0.0), (flat.Nx, flat.Ny, flat.Nz));
        Func<double, double, double> slope = (x, z) => 3 + 0.2 * x - 0.1 * z;
        var tilted = BourgGround.SharedPlane(slope, BourgModels.Paving, Square)!.Value;
        Assert.Equal(0.2, -tilted.Nx / tilted.Ny, 9);
        Assert.Equal(-0.1, -tilted.Nz / tilted.Ny, 9);
        var pose = (tilted.Y, tilted.Nx, tilted.Ny, tilted.Nz);
        Assert.Equal(slope(112, -34) + BourgGround.Clearance, BourgGround.PlaneAt(pose, tilted.X, tilted.Z, 112, -34), 5);
    }

    [Fact]
    public void Sol_bosselé_aucune_dalle_sous_le_sol_et_un_seul_plan()
    {
        Func<double, double, double> bumpy = (x, z) => 0.15 * x + 0.4 * Math.Sin(x * 0.7) * Math.Cos(z * 0.5);
        var plane = BourgGround.SharedPlane(bumpy, BourgModels.Paving, Square)!.Value;
        var pose = (plane.Y, plane.Nx, plane.Ny, plane.Nz);
        foreach (var m in Square)
            foreach (var (px, pz) in BourgGround.Outline(BourgModels.Paving, m.X, m.Z, m.Yaw))
                Assert.True(BourgGround.PlaneAt(pose, plane.X, plane.Z, px, pz) - bumpy(px, pz) >= BourgGround.Clearance - 1e-9);
    }

    [Fact]
    public void Aucune_dalle_aucun_plan() => Assert.Null(BourgGround.SharedPlane((x, z) => 0, BourgModels.Paving, Array.Empty<(double, double, double)>()));
}
