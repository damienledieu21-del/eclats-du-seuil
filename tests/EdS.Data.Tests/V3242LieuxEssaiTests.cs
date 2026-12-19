using System.Text;
using EdS.Data.Chronicle;
using EdS.Runtime;
using EdS.Tools.Saves;
using EdS.World;

namespace EdS.Data.Tests;

/// <summary>
/// V3.24.2 (« les Vallons se souviennent de toi ») : côté jeu, sans Unity : les lieux d'essai (« chronique », « tour-du-hameau »,
/// « revanche-parjure », « revanche-carriere ») fabriqués par l'outil et chargés dans une vraie aventure ; la touche d'action au panneau ouvre
/// la chronique (lignes datées ou « avant que l'on tienne la chronique ») ; la clé du décor des souvenirs (traces, tour).
/// </summary>
[Trait("Category", "World")]
public class V3242LieuxEssaiTests
{
    private static readonly string Data = Path.Combine(AppContext.BaseDirectory, "data", "v0");
    private static readonly string Scenarios = Path.Combine(AppContext.BaseDirectory, "scenarios");

    private static AdventureSession Open(string lieu)
    {
        string folder = Path.Combine(Path.GetTempPath(), "eds_v3242_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "essai.json");
        File.WriteAllText(path, EssaiSave.Build(Data, Scenarios, lieu).Text, new UTF8Encoding(false));
        AdventureSession a = AdventureSession.Load(Data, Scenarios, path);
        a.Advance(0.1);
        return a;
    }

    [Fact]
    public void Les_quatre_lieux_sont_dans_l_aide()
    {
        foreach (string id in new[] { "chronique", "tour-du-hameau", "revanche-parjure", "revanche-carriere" })
        {
            Assert.Contains(EssaiSave.Places, p => p.Id == id);
            Assert.Contains(id, EssaiSave.Usage, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Chronique_lue_au_panneau_avec_la_touche_d_action()
    {
        AdventureSession a = Open("chronique");
        Assert.True(a.ChronicleBoardInReach);
        Assert.False(a.ChronicleOpen);
        Assert.True(a.Interact());
        Assert.True(a.ChronicleOpen);
        IReadOnlyList<ChronicleLine> lines = a.ChronicleShownLines;
        Assert.NotEmpty(lines);
        Assert.Contains(lines, l => l.Text.Contains("Mâchefer", StringComparison.Ordinal) && l.Text.StartsWith("Avant que l'on tienne la chronique", StringComparison.Ordinal));
        Assert.Equal("Chronique du Bourg d'Aube", a.ChronicleTitle);
        a.CloseChronicle();
        Assert.False(a.ChronicleOpen);
        // Loin du panneau : rien à lire.
        Assert.False(Open("tour-du-hameau").ReadChronicle());
    }

    [Fact]
    public void Exil_la_tour_debout_et_son_guetteur()
    {
        AdventureSession a = Open("tour-du-hameau");
        Assert.Equal(RebuildPhase.Rebuilt, a.World.RebuildPhaseOf(AdventureSession.TowerSite));
        Assert.False(a.World.NpcAway(a.World.Narrative!.Book.Npc("npc.v3242.guetteur_hameau")));
        Assert.Contains("|tour:2:0", a.ChronicleDecorKey, StringComparison.Ordinal);
        Assert.DoesNotContain("feux_de_la_bande", a.ChronicleDecorKey, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("revanche-parjure")]
    [InlineData("revanche-carriere")]
    public void Juge_Josse_offre_la_revanche_et_les_feux_brulent(string lieu)
    {
        AdventureSession a = Open(lieu);
        Assert.True(a.World.Narrative!.IsOpen("quest.v3242.revanche_de_la_bande"));
        Assert.Contains("feux_de_la_bande", a.ChronicleDecorKey, StringComparison.Ordinal);
        Assert.False(a.World.RebuildOpen(AdventureSession.TowerSite));
        Assert.True(a.World.EventAllowed(a.World.Definition!.Events.Single(e => e.Id == "revanche_de_la_bande")));
    }
}
