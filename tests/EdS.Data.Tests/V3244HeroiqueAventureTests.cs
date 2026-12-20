using System.Text.Json.Nodes;
using EdS.Data.Dungeons;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Runtime;
using EdS.Tools.Saves;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.24.4 (donjons héroïques) au niveau de l'aventure (<see cref="AdventureSession"/>), comme le jeu les joue : la pierre de l'Héroïque à côté
/// du sceau (touche d'action : lancer, puis abandonner), la session rouverte renforcée et la sauvegarde écrite, la ligne de la course en haut
/// de l'écran, « Sans soins » au moment de boire, la marque de la pierre.
/// </summary>
[Trait("Category", "World")]
public sealed class V3244HeroiqueAventureTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v3244a_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private string SavePath => Path.Combine(_folder, "partie", "sauvegarde.json");

    /// <summary>Copie des données et des scénarios, le point sûr d'arrivée de la crypte de la chapelle posé en (x, z), sans créatures.</summary>
    private (string Data, string Scenarios) Copy(double x, double z)
    {
        string data = Path.Combine(_folder, "data", "v0"), scenarios = Path.Combine(_folder, "scenarios");
        foreach ((string from, string to) in new[] { (DataDirectory, data), (ScenariosDirectory, scenarios) })
            foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            {
                string target = Path.Combine(to, Path.GetRelativePath(from, file));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target, true);
            }
        string zonePath = ZoneJsonReader.PathIn(data, "zone.crypte_chapelle");
        JsonObject root = JsonNode.Parse(File.ReadAllText(zonePath))!.AsObject();
        root["data"]!["populations"] = new JsonArray();
        root["data"]!["safePoints"]![0]!["position"] = new JsonArray(x, z);
        File.WriteAllText(zonePath, root.ToJsonString());
        string scenarioPath = Path.Combine(scenarios, "zones", "crypte_chapelle.json");
        JsonObject scenario = JsonNode.Parse(File.ReadAllText(scenarioPath))!.AsObject();
        scenario["data"]!["combatants"] = new JsonArray();
        File.WriteAllText(scenarioPath, scenario.ToJsonString());
        return (data, scenarios);
    }

    private AdventureSession Start(SavedCharacter hero, params string[] consumed) => Start(hero, (-1.5, 3.6), consumed);   // à 1,4 m de la pierre (-1,5 ; 5)

    private AdventureSession Start(SavedCharacter hero, (double X, double Z) safePoint, params string[] consumed)
    {
        (string data, string scenarios) = Copy(safePoint.X, safePoint.Z);
        Directory.CreateDirectory(Path.GetDirectoryName(SavePath)!);
        SaveStore.Write(SavePath, new WorldSave("zone.crypte_chapelle", 0, 0, new[] { PlayerCharacters.PlacesKey }.Concat(consumed), hero));
        AdventureSession a = Adventure(SavePath, data, scenarios);
        a.DrainMessages();
        return a;
    }

    private static int Step(AdventureSession a) => a.Advance(0.05);

    private const string SacristainVaincu = "zone.crypte_chapelle/boss/sacristain";

    [Fact]
    public void Pierre_lance_la_course_rouvre_la_session_renforcee_puis_l_abandonne()
    {
        AdventureSession a = Start(V321DonjonsMondeTests.HeroAt(7), SacristainVaincu);
        Dungeon chapelle = a.Dungeons!.DungeonOf("chapelle")!;
        HeroicStoneView stone = a.HeroicStone!;
        Assert.Equal((HeroicStoneState.Ready, "chapelle"), (stone.State, stone.Dungeon));
        Assert.Null(stone.Record);
        Assert.Null(a.Seal is SealView s && a.World.SealInReach != null ? s : null);   // le sceau n'est pas à portée
        Assert.True(a.DungeonInReach);
        Assert.Equal(string.Format(Texts.Get("text.ui.v3244.heroic.ready_hint"), stone.Rules), a.DungeonHint);
        Assert.StartsWith(Texts.Get("text.v3244.rule.un_seul_compagnon.name") + " + ", stone.Rules);   // la règle propre, puis celle de la semaine
        Assert.Contains(a.DungeonMarks(-1.5, 5), m => m.Kind == DungeonMarkKind.HeroicStone && m.Look == "ready");
        Assert.Null(a.HeroicLine);

        // Lancer : sauvegardé (v45, course en cours), la session rouverte renforcée (160 %), l'annonce dit les règles.
        WorldSession first = a.World;
        Assert.True(a.InteractDungeon());
        Assert.NotSame(first, a.World);
        Assert.Contains(string.Format(Texts.Get("text.ui.v3244.heroic.started"), Texts.Get(chapelle.Name), stone.Rules), a.DrainMessages());
        SavedHeroicRun run = SaveStore.Read(SavePath).Save!.Character!.Heroic.Run!;
        Assert.Equal("chapelle", run.Dungeon);
        Assert.Contains(SaveVersion.Current, File.ReadAllText(SavePath), StringComparison.Ordinal);
        Assert.Equal(HeroicStoneState.Running, a.HeroicStone!.State);
        Assert.Equal(160, AdventureSession.DungeonPercents(a.Dungeons, "zone.crypte_chapelle", a.World.Character).Health);
        Assert.Equal(0, a.EranceRank);
        // La ligne du haut : le lieu, les règles, le chrono, le palier visé.
        for (int i = 0; i < 25; i++) Step(a);
        string line = a.HeroicLine!;
        Assert.StartsWith("Héroïque · " + Texts.Get(chapelle.Name) + " · " + stone.Rules + " · ", line);
        Assert.EndsWith(string.Format(Texts.Get("text.ui.v3244.heroic.next.3"), "5 min 00 s"), line);
        Assert.Same(line, a.HeroicLine);   // même seconde : le même texte
        Assert.Contains(line, a.WorldStateLine);
        Assert.Equal(string.Format(Texts.Get("text.ui.v3244.heroic.running_hint"), AdventureSession.Duration(a.World.HeroicMs)), a.DungeonHint);

        // Abandonner : la session rouverte sans renfort, rien de gardé.
        WorldSession running = a.World;
        Assert.True(a.InteractDungeon());
        Assert.NotSame(running, a.World);
        Assert.Contains(string.Format(Texts.Get("text.ui.v3244.heroic.abandoned"), Texts.Get(chapelle.Name)), a.DrainMessages());
        Assert.Null(SaveStore.Read(SavePath).Save!.Character!.Heroic.Run);
        Assert.Equal(HeroicStoneState.Ready, a.HeroicStone!.State);
        Assert.Null(a.HeroicLine);
        Assert.Equal((100L, 100L), AdventureSession.DungeonPercents(a.Dungeons, "zone.crypte_chapelle", a.World.Character));
    }

    [Fact]
    public void Record_dit_a_la_pierre_temps_palier_et_courses()
    {
        // 5 400 ticks de 50 ms : 4 min 30 s, sous les 5 min de l'or de la chapelle ; deux courses finies.
        SavedCharacter hero = V321DonjonsMondeTests.HeroAt(7).WithHeroic(new SavedHeroic(new[] { new SavedHeroicRecord("chapelle", 5_400, 2) }, null, Array.Empty<string>()));
        AdventureSession a = Start(hero, SacristainVaincu);
        Assert.Equal("Record : 4 min 30 s · palier d'or · 2 course(s) finie(s)", a.HeroicStone!.Record);
        Assert.Same(a.HeroicStone, a.HeroicStone);   // gardée tant que rien ne change
    }

    [Fact]
    public void Pierre_qui_dort_refuse_sans_rien_ecrire()
    {
        AdventureSession a = Start(V321DonjonsMondeTests.HeroAt(7));
        Assert.Equal(HeroicStoneState.Sleeping, a.HeroicStone!.State);
        Assert.Equal(Texts.Get("text.ui.v3244.heroic.sleeping_hint"), a.DungeonHint);
        string before = File.ReadAllText(SavePath);
        WorldSession w = a.World;
        Assert.False(a.InteractDungeon());
        Assert.Same(w, a.World);
        Assert.Contains(string.Format(Texts.Get("text.ui.v3244.heroic.sleeping"), Texts.Get(a.Dungeons!.DungeonOf("chapelle")!.Name)), a.DrainMessages());
        Assert.Equal(before, File.ReadAllText(SavePath));
    }

    [Fact]
    public void Sans_soins_la_potion_refusee_avec_son_message()
    {
        SavedCharacter hero = V321DonjonsMondeTests.HeroAt(7, new ItemStack("item.potion_de_soin", 2))
            .WithHeroic(SavedHeroic.Empty.WithRun(new SavedHeroicRun("chapelle", "sans_soins", 0)));
        AdventureSession a = Start(hero, (0, 0), SacristainVaincu);   // au point sûr livré, à 12,5 m du sacristain : la halte y est possible
        Assert.True(a.World.HealingForbidden);
        Assert.False(a.Drink());
        Assert.Contains(Texts.Get("text.ui.v3244.heroic.no_heal"), a.DrainMessages());
        Assert.Equal(2, a.World.Inventory.Count("item.potion_de_soin"));
        // La halte (PV pleins) refusée aussi, sans rien écrire ni rouvrir (décision de Damien du 20 décembre 2026 : partout tant que la course dure).
        Assert.True(a.CanRest);
        string before = File.ReadAllText(SavePath);
        WorldSession w = a.World;
        Assert.False(a.Rest());
        Assert.Same(w, a.World);
        Assert.Contains(Texts.Get("text.ui.v3244.heroic.no_rest"), a.DrainMessages());
        Assert.Equal(before, File.ReadAllText(SavePath));
    }

    [Fact]
    public void Lieu_d_essai_heroique_devant_la_pierre_prete()
    {
        string data = Path.Combine(AppContext.BaseDirectory, "data", "v0"), scenarios = Path.Combine(AppContext.BaseDirectory, "scenarios");
        EssaiPlace place = EssaiSave.PlaceOf("heroique");
        Assert.Equal(("zone.crypte_chapelle", "sous_la_dalle", -1.5, 5.0), (place.Zone, place.SafePoint, place.Target!.X, place.Target.Z));
        EssaiSaveResult built = EssaiSave.Build(data, scenarios, "heroique");
        Directory.CreateDirectory(_folder);
        string path = Path.Combine(_folder, "essai.json");
        File.WriteAllText(path, built.Text, new System.Text.UTF8Encoding(false));
        AdventureSession a = AdventureSession.Load(data, scenarios, path);
        a.Advance(0.1);
        Assert.Equal("zone.crypte_chapelle", a.World.Definition!.Id);
        Assert.Equal(HeroicStoneState.Ready, a.HeroicStone!.State);   // le sacristain est vaincu dans la sauvegarde d'essai
        var me = a.World.Zone.Engine.View(a.World.CombatantId).Position!.Value;
        double dx = me.X.Raw / 1e4 + 1.5, dz = me.Z.Raw / 1e4 - 5;
        Assert.InRange(Math.Sqrt(dx * dx + dz * dz), 1.9, 3.1);
        Assert.True(a.World.Character.Heroic.IsEmpty);
    }
}
