using System.Text.Json;
using EdS.Data.Homes;
using EdS.Data.Saves;
using EdS.Data.Zones;
using EdS.Runtime;

namespace EdS.Data.Tests;

/// <summary>
/// V3.24.10 (décision de Damien du 21 décembre 2026, 21 h 16) : le meuble « Cadre des Vallons » a son propre modèle, généré par Tripo
/// (<see cref="HomeModels"/>, <c>Resources/Maison</c>, 45 crédits au plus), avec repli sur le socle des trophées. Affichage seulement :
/// aucune règle, donnée, sauvegarde ni journal ne change.
/// </summary>
[Trait("Category", "World")]
public class V32410CadreVallonsTests
{
    private const string Item = "item.meuble_cadre_des_vallons", Piece = "meuble_cadre_des_vallons";

    private static string Root(params string[] parts) => Path.Combine(new[] { Lot93UnityPackageTests.Root }.Concat(parts).ToArray());

    [Fact]
    public void Le_cadre_a_son_modele_et_garde_son_repli()
    {
        Assert.Equal("cadre_des_vallons", HomeModels.Of(Item));
        Assert.Null(HomeModels.Of(null));
        Assert.Null(HomeModels.Of("item.trophee_brisaille"));   // les trophées gardent leur socle
        HomeBook book = MaisonContenuTests.Shipped.Value;
        // Le seul meuble de la maison à modèle propre ; chacun garde son modèle du catalogue en repli.
        Assert.Equal(Piece, Assert.Single(book.Furniture, f => HomeModels.Of(f.Item) != null).Id);
        ZoneDefinition home = MaisonContenuTests.Linked.Value.Zones.Single(z => z.Id == book.Interior);
        var saved = new SavedHome(0, placed: new[] { new SavedPiece(Piece, 0, 0, 0), new SavedPiece("meuble_lit", 4, 4, 0) });
        IReadOnlyList<HomePieceLook> looks = HomeLook.Pieces(book, saved, home);
        Assert.Equal((HomeModels.ValleyFrame, "C_BU_GS_A08", false), (looks[0].Own, looks[0].Model, looks[0].Feast));
        Assert.Null(looks[1].Own);
        // Le tableau des contrats de la guilde n'est pas touché.
        Assert.False(LotCModels.Find("C_IN1_G0_03")!.Linked);
        // Il tient dans l'emprise du catalogue (1 m × 0,25 m), presque sur toute sa largeur.
        Assert.Equal((1.0, 0.25), (looks[0].Width, looks[0].Depth));
        Assert.InRange(HomeModels.ValleyFrameSize.Width, 0.8 * looks[0].Width, looks[0].Width);
        Assert.InRange(HomeModels.ValleyFrameSize.Depth, 0.05, looks[0].Depth);
        // Nom du modèle d'un fichier (étape « Préparer l'essai de style »).
        Assert.Equal("cadre_des_vallons", HomeModels.NameOf("Assets/EdS/Modeles/Resources/Maison/cadre_des_vallons.fbx"));
        Assert.Equal("cadre_des_vallons", HomeModels.NameOf("Assets\\EdS\\Modeles\\Resources\\Maison\\cadre_des_vallons.FBX"));
        Assert.Null(HomeModels.NameOf("Assets/EdS/Modeles/Resources/Maison/autre.fbx"));
        Assert.Null(HomeModels.NameOf("Assets/EdS/Modeles/Resources/Lac/cadre_des_vallons.fbx"));
        Assert.Null(HomeModels.NameOf("Assets/EdS/Modeles/Resources/Maison/sous/cadre_des_vallons.fbx"));
        Assert.Null(HomeModels.NameOf("Assets/EdS/Modeles/Resources/Maison/cadre_des_vallons_couleur.jpg"));
        Assert.Null(HomeModels.NameOf(null));
    }

    [Fact]
    public void Modele_de_Tripo_range_mesure_et_paye_sous_le_plafond()
    {
        Assert.EndsWith("Resources/" + HomeModels.Folder.TrimEnd('/'), HomeModels.AssetFolder);
        string folder = Root(new[] { "unity" }.Concat(HomeModels.AssetFolder.Split('/')).ToArray());
        string model = HomeModels.ValleyFrame;
        long fbx = new FileInfo(Path.Combine(folder, model + ".fbx")).Length;
        byte[] jpg = File.ReadAllBytes(Path.Combine(folder, model + "_couleur.jpg"));
        byte[] png = File.ReadAllBytes(Path.Combine(folder, model + "_normale.png"));
        Assert.True(fbx > 10_000);
        Assert.True(jpg.Length > 10_000 && jpg[0] == 0xFF && jpg[1] == 0xD8);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png.Take(4));
        Assert.Equal(512, (png[16] << 24) | (png[17] << 16) | (png[18] << 8) | png[19]);
        Assert.True(fbx + jpg.Length + png.Length < 2_000_000, "taille raisonnable");
        Assert.Equal(new[] { model + ".fbx", model + "_couleur.jpg", model + "_normale.png" },
            Directory.GetFiles(folder).Select(Path.GetFileName).Where(f => !f!.EndsWith(".meta", StringComparison.Ordinal)).OrderBy(f => f, StringComparer.Ordinal));
        using JsonDocument sheets = JsonDocument.Parse(File.ReadAllText(Root("scripts", "atelier", "cadre", "modeles.json")));
        using JsonDocument measures = JsonDocument.Parse(File.ReadAllText(Root("scripts", "atelier", "cadre", "mesures.json")));
        using JsonDocument spent = JsonDocument.Parse(File.ReadAllText(Root("scripts", "atelier", "cadre", "depenses.json")));
        JsonElement sheet = sheets.RootElement.GetProperty("modeles").EnumerateArray().Single();
        Assert.Equal(model, sheet.GetProperty("nom").GetString());
        Assert.True(sheet.GetProperty("description").GetString()!.Length + 1 + sheets.RootElement.GetProperty("style").GetString()!.Length <= 1024);
        double[] size = measures.RootElement.GetProperty(model).GetProperty("taille").EnumerateArray().Select(v => v.GetDouble()).ToArray();
        Assert.Equal(new[] { HomeModels.ValleyFrameSize.Width, HomeModels.ValleyFrameSize.Depth, HomeModels.ValleyFrameSize.Height }, size);
        Assert.True(measures.RootElement.GetProperty(model).GetProperty("triangles").GetInt32() <= 10_000);
        // Plafond strict de la décision de Damien, reprises comprises.
        int total = spent.RootElement.GetProperty("total").GetInt32();
        Assert.Equal(total, spent.RootElement.GetProperty("taches").EnumerateArray().Sum(t => t.GetProperty("credits").GetInt32()));
        Assert.Equal(45, spent.RootElement.GetProperty("plafond").GetInt32());
        Assert.InRange(total, 1, 45);
        Assert.Contains("PLAFOND = 45 ", File.ReadAllText(Root("scripts", "atelier", "cadre", "tripo_cadre.py")), StringComparison.Ordinal);
        foreach (string file in Directory.GetFiles(Root("scripts", "atelier", "cadre")))
            Assert.DoesNotContain("tsk_", File.ReadAllText(file));   // aucune clé dans le dépôt
    }

    [Fact]
    public void Branche_dans_unity()
    {
        string Unity(string dir, string file) => File.ReadAllText(Root("unity", "Assets", "EdS", dir, file));
        string home = Unity("Game", "SpaceView.Home.cs"), editor = Unity("Editor", "EdsStyle.cs"), construction = Unity("Editor", "EdsStyle.Construction.cs");
        // Le modèle propre d'abord, seulement s'il a sa matière ; sinon le modèle du catalogue, comme avant ; l'aperçu de pose aussi.
        Assert.Contains("Dressed(Resources.Load<GameObject>(HomeModels.Folder + name))", home, StringComparison.Ordinal);
        int own = home.IndexOf("LotCLook.PlaceOwn(own, parent, p.Own, p.Piece, at, (float)p.Yaw)", StringComparison.Ordinal);
        Assert.True(own > 0 && own < home.IndexOf("LotCLook.Place(parent, p.Model, p.Piece, at, (float)p.Yaw)", StringComparison.Ordinal));
        Assert.Contains("0, 0, g.Look.Own);", home, StringComparison.Ordinal);
        Assert.Contains("HomeOwnModels.Clear();", Unity("Game", "SpaceView.Cave.cs"), StringComparison.Ordinal);
        // Matière posée par « Préparer l'essai de style » et avant chaque construction.
        Assert.Contains("HomePieces(notes);", editor, StringComparison.Ordinal);
        Assert.Contains("new BuildKit(\"Meubles de la maison\", HomeModels.AssetFolder, HomePieces)", construction, StringComparison.Ordinal);
    }
}
