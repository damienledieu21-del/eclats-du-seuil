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
        // V3.08 (choix de Damien du 8 décembre 2026, essai du soir : la carrière est de niveau 6) : le filon du moulin, côté village.
        Assert.Equal((-3.0, 9.0), (ore!.X, ore.Z));   // V3.14.7 : au pied du mur ouest du moulin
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
        Assert.Equal((-3.0, 9.0), (ore!.X, ore.Z));   // encore le filon du moulin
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
        Assert.Contains("StartCoroutine(ReopenAdventure(true));", path, StringComparison.Ordinal);   // V3.10 : la mémoire de la partie quittée rendue d'abord
        Assert.Contains("_ready = false;", path, StringComparison.Ordinal);
        Assert.DoesNotContain("StartAdventure();", path, StringComparison.Ordinal);
        Assert.Contains("if (reading != null) yield return FinishPreload(reading);", game, StringComparison.Ordinal);
        // Relecture indépendante de la PR #330 : une erreur montrée, jamais « en préparation » pour toujours.
        string reopen = game.Substring(game.IndexOf("private IEnumerator ReopenAdventure(", StringComparison.Ordinal), 1800);
        Assert.Contains("more = steps.MoveNext();", reopen, StringComparison.Ordinal);
        Assert.Contains("RefuseAdventure(e);", reopen, StringComparison.Ordinal);   // essai du 28 décembre 2026 : écran de refus, plus l'arène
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

/// <summary>V3.06 (décision de Damien du 8 décembre 2026 : « mets des couleurs plus franches ») : les tenues du héros.</summary>
[Trait("Category", "Runtime")]
public sealed class V306TenuesTests
{
    private static double Saturation((double R, double G, double B) c) => Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B));

    [Fact]
    public void Chaque_tenue_du_heros_a_sa_couleur_franche()
    {
        int[] tints = Enumerable.Range(0, HumanLooks.Palettes.Length).Select(HeroLooks.ClothesTint).ToArray();
        Assert.Equal(tints.Length, tints.Distinct().Count());   // treize couleurs différentes (« Lin écru » et « Toile claire » ne se confondent plus)
        Assert.All(tints, t => Assert.InRange(t, HumanWardrobe.HeroTints, HumanWardrobe.Tints.Length - 1));
        // Plus franches que les teintes des villageois d'avant : vert de saule, rouille, bleu de guède, rouge des sentinelles, prune.
        foreach ((int palette, int villager) in new[] { (1, 2), (2, 3), (3, 4), (6, 6), (9, 9) })
            Assert.True(Saturation(HumanWardrobe.Color(HeroLooks.ClothesTint(palette), 0)) > 2 * Saturation(HumanWardrobe.Color(villager, 0)),
                HeroLooks.PaletteNames[palette]);
        // Sur l'étoffe sombre du pack, une teinte du héros éclaircit (gain) : « Bleu de guède » n'est plus noir ; celles des villageois non.
        Assert.True(HumanWardrobe.Color(HeroLooks.ClothesTint(3), 0).B > 1.2);
        Assert.True(HumanWardrobe.Color(4, 0).B <= 1.0);
        // Sur une étoffe brune (0,35 ; 0,25 ; 0,15), la tenue bleue reste bleue, la verte verte, la rouille rouge ; aucun canal nul.
        (double R, double G, double B) Over(int palette) { var c = HumanWardrobe.Color(HeroLooks.ClothesTint(palette), 0); return (c.R * 0.35, c.G * 0.25, c.B * 0.15); }
        var bleu = Over(3); Assert.True(bleu.B > bleu.R && bleu.B > bleu.G);
        var vert = Over(1); Assert.True(vert.G > vert.R && vert.G > vert.B);
        var rouille = Over(2); Assert.True(rouille.R > rouille.G && rouille.R > rouille.B);
        // « Rouille » se distingue de « Rouge des sentinelles » (plus de vert : orangée) ; « Toile claire » reste claire et neutre (pas kaki).
        var rouge = Over(6); Assert.True(rouille.G / rouille.R > 2 * (rouge.G / rouge.R));
        var toile = HumanWardrobe.Color(HeroLooks.ClothesTint(4), 0); Assert.True(toile.B > toile.R && toile.R > 1.5);
        for (int p = 0; p < HumanLooks.Palettes.Length; p++)
            for (int w = 0; w <= 2; w++)
            {
                var c = HumanWardrobe.Color(HeroLooks.ClothesTint(p), w);
                Assert.True(c.R > 0 && c.G > 0 && c.B > 0 && c.R < 4 && c.G < 4 && c.B < 4);
            }
                // « Acier bleuté » n'est plus la teinte neutre.
        Assert.NotEqual(0, HeroLooks.ClothesTint(12));
        Assert.True(Saturation(HumanWardrobe.Color(HeroLooks.ClothesTint(12), 0)) > 0.15);
        // Les villageois gardent leurs teintes légères ; les fêtes, les leurs.
        Assert.Equal(((byte)222, (byte)236, (byte)206), HumanWardrobe.Tints[2]);
        Assert.All(Enumerable.Range(1, 12).SelectMany(HumanWardrobe.FeastTints), t => Assert.InRange(t, 16, HumanWardrobe.HeroTints - 1));
    }
}
