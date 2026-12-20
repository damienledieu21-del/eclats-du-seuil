using System;
using System.IO;
using System.Linq;
using EdS.Runtime;
using Xunit;

namespace EdS.Data.Tests;

/// <summary>
/// V3.16 (défauts encore ouverts des essais du 10 décembre 2026) : règles pures des corrections d'affichage, testées sans Unity : le tablier
/// au-delà du bord du monde (défaut 17), l'ordre pondéré du Bourg (défaut 4), l'écart de la caméra autour d'un mur (défaut 8), et leur
/// branchement dans les scripts Unity.
/// </summary>
[Trait("Category", "Runtime")]
public class V316AffichageTests
{
    internal static string Root
    {
        get
        {
            string dir = AppContext.BaseDirectory;
            while (dir != null && !File.Exists(Path.Combine(dir, "EdS.sln"))) dir = Path.GetDirectoryName(dir)!;
            return dir ?? throw new InvalidOperationException("racine du dépôt introuvable");
        }
    }

    internal static string Script(string name) => File.ReadAllText(Path.Combine(Root, "unity", "Assets", "EdS", "Game", name));

    // --- Bord du monde ---------------------------------------------------------------------------------------------------------

    [Fact]
    public void Tablier_autour_de_la_region_sans_fente_jusqu_au_dela_de_la_vue()
    {
        // Les Vallons : 32 × 24 cases de 128 m depuis (−1 908 ; −1 614), pas du terrain lointain 32 m, vue d'un PC complet 6 000 m.
        double minX = -1908, minZ = -1614, maxX = minX + 32 * 128, maxZ = minZ + 24 * 128;
        Func<double, double, double> height = (x, z) => 3 + 0.01 * x - 0.02 * z;
        double reach = WorldApron.ReachFor(StreamingProfile.For(DeviceTier.Full).ViewMeters);
        Assert.Equal(6600, reach);
        Assert.Equal(1000, WorldApron.ReachFor(StreamingProfile.For(DeviceTier.Phone).ViewMeters - 500));
        var apron = new WorldApron(minX, minZ, maxX, maxZ, StreamingProfile.FarStep, height, reach);
        var ring = WorldApron.Ring(minX, minZ, maxX, maxZ, StreamingProfile.FarStep);
        Assert.Equal(2 * (32 + 24) * 128 / 32, ring.Count);   // un point tous les 32 m, coins compris, sans doublon
        Assert.Equal(2 * ring.Count, apron.VertexCount);
        Assert.Equal(6 * ring.Count, apron.Indices.Length);
        Assert.All(apron.Indices, i => Assert.InRange(i, 0, apron.VertexCount - 1));
        for (int i = 0; i < ring.Count; i++)
        {
            (double x, double z) = ring[i];
            // Point intérieur : sur le pas du terrain lointain, 2 m dedans, 0,3 m sous le relief.
            Assert.Equal(0, Math.IEEERemainder(x - minX, 32), 6);
            Assert.Equal(0, Math.IEEERemainder(z - minZ, 32), 6);
            float ix = apron.Positions[6 * i], iy = apron.Positions[6 * i + 1], iz = apron.Positions[6 * i + 2];
            Assert.InRange(ix, minX + 1.9, maxX - 1.9);
            Assert.InRange(iz, minZ + 1.9, maxZ - 1.9);
            Assert.Equal(height(x, z) - WorldApron.Sink, iy, 3);
            // Point extérieur : au moins à la portée du bord, au-delà.
            float ox = apron.Positions[6 * i + 3], oz = apron.Positions[6 * i + 5];
            Assert.True(ox <= minX - reach + 1e-3 || ox >= maxX + reach - 1e-3 || oz <= minZ - reach + 1e-3 || oz >= maxZ + reach - 1e-3, $"{ox} ; {oz}");
        }
        // Faces vers le haut pour Unity (sommets dans le sens des aiguilles d'une montre vus d'en haut, x à l'est, z au nord).
        for (int t = 0; t < apron.Indices.Length; t += 3)
        {
            int a = apron.Indices[t], b = apron.Indices[t + 1], c = apron.Indices[t + 2];
            double ax = apron.Positions[3 * a], az = apron.Positions[3 * a + 2];
            double cross = (apron.Positions[3 * b] - ax) * (apron.Positions[3 * c + 2] - az) - (apron.Positions[3 * b + 2] - az) * (apron.Positions[3 * c] - ax);
            Assert.True(cross < 0, $"triangle {t / 3}");
        }
        Assert.All(Enumerable.Range(0, apron.VertexCount), v => Assert.Equal(1f, apron.Normals[3 * v + 1]));
        Assert.Equal((ring[0].X + WorldApron.Overlap) / TerrainPatch.UvTile, apron.Uvs[0], 3);   // coin sud-ouest, 2 m dedans
        Assert.Throws<ArgumentException>(() => new WorldApron(0, 0, 0, 10, 32, height, 100));
        Assert.Throws<ArgumentOutOfRangeException>(() => new WorldApron(0, 0, 10, 10, 0, height, 100));
    }

    // --- Place du marché -------------------------------------------------------------------------------------------------------

    [Fact]
    public void Bourg_les_batiments_d_abord_puis_le_sol()
    {
        Assert.Equal(BourgBuild.TallWeight, BourgBuild.Weight(BourgModels.Box(BourgModels.Houses[0])!.Value.Top));
        Assert.Equal(BourgBuild.TallWeight, BourgBuild.Weight(BourgModels.Box(BourgModels.Wall)!.Value.Top));
        Assert.Equal(BourgBuild.FlatWeight, BourgBuild.Weight(BourgModels.Box(BourgModels.Paving)!.Value.Top));
        Assert.Equal(1.0, BourgBuild.Weight(BourgModels.Box(BourgModels.Carts[0])!.Value.Top));
        Assert.Equal(1.0, BourgBuild.Weight(null));
        Assert.Equal(1.0, BourgBuild.Weight(double.NaN));
        // Un pavé à 10 m, une maison à 25 m, un étal à 12 m : la maison d'abord (25 / 3), puis l'étal (12), puis le pavé (10 / 0,5).
        var spots = new (double, double)[] { (10, 0), (25, 0), (12, 0) };
        Assert.Equal(new[] { 1, 2, 0 }, BourgBuild.Order(spots, new[] { 0.5, 3.0, 1.0 }, 0, 0));
        // Sans poids (tous à 1), l'ordre d'avant : le plus proche d'abord.
        Assert.Equal(BourgBuild.Order(spots, 0, 0), BourgBuild.Order(spots, new[] { 1.0, 1.0, 1.0 }, 0, 0));
        Assert.Equal(BourgBuild.Order(spots, 0, 0), BourgBuild.Order(spots, new[] { 0.0, double.NaN, -2.0 }, 0, 0));   // poids sans sens : 1
        Assert.Throws<ArgumentException>(() => BourgBuild.Order(spots, new[] { 1.0 }, 0, 0));
        // Budget : plus large tant qu'un bâtiment proche reste à poser.
        Assert.Equal(BourgBuild.WarmBudgetMs, BourgBuild.Budget(3, 2.0));
        Assert.Equal(2.0, BourgBuild.Budget(0, 2.0));
        Assert.Equal(20.0, BourgBuild.Budget(1, 20.0));
        string bourg = Script("SpaceView.Bourg.cs");
        Assert.Contains("BourgBuild.Weight(BourgModels.Box(piece.Piece)?.Top)", bourg);
        Assert.Contains("BourgBuild.Budget(_bourgNearTall", bourg);
    }

    // --- Caméra ----------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Camera_tourne_autour_du_heros_contre_un_mur()
    {
        // Libre : aucun écart.
        Assert.Equal(0.0, CameraRules.SwingYaw(90, 8, _ => CameraRules.MaxDistance));
        // Mur derrière (0,6 m) ; libre à +30° : l'écart le plus petit qui suffit, +15 puis −15 puis +30.
        Assert.Equal(30.0, CameraRules.SwingYaw(90, 8, y => Math.Abs(CameraRules.Wrap(y - 120)) < 1 ? 6.0 : 0.6));
        Assert.Equal(-15.0, CameraRules.SwingYaw(90, 8, y => Math.Abs(CameraRules.Wrap(y - 75)) < 1 ? 6.0 : 0.6));
        // Nulle part mieux : la vue reste.
        Assert.Equal(0.0, CameraRules.SwingYaw(90, 8, _ => 0.6));
        // Mieux d'un peu partout, sans atteindre la place voulue : le meilleur écart, s'il laisse au moins 1,2 m.
        Assert.Equal(60.0, CameraRules.SwingYaw(0, 8, y => 0.5 + Math.Abs(CameraRules.Wrap(y + 180) - 180) / 40.0));
        Assert.InRange(Math.Abs(CameraRules.SwingYaw(0, 8, y => (y * 7) % 3)), 0, CameraRules.SwingMax);
        Assert.Throws<ArgumentNullException>(() => CameraRules.SwingYaw(0, 8, null!));
        string rig = Script("CameraRig.cs");
        Assert.Contains("CameraRules.SwingYaw(_yaw, held,", rig);
        Assert.Contains("public float Yaw => _placed ? _viewYaw : _yaw;", rig);
        Assert.Contains("if (look != null) AddModelOccluders(look, plant: !(debris && !tree.Edge && i % 6 == 5));", Script("SpaceView.cs"));   // V3.23.25 : un arbre est une plante
    }
}
