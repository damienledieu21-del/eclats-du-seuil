using EdS.Runtime;

namespace EdS.Data.Tests;

/// <summary>
/// V3.03 (chargement par zone, accord de Damien du 4 décembre 2026) : étagères du catalogue de style (<see cref="StyleShelves"/>) ; les
/// recherches du catalogue lisent une étagère au premier usage (lecture du code Unity).
/// </summary>
[Trait("Category", "Runtime")]
public sealed class V303ChargementParZoneTests
{
    private static string Script(string folder, string name) =>
        File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", folder, name));

    [Fact]
    public void Familles_rangees()
    {
        Assert.Equal(new[] { "Wave5", "Buildings", "Furniture", "LotC", "OwnDecor", "ItemIcons", "Feasts", "Caravans", "Corruption" }, StyleShelves.Families);
        Assert.Equal(StyleShelves.Families.Count, StyleShelves.Families.Distinct().Count());
        Assert.True(StyleShelves.IsShelved("Wave5"));
        Assert.False(StyleShelves.IsShelved("AtelierTrees"));   // la première zone en a besoin
        Assert.False(StyleShelves.IsShelved("wave5"));
        Assert.False(StyleShelves.IsShelved(null!));
    }

    [Fact]
    public void Chemin_d_une_etagere()
    {
        Assert.Equal("EdsEtageres/Wave5/12", StyleShelves.Path("Wave5", 12));
        Assert.Equal("EdsEtageres/LotC/0", StyleShelves.Path("LotC", 0));
        Assert.Throws<ArgumentException>(() => StyleShelves.Path("Humans", 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => StyleShelves.Path("Wave5", -1));
    }

    [Fact]
    public void Chaque_famille_est_un_champ_du_catalogue_lu_par_une_recherche()
    {
        string catalog = Script("Game", "StyleCatalog.cs");
        foreach (string family in StyleShelves.Families)
            Assert.Matches(@"public [A-Za-z0-9]+\[\] " + family + @" = new", catalog);
        // Les éléments rangés ont leur numéro d'étagère, et les recherches lisent l'étagère au premier usage.
        foreach (string look in new[] { "BuildingLook", "InteriorLook", "Wave5Look", "ItemIconLook" })
        {
            int at = catalog.IndexOf("public sealed class " + look, StringComparison.Ordinal);
            Assert.True(at >= 0, look);
            Assert.Contains("[HideInInspector] public int Shelf = -1;", catalog.Substring(at, 400), StringComparison.Ordinal);
        }
        foreach (string family in new[] { "Wave5", "Buildings", "Furniture", "ItemIcons" })
            Assert.Contains("Stocked(", catalog, StringComparison.Ordinal);
        Assert.Contains("Stocked(w, nameof(Wave5), w.Shelf, () => w.Model != null)", catalog, StringComparison.Ordinal);
        Assert.Contains("Stocked(chosen, nameof(Furniture), chosen.Shelf, () => chosen.Model != null)", catalog, StringComparison.Ordinal);
        Assert.Contains("Stocked(i, nameof(ItemIcons), i.Shelf, () => i.Icon != null)", catalog, StringComparison.Ordinal);
        foreach (string family in new[] { "LotC", "Feasts", "Caravans", "Corruption" })
            Assert.Contains("Named(" + family + ", nameof(" + family + "),", catalog, StringComparison.Ordinal);
        Assert.Contains("StyleShelf.Model(OwnDecor, nameof(OwnDecor), i)", catalog, StringComparison.Ordinal);
    }

    [Fact]
    public void Construction_avec_etageres_et_original_remis()
    {
        string build = Script("Editor", "EdsPcBuild.cs"), shelves = Script("Editor", "EdsShelves.cs");
        int shelve = build.IndexOf("EdsShelves.Shelve();", StringComparison.Ordinal), player = build.IndexOf("BuildPipeline.BuildPlayer(", StringComparison.Ordinal);
        int restore = build.IndexOf("EdsShelves.Restore();", StringComparison.Ordinal), fin = build.IndexOf("finally", StringComparison.Ordinal);
        Assert.True(shelve > 0 && shelve < player && player < fin && fin < restore);
        // Relecture indépendante de la PR #320 : le rangement est dans le try (une erreur en rangeant remet aussi l'original) ; pas de remise
        // pendant une construction.
        int tryAt = build.LastIndexOf("try", shelve, StringComparison.Ordinal);
        Assert.True(tryAt > 0 && build.IndexOf("finally", tryAt, StringComparison.Ordinal) == fin);
        Assert.Contains("!BuildPipeline.isBuildingPlayer && AssetDatabase.LoadAssetAtPath<StyleCatalog>(Parked) != null", shelves, StringComparison.Ordinal);
        Assert.Contains("UnityEngine.Object.Instantiate(original)", shelves, StringComparison.Ordinal);   // l'original n'est jamais modifié
        Assert.Contains("[InitializeOnLoad]", shelves, StringComparison.Ordinal);   // remis à l'ouverture après une construction interrompue
    }

    [Fact]
    public void Etageres_lues_d_avance_avant_les_objets_du_jeu()
    {
        string game = Script("Game", "EdsGame.cs"), shelf = Script("Game", "StyleShelf.cs"), catalog = Script("Game", "StyleCatalog.cs");
        int begin = game.IndexOf("StyleCatalog.BeginLoad();", StringComparison.Ordinal);
        int preload = game.IndexOf("StyleShelf.Preload();", StringComparison.Ordinal);
        int all = game.IndexOf("StyleShelf.PreloadAll(StyleCatalog.Loaded)", StringComparison.Ordinal);
        int wait = game.IndexOf("while (!StyleShelf.AheadDone) yield return null;", StringComparison.Ordinal);
        int objects = game.IndexOf("_camera = CameraRig.Create()", StringComparison.Ordinal);   // V3.03 (10/n) : un objet du jeu par image
        Assert.True(begin > 0 && preload > begin && all > preload && wait > all && objects > wait);
        Assert.Contains("StyleShelf.SaveUsed();", game, StringComparison.Ordinal);
        // Revue Codex de la PR #320 (P2) : les demandes de PreloadAll ne sont gardées dans la liste que si elles ont servi.
        Assert.Contains("if (Listed.Contains(known.Key) && !Used.Contains(known.Key)", shelf, StringComparison.Ordinal);
        Assert.Contains("Listed.Add(path);", shelf, StringComparison.Ordinal);
        // Revue Codex de la PR #320 (2e tour) : liste gardée aussi après une zone montée plus tard et en quittant.
        Assert.Contains("if (_ready) StyleShelf.SaveUsed();", game, StringComparison.Ordinal);
        Assert.Contains("StyleShelf.SaveUsed(true);", game, StringComparison.Ordinal);
        // Pas de lecture immédiate de l'interface tant que des étagères sont en route (elle les attendrait toutes).
        Assert.Contains("public static bool Pending => (_pending != null && !_pending.isDone) || !StyleShelf.AheadDone;", catalog, StringComparison.Ordinal);
        Assert.Contains("if (Application.isEditor || Ahead.Count > 0) return 0;", shelf, StringComparison.Ordinal);
        Assert.Contains("if (catalog == null || Application.isEditor || Ahead.Count > 0) return 0;", shelf, StringComparison.Ordinal);
    }

    [Fact]
    public void Releve_des_shaders_hors_du_dossier_efface_a_chaque_construction()
    {
        string warm = Script("Editor", "EdsShaderWarmup.cs"), build = Script("Editor", "EdsBuildShaders.cs");
        Assert.Contains("private const string Folder = \"Assets/EdS/Resources\";", build, StringComparison.Ordinal);
        Assert.Contains("private const string Folder = EdS.Game.Editor.EdsStyle.CatalogFolder;", warm, StringComparison.Ordinal);
    }
}

/// <summary>V3.03 (8/n) : herbe gardée sur le disque (<see cref="GrassFile"/>).</summary>
[Trait("Category", "Runtime")]
public sealed class V303HerbeTests
{
    private static List<GrassCellData> Sample() => new()
    {
        new GrassCellData { Center = new[] { 1f, 2f, 3f }, Bounds = new[] { 1f, 2.6f, 3f, 10f, 12f, 10f }, Flowers = false,
            Items = Enumerable.Range(0, 32).Select(i => i * 0.5f).ToArray() },
        new GrassCellData { Center = new[] { -4f, 0f, 9f }, Bounds = new[] { -4f, 0.6f, 9f, 10f, 12f, 10f }, Flowers = true, Items = new float[16] },
    };

    [Fact]
    public void Aller_retour_exact()
    {
        byte[] data = GrassFile.Write("guid|herbe", Sample());
        Assert.True(GrassFile.TryRead(data, "guid|herbe", out List<GrassCellData>? cells));
        Assert.Equal(2, cells.Count);
        Assert.Equal(Sample()[0].Items, cells[0].Items);
        Assert.Equal(Sample()[1].Bounds, cells[1].Bounds);
        Assert.True(cells[1].Flowers);
        Assert.Equal(data, GrassFile.Write("guid|herbe", cells));
    }

    [Fact]
    public void Refus()
    {
        byte[] data = GrassFile.Write("k", Sample());
        Assert.False(GrassFile.TryRead(data, "autre", out _));
        for (int cut = 0; cut < data.Length; cut += 5)
            Assert.False(GrassFile.TryRead(data.Take(cut).ToArray(), "k", out _));
        Assert.False(GrassFile.TryRead(data.Concat(new byte[] { 1 }).ToArray(), "k", out _));
        var bad = Sample();
        bad[0].Items[3] = float.PositiveInfinity;
        Assert.False(GrassFile.TryRead(GrassFile.Write("k", bad), "k", out _));
        Assert.Throws<ArgumentException>(() => GrassFile.Write("k", new[] { new GrassCellData { Items = new float[15] } }));
        Assert.Throws<ArgumentException>(() => GrassFile.Write("", Sample()));
        Assert.Matches("^herbe-[0-9a-f]{16}\\.bin$", GrassFile.FileName("k"));
    }
}
