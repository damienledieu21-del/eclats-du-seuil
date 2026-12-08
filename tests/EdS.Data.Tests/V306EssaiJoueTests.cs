using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Runtime;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.06 : corrections de l'essai joué du 8 décembre 2026 (jeu construit, PC de Damien). L'étoile de la quête mène d'abord à ce qui manque
/// (minerai, puis forge, puis Maëlle) ; scripts Unity : vérifiés dans leurs sources.
/// </summary>
[Trait("Category", "World")]
public sealed class V306EssaiJoueTests : IDisposable
{
    private const string Mission = "quest.traces_sous_le_moulin";
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v306_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private AdventureSession AtTheLockedDoor(params ItemStack[] bag)
    {
        var progression = ProgressionJsonReader.ReadFile(ProgressionJsonReader.PathIn(DataDirectory), ShippedData).Progression!;
        var story = new SavedStory(Array.Empty<string>(), new Dictionary<string, QuestProgress> { [Mission] = new QuestProgress("passage") },
            new Dictionary<string, int>());
        SavedCharacter hero = PlayerCharacters.Create(AdventureSession.PlayerId, AdventureSession.PlayerClass, progression).WithStory(story);
        string save = Path.Combine(_folder, "partie", "sauvegarde.json");
        Directory.CreateDirectory(Path.GetDirectoryName(save)!);
        SaveStore.Write(save, new WorldSave("zone.vallons", 0, 0, Array.Empty<string>(), hero.WithItems(hero.Inventory.Concat(bag), hero.Equipment)));
        AdventureSession a = AdventureSession.Load(DataDirectory, Path.Combine(AppContext.BaseDirectory, "scenarios"), save);
        a.Advance(0.05);
        Assert.True(a.Track(Mission));
        return a;
    }

    [Fact]
    public void L_etoile_mene_au_minerai_puis_a_la_forge_puis_a_Maelle()
    {
        // La porte du moulin s'ouvre quand Maëlle pose une ferrure (3 minerais de fer, forgée à la forge) : l'étoile ne montre plus Maëlle tant
        // qu'il manque la ferrure.
        MapMarker? ore = AtTheLockedDoor().Objective;
        Assert.NotNull(ore);
        Assert.True(ore!.X > 25, $"un filon de la carrière, à l'est : {ore.X}, {ore.Z}");
        MapMarker? forge = AtTheLockedDoor(new ItemStack("item.minerai_de_fer", 3)).Objective;
        Assert.Equal((-20.0, forge!.Z), (forge.X, forge.Z));   // le centre de la forge de Maëlle (-23..-17)
        AdventureSession ready = AtTheLockedDoor(new ItemStack("item.ferrure", 1));
        MapMarker? maelle = ready.Objective;
        WorldMarker smith = ready.Npcs().Single(n => n.Id == "npc.maelle");
        Assert.Equal((smith.X, smith.Z), (maelle!.X, maelle.Z));   // la ferrure en main : Maëlle, comme avant
    }

    [Fact]
    public void Deux_minerais_ne_suffisent_pas()
    {
        MapMarker? ore = AtTheLockedDoor(new ItemStack("item.minerai_de_fer", 2)).Objective;
        Assert.True(ore!.X > 25, $"encore un filon : {ore.X}, {ore.Z}");
    }
}

/// <summary>V3.06 : trajets des PNJ refaits sur un fil de calcul (grille comprise), mêmes trajets qu'avant.</summary>
[Trait("Category", "Runtime")]
public sealed class V306TrajetsTests
{
    [Fact]
    public void Les_trajets_se_preparent_sans_attendre_et_sont_les_memes()
    {
        string folder = Path.Combine(Path.GetTempPath(), "eds_v306t_" + Guid.NewGuid().ToString("N"));
        try
        {
            AdventureSession a = AdventureSession.Load(DataDirectory, Path.Combine(AppContext.BaseDirectory, "scenarios"), Path.Combine(folder, "partie.json"));
            a.Advance(0.05);
            WalkPaths? ready = null;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while ((ready = a.PathsReady) == null && clock.Elapsed.TotalSeconds < 60) Thread.Sleep(5);
            Assert.NotNull(ready);
            Assert.True(ready!.Navigator.HasGrid(ready.Radius));   // la grille aussi, préparée sur le fil de calcul
            Assert.Same(ready, a.PathsReady);
            Assert.Same(ready, a.Paths);   // la même que l'accès direct (pas refaite)
            int opened = a.Opened;
            Assert.True(a.Rest());   // une halte : nouvelle session sur le même espace, la grille est gardée
            Assert.NotEqual(opened, a.Opened);
            Assert.Same(ready, a.PathsReady);
            var route = new Walker { StraightWhenBlocked = true };
            var plain = new Walker { StraightWhenBlocked = true };
            var fresh = new WalkPaths(a.World.Zone.Setup.Space!);
            Assert.Equal(plain.Next(fresh, -18, -12, 20, 10), route.Next(ready, -18, -12, 20, 10));
            // V3.06 : un trajet à refaire se voit d'avance, sans rien changer (budget des villageois par image).
            var walker = new Walker { StraightWhenBlocked = true };
            Assert.True(walker.WouldPlan(ready, -18, -12, 20, 10));
            (double X, double Z) first = walker.Next(ready, -18, -12, 20, 10);
            Assert.False(walker.WouldPlan(ready, -18, -12, 20, 10));
            Assert.True(walker.WouldPlan(ready, -18, -12, 40, 30));   // but déplacé
            Assert.True(walker.WouldPlan(fresh, -18, -12, 20, 10));   // autres trajets
            Assert.Equal(first, walker.Next(ready, -18, -12, 20, 10));
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }
}

/// <summary>V3.06 : scripts Unity des corrections de l'essai joué du 8 décembre 2026, vérifiés dans leurs sources.</summary>
[Trait("Category", "Runtime")]
public sealed class V306SourcesTests
{
    private static string Game(string file) =>
        File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", file)).Replace("\r\n", "\n");

    [Fact]
    public void Revenir_au_titre_relit_la_partie_sur_un_fil_de_calcul()
    {
        string game = Game("EdsGame.cs");
        int quit = game.IndexOf("if (!creating && _quitAdventure)", StringComparison.Ordinal);
        int end = game.IndexOf("return;", quit, StringComparison.Ordinal);
        string path = game.Substring(quit, end - quit);
        Assert.Contains("StartCoroutine(ReopenAdventure());", path, StringComparison.Ordinal);
        Assert.Contains("_ready = false;", path, StringComparison.Ordinal);
        Assert.DoesNotContain("StartAdventure();", path, StringComparison.Ordinal);
        Assert.Contains("if (reading != null) yield return FinishPreload(reading);", game, StringComparison.Ordinal);
        // Relecture indépendante de la PR #330 : une erreur montrée, jamais « en préparation » pour toujours.
        string reopen = game.Substring(game.IndexOf("private IEnumerator ReopenAdventure()", StringComparison.Ordinal), 1800);
        Assert.Contains("more = steps.MoveNext();", reopen, StringComparison.Ordinal);
        Assert.Contains("Say(\"Aventure indisponible : \" + e.Message);", reopen, StringComparison.Ordinal);
        Assert.Contains("_ready = true;", reopen, StringComparison.Ordinal);
    }

    [Fact]
    public void Les_villageois_prennent_les_trajets_sans_attendre()
    {
        Assert.Contains("WalkPaths paths = adventure.PathsReady;", Game("WorldMarkers.cs"), StringComparison.Ordinal);
        // Au plus quelques millisecondes de trajets refaits par image (les autres villageois attendent l'image suivante).
        Assert.Contains("if (m.Shown && planning.Elapsed.TotalMilliseconds >= PlanBudgetMs && m.Route.WouldPlan(paths, at.x, at.z, target.x, target.z)) continue;",
            Game("WorldMarkers.cs"), StringComparison.Ordinal);
        Assert.Contains("case \"frapper\": return \"1 · 2\";", Game("StoryStage.cs"), StringComparison.Ordinal);
    }
}
