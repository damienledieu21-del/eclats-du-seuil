using EdS.Runtime;

namespace EdS.Data.Tests;

/// <summary>
/// V3.15.8 (essai en jeu du 11 décembre 2026 : rochers du catalogue presque blancs) : la teinte des rochers (<see cref="RockLooks"/>),
/// règle pure, et ses branchements lus dans le code Unity (rochers des obstacles, de la carrière, des cases), le diagnostic du kit de la
/// vallée et l'oubli de ses caches au changement de zone.
/// </summary>
[Trait("Category", "World")]
public sealed class V3158RochersTests
{
    private static string Game(string file) => File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", file));

    [Fact]
    public void LaTeinteAssombritEtRechauffe()
    {
        var t = RockLooks.Tint;
        // Chaque canal est réduit, pas au-delà de moitié, et la teinte reste plus sombre et plus chaude que celle des gravats.
        foreach (double c in new[] { t.R, t.G, t.B }) Assert.InRange(c, 0.45, 0.8);
        Assert.True(t.R <= RockLooks.RuinTint.R && t.G <= RockLooks.RuinTint.G && t.B <= RockLooks.RuinTint.B);
        Assert.True(t.R > t.G && t.G > t.B);                                  // chaude : le rouge domine
        Assert.True(t.B / t.R < RockLooks.RuinTint.B / RockLooks.RuinTint.R);  // plus chaude que les gravats
    }

    [Theory]
    [InlineData("bloc_rocher_chute_1", true)]
    [InlineData("pierreseuil_3", true)]
    [InlineData("carriere_front/12", true)]
    [InlineData("bloc_rocher_chute_1/4/pied", true)]
    [InlineData("gravats/120/340/2", false)]
    [InlineData("", true)]
    public void LesGravatsGardentLeurTeinte(string id, bool tinted)
    {
        Assert.Equal(tinted, RockLooks.Tinted(id));
        Assert.Equal(tinted ? RockLooks.Tint : (1.0, 1.0, 1.0), RockLooks.TintFor(id));
    }

    [Fact]
    public void UnIdentifiantNulEstTeinte()
    {
        Assert.True(RockLooks.Tinted(null));
        Assert.Equal(RockLooks.Tint, RockLooks.TintFor(null));
    }

    [Fact]
    public void LesRochersPosesParLeCodeSontTeintes()
    {
        string view = Game("SpaceView.cs"), cells = Game("CellStreamView.cs"), rebuilds = Game("SpaceView.Rebuilds.cs");
        // Obstacles « bloc… » / « pierreseuil… », rangées, second rang et blocs tombés de la carrière.
        Assert.Contains("RockLook(rock);", view);
        Assert.Contains("RockLook(small);", view);
        Assert.Contains("RockLook(block);", view);
        // Cases.
        Assert.Contains("RockLook(rock.Id, cellRock);", cells);
        // Les gravats gardent leur teinte (une seule).
        Assert.Contains("RuinLook(rock);", rebuilds);
        Assert.DoesNotContain("RockLook(rock);", rebuilds);
    }

    [Fact]
    public void LeKitDeLaValleeDitPourquoiIlSeRetire()
    {
        string kit = Game("SpaceView.Vallee.cs"), cells = Game("CellStreamView.cs");
        Assert.Contains("ValleyWarned", kit);
        Assert.Contains("Resources.Load<GameObject>(", kit);
        Assert.Contains("Debug.LogWarning(", kit);
        Assert.Contains("ValleyFallback(o.Id,", kit);
        Assert.Contains("ValleyFallback(", cells);
    }

    [Fact]
    public void LesCachesDuKitValleeSontOublies()
    {
        string cave = Game("SpaceView.Cave.cs"), kit = Game("SpaceView.Vallee.cs");
        Assert.Contains("ForgetValley();", cave);
        foreach (string cache in new[] { "ValleyPieces.Clear();", "ValleyShapes.Clear();", "ValleyWarned.Clear();", "ValleyFallbacks.Clear();", "_valleyLayout = null;", "_valleyMap = null;" })
            Assert.Contains(cache, kit);
    }
}
