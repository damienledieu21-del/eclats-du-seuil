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
        Assert.Contains("UnityEngine.Object.Instantiate(original)", shelves, StringComparison.Ordinal);   // l'original n'est jamais modifié
        Assert.Contains("[InitializeOnLoad]", shelves, StringComparison.Ordinal);   // remis à l'ouverture après une construction interrompue
    }
}
