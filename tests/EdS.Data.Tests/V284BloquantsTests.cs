namespace EdS.Data.Tests;

/// <summary>
/// Essai complet du 1er décembre 2026 : défauts bloquants. Bouclier de repli en bois et fer (au lieu d'un rectangle beige) ; la touche F
/// annonce le PNJ qu'une quête attend, tout proche, avant de passer une porte (tutoriel : Odile près de la porte du moulin).
/// </summary>
[Trait("Category", "Runtime")]
public class V284BloquantsTests
{
    private static string Read(params string[] parts) =>
        File.ReadAllText(Path.Combine(new[] { Lot93UnityPackageTests.Root }.Concat(parts).ToArray())).Replace("\r\n", "\n");

    [Fact]
    public void Bouclier_de_repli_en_bois_et_fer()
    {
        string gear = Read("unity", "Assets", "EdS", "Game", "GearLook.cs");
        Assert.Contains("Color face = Plain(rarity) ? ShieldWood :", gear, StringComparison.Ordinal);   // V3.24.4 : commun et sans apparence héroïque
        Assert.Contains("Shape(\"Écu · cerclage\"", gear, StringComparison.Ordinal);
        Assert.Contains("Shape(\"Umbo\"", gear, StringComparison.Ordinal);
        Assert.DoesNotContain("Color face = Color.Lerp(new Color(0.45f, 0.3f, 0.18f)", gear, StringComparison.Ordinal);
    }

    [Fact]
    public void F_annonce_le_PNJ_attendu_avant_la_porte()
    {
        string session = Read("src", "EdS.Runtime", "AdventureSession.cs");
        int talk = session.IndexOf("if (DoorInReach != null && QuestNpcNearby is Npc wanted)", StringComparison.Ordinal);
        int door = session.IndexOf("if (DoorInReach != null) return UseDoor();", StringComparison.Ordinal);
        Assert.True(talk > 0 && talk < door);
        // V3.14.3 : la quête montrée sous la petite carte (la suivie, sinon la première principale en cours), plus seulement la suivie.
        Assert.Contains("if (n.Id == _closerSaidFor || n.Id != awaited) continue;", session, StringComparison.Ordinal);
        string fr = Read("data", "v0", "world", "texts", "fr.json");
        Assert.Contains("\"text.ui.talk.closer\": \"Approche-toi encore {0} pour lui parler.\"", fr, StringComparison.Ordinal);   // V2.95 : « de »/« d' » dans {0}
        Assert.Contains("\"text.ui.talk.closer_hint\": \"F : approche-toi {0} pour lui parler\"", fr, StringComparison.Ordinal);
    }
}
