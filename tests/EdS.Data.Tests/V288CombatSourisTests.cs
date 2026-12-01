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
        // Au doigt (ou F8), les boutons tactiles le font déjà ; menu des compagnons ouvert, les clics lui vont ; en vue libre, le curseur est
        // verrouillé au centre (relecture indépendante de la PR #302) : le clic ne compte que curseur visible.
        Assert.Contains("if (!_touch.Active && !_freeLook && !companionMenu && Input.GetMouseButtonDown(0) && MouseShard() is int shard && shard >= 0)", game, StringComparison.Ordinal);
        // Un clic sur un éclat ne reprend pas le curseur (sinon il est caché aussitôt et les clics suivants tombent au centre).
        Assert.Contains("else if (_cursorReleased && !covered && Input.GetMouseButtonDown(0) && MouseShard() < 0) _cursorReleased = false;", game, StringComparison.Ordinal);
        Assert.Contains("int place = shard == 6 ? RealtimeCombat.UltimateSlot : shard;", game, StringComparison.Ordinal);
        Assert.Contains("if (_combat.UseSlot(place)) StrikeSlot(place);", game, StringComparison.Ordinal);
        Assert.Contains("if (node == null || !node.gameObject.activeInHierarchy) continue;", hud, StringComparison.Ordinal);
        Assert.Contains("leather.raycastTarget = true;", hud, StringComparison.Ordinal);   // revue Codex : la caméra ne tourne pas sur ce clic
    }
}
