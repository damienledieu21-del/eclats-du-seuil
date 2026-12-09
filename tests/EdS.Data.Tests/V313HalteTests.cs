using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Runtime;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.13 (défaut 1 de l'essai joué du 9 décembre 2026, soir : 12,8 s d'écran de chargement au voyage qui suivait la pose de la ferrure,
/// le sol de la nouvelle carte calculé pendant le chargement) : la porte du moulin ouverte au registre, la carte de la session suivante est
/// connue d'avance (<see cref="AdventureSession.HaltMap"/>) : c'est bien celle de la halte ; le jeu prépare son sol pendant qu'on joue.
/// </summary>
[Trait("Category", "World")]
public sealed class V313HalteTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v313h_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private static string Game(string file) => File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", file));

    [Fact]
    public void La_carte_de_la_halte_est_connue_des_que_la_porte_s_ouvre()
    {
        var progression = ProgressionJsonReader.ReadFile(ProgressionJsonReader.PathIn(DataDirectory), ShippedData).Progression!;
        SavedCharacter hero = PlayerCharacters.Create(AdventureSession.PlayerId, AdventureSession.PlayerClass, progression);
        string save = Path.Combine(_folder, "partie", "sauvegarde.json");
        Directory.CreateDirectory(Path.GetDirectoryName(save)!);
        SaveStore.Write(save, new WorldSave("zone.vallons", 0, 0, Array.Empty<string>(), hero));
        AdventureSession a = AdventureSession.Load(DataDirectory, Path.Combine(AppContext.BaseDirectory, "scenarios"), save);
        a.Advance(0.05);
        Assert.False(a.PassageAwaitsHalt);
        string before = a.Map.Signature;
        // Ce que fait la réponse de Maëlle (« pose-la sur la porte du moulin ») : le passage entre au registre, l'obstacle reste.
        Assert.True(a.World.OpenPassage("moulin"));
        Assert.True(a.PassageAwaitsHalt);
        Assert.Equal(before, a.Map.Signature);
        int opened = a.Opened;
        AdventureMap next = a.HaltMap()!;
        Assert.NotEqual(before, next.Signature);
        // Rien ne change dans l'aventure (relecture indépendante) : même session, même carte ; la halte s'ouvrira au dernier point sûr.
        Assert.Equal((opened, before), (a.Opened, a.Map.Signature));
        Assert.Equal((-18.0, -12.0), a.HaltPoint());
        Assert.True(a.Rest());
        Assert.False(a.PassageAwaitsHalt);
        Assert.Equal(next.Signature, a.Map.Signature);
    }

    [Fact]
    public void Un_passage_ouvert_loin_du_secteur_compte_aussi()
    {
        // Revue Codex de la PR #343 (P2) : un passage loin du secteur simulé (le pont effondré, à l'est) est dans l'aire entière de la carte.
        var progression = ProgressionJsonReader.ReadFile(ProgressionJsonReader.PathIn(DataDirectory), ShippedData).Progression!;
        SavedCharacter hero = PlayerCharacters.Create(AdventureSession.PlayerId, AdventureSession.PlayerClass, progression);
        string save = Path.Combine(_folder, "loin", "sauvegarde.json");
        Directory.CreateDirectory(Path.GetDirectoryName(save)!);
        SaveStore.Write(save, new WorldSave("zone.vallons", 0, 0, Array.Empty<string>(), hero));
        AdventureSession a = AdventureSession.Load(DataDirectory, Path.Combine(AppContext.BaseDirectory, "scenarios"), save);
        a.Advance(0.05);
        Assert.DoesNotContain(a.World.Zone.Setup.Space!.Obstacles, o => o.Id == "ravin_pont_effondre_passage");
        Assert.False(a.PassageAwaitsHalt);
        Assert.True(a.World.OpenPassage("pont_effondre"));
        Assert.Equal(new[] { "pont_effondre" }, a.PassagesAwaitingHalt);
        // Revue Codex de la PR #343 (2e tour) : un autre passage ouvert dans la même session s'ajoute (la préparation se refait).
        Assert.True(a.World.OpenPassage("moulin"));
        Assert.Equal(new[] { "moulin", "pont_effondre" }, a.PassagesAwaitingHalt);
    }

    [Fact]
    public void Le_jeu_prepare_la_halte_suivante()
    {
        string prep = Game("ArrivalPrep.cs");
        Assert.Contains("door = _approach.Choose(adventure.CurrentZone, adventure.Opened, HaltKey + \" \" + string.Join(\",\", adventure.PassagesAwaitingHalt), false);", prep, StringComparison.Ordinal);
        Assert.Contains("map = halt ? adventure.HaltMap()", prep, StringComparison.Ordinal);
        Assert.Contains("if (halt && map != null && adventure.HaltPoint() is (double, double) point)", prep, StringComparison.Ordinal);
    }
}
