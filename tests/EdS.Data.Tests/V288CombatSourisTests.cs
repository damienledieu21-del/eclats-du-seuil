namespace EdS.Data.Tests;

/// <summary>
/// V2.88 (essai joué du 1er décembre 2026, défaut 15 : « compétences 1 à 4 et clic sans effet ») : à la souris, un clic sur un éclat de
/// compétence la lance, comme sa touche ; une place vide (éclat caché) ne répond pas.
/// </summary>
[Trait("Category", "Runtime")]
public sealed class V288CombatSourisTests
{
    private static string Script(string name) => File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", name));

    [Fact]
    public void Un_clic_sur_un_eclat_lance_sa_competence()
    {
        string game = Script("EdsGame.cs"), hud = Script("HudView.cs");
        Assert.Contains("Input.GetMouseButtonDown(0) && _hud != null && _hud.ShardAt(", game, StringComparison.Ordinal);
        Assert.Contains("int place = shard == 6 ? RealtimeCombat.UltimateSlot : shard;", game, StringComparison.Ordinal);
        Assert.Contains("if (_combat.UseSlot(place)) StrikeSlot(place);", game, StringComparison.Ordinal);
        Assert.Contains("if (node == null || !node.gameObject.activeInHierarchy) continue;", hud, StringComparison.Ordinal);
    }
}
