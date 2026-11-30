namespace EdS.Data.Tests;

/// <summary>Essai du 30 novembre 2026, point 13 : l'arbre des éclats s'ouvre dans le cadre du Bastion, et « Fermer » ne déborde plus.</summary>
[Trait("Category", "Runtime")]
public class V281ArbreTests
{
    private static string View =>
        File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "TalentTreeView.cs")).Replace("\r\n", "\n");

    [Fact]
    public void L_arbre_est_pose_dans_le_panneau_du_Bastion()
    {
        string v = View;
        Assert.Contains("UiKit.Raw(root, \"Table\", UiV21Art.TableTexture, Color.white)", v, StringComparison.Ordinal);
        Assert.Contains("UiKit.WindowSprite()", v, StringComparison.Ordinal);
        Assert.Contains("_content = UiKit.Node(_panel, \"Contenu\");", v, StringComparison.Ordinal);
        Assert.Contains("bastion.Value = \"Le Bastion\";", v, StringComparison.Ordinal);
        Assert.DoesNotContain("\"Voile\"", v, StringComparison.Ordinal);
    }

    [Fact]
    public void Fermer_reste_dans_le_panneau()
    {
        string v = View;
        // Même place que dans le livre : aligné à droite, à 1440 de 1500.
        Assert.Contains("UiKit.Place(_close.Rect, new Vector2(1440f, 106f), new Vector2(300f, 24f), new Vector2(1f, 0.5f));", v, StringComparison.Ordinal);
        Assert.Contains("PanelWidth = 1500f", v, StringComparison.Ordinal);
        // Les éclats, réduits, tiennent dans le panneau : 3 colonnes (écart de 560 + 520 de large) × échelle < 1500 − marges.
        const float scale = 0.74f;
        Assert.True((2 * 560f + 520f) * scale < 1500f - 80f);
        Assert.Contains("ContentScale = 0.74f", v, StringComparison.Ordinal);
        // Marge basse : les boutons (fin à y = 1063 dans le contenu) restent à plus de 25 px du bord du panneau (880), contenu centré à 462.
        Assert.True(462f + (1063f - 540f) * scale < 880f - 25f);
        Assert.Contains("UiKit.Pointer(closeHit).Left = () => _result = Result.Cancelled;", v, StringComparison.Ordinal);
    }
}
