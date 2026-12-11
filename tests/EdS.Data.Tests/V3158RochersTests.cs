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

    /// <summary>Le texte de la méthode qui commence à <paramref name="signature"/>, jusqu'à la signature suivante de même retrait.</summary>
    private static string Body(string code, string signature)
    {
        int at = code.IndexOf(signature, StringComparison.Ordinal);
        Assert.True(at >= 0, signature);
        int end = code.IndexOf("\n        private ", at + signature.Length, StringComparison.Ordinal);
        int end2 = code.IndexOf("\n        internal ", at + signature.Length, StringComparison.Ordinal);
        int stop = new[] { end, end2 }.Where(i => i > 0).DefaultIfEmpty(code.Length).Min();
        return code.Substring(at, stop - at);
    }

    private static int Count(string text, string part) => System.Text.RegularExpressions.Regex.Matches(text, System.Text.RegularExpressions.Regex.Escape(part)).Count;

    [Fact]
    public void ChaqueSiteDeRocherEstTeinte()
    {
        string view = Game("SpaceView.cs"), cells = Game("CellStreamView.cs"), rebuilds = Game("SpaceView.Rebuilds.cs");
        // Obstacles « bloc… » / « pierreseuil… » : le rocher posé sur l'emprise est teinté avant d'être déclaré occulteur.
        string shape = Body(view, "private void ObstacleShape(SpaceObstacle obstacle)");
        int pose = shape.IndexOf("GameObject rock = StyleLook.Decor(_root.transform, StyleSlot.Rock, id,", StringComparison.Ordinal);
        Assert.True(pose > 0);
        Assert.True(shape.IndexOf("RockLook(rock);", pose, StringComparison.Ordinal) > pose);
        Assert.True(shape.IndexOf("RockLook(rock);", pose, StringComparison.Ordinal) < shape.IndexOf("AddModelOccluders(rock);", pose, StringComparison.Ordinal));
        // Carrière : rocher, second rang, bloc tombé, chacun teinté avant son occulteur.
        string quarry = Body(view, "private bool QuarryFace(");
        Assert.Equal(3, Count(quarry, "StyleLook.Decor(_root.transform, StyleSlot.Rock,"));
        foreach (string name in new[] { "rock", "small", "block" })
        {
            int look = quarry.IndexOf("RockLook(" + name + ");", StringComparison.Ordinal);
            Assert.True(look > 0, name);
            Assert.True(look < quarry.IndexOf("AddModelOccluders(" + name + ");", StringComparison.Ordinal), name);
        }
        Assert.Equal(3, Count(quarry, "RockLook("));
        // Cases : le rocher posé est teinté avec son identifiant.
        int cell = cells.IndexOf("StyleLook.Decor(root.transform, StyleSlot.Rock, rock.Id,", StringComparison.Ordinal);
        Assert.True(cell > 0);
        Assert.True(cells.IndexOf("RockLook(rock.Id, cellRock);", cell, StringComparison.Ordinal) > cell);
        Assert.Equal(1, Count(cells, "StyleSlot.Rock"));
        // Les gravats gardent leur seule teinte.
        Assert.Contains("RuinLook(rock);", rebuilds);
        Assert.DoesNotContain("RockLook(rock);", rebuilds);
        // Une seule source des teintes : les gravats lisent RockLooks.RuinTint, les rochers RockLooks.
        Assert.Contains("RuinTint = RockColor(RockLooks.RuinTint);", rebuilds);
        Assert.Contains("RockColor(RockLooks.TintFor(null))", rebuilds);
        Assert.DoesNotContain("new Color(0.62f, 0.6f, 0.56f)", rebuilds);
    }

    [Fact]
    public void RetintCherchePuisCopieUneFoisParMatiere()
    {
        string look = Game("StyleLook.cs");
        string body = Body(look, "internal static void Retint(");
        int cache = body.IndexOf("cache.TryGetValue(source, out Material tinted)", StringComparison.Ordinal);
        int copy = body.IndexOf("new Material(source)", StringComparison.Ordinal);
        Assert.True(cache > 0 && copy > cache, "le cache par matière d'origine est lu avant la copie");
        Assert.Contains("cache[source] = tinted;", body);
        Assert.Equal(1, Count(body, "new Material("));
    }

    [Fact]
    public void RetintTeintAussiLesRendusInactifs()
    {
        // Codex (PR #360) : CellStreamView prépare le décor d'une case sous une racine désactivée.
        string body = Body(Game("StyleLook.cs"), "internal static void Retint(");
        Assert.Contains("GetComponentsInChildren<Renderer>(true)", body);
        Assert.DoesNotContain("GetComponentsInChildren<Renderer>()", body);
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
