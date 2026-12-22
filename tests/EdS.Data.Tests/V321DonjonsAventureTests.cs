using System.Text.Json.Nodes;
using EdS.Data.Characters;
using EdS.Data.Dungeons;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Zones;
using EdS.Runtime;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.21, relecture indépendante de la PR #368 : les donjons au niveau de l'aventure (<see cref="AdventureSession"/>), comme le jeu les
/// joue : la porte cachée du reliquaire (<see cref="AdventureSession.UseDoor"/>, portes visibles) avant et après les gisants ; la touche
/// d'action d'un donjon (<see cref="AdventureSession.InteractDungeon"/>) qui désarme, éveille puis apaise l'Érance, la session rouverte
/// renforcée (puis non) et la sauvegarde écrite à chaque fois.
/// </summary>
[Trait("Category", "World")]
public sealed class V321DonjonsAventureTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v321a_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private string SavePath => Path.Combine(_folder, "partie", "sauvegarde.json");

    /// <summary>
    /// Copie des données et des scénarios où le point sûr d'arrivée de la zone <paramref name="zone"/> est posé en (<paramref name="x"/>,
    /// <paramref name="z"/>) et, si <paramref name="bare"/>, où elle n'a plus de créatures (ni populations, ni combattants du scénario) ;
    /// rend (données, scénarios).
    /// </summary>
    private (string Data, string Scenarios) Copy(string zone, double x, double z, bool bare)
    {
        string data = Path.Combine(_folder, "data", "v0"), scenarios = Path.Combine(_folder, "scenarios");
        foreach ((string from, string to) in new[] { (DataDirectory, data), (ScenariosDirectory, scenarios) })
            foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            {
                string target = Path.Combine(to, Path.GetRelativePath(from, file));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target, true);
            }
        string zonePath = ZoneJsonReader.PathIn(data, zone);
        JsonObject root = JsonNode.Parse(File.ReadAllText(zonePath))!.AsObject();
        if (bare) root["data"]!["populations"] = new JsonArray();
        root["data"]!["safePoints"]![0]!["position"] = new JsonArray(x, z);
        File.WriteAllText(zonePath, root.ToJsonString());
        if (!bare) return (data, scenarios);
        string scenarioPath = Path.Combine(scenarios, "zones", zone.Substring("zone.".Length) + ".json");
        JsonObject scenario = JsonNode.Parse(File.ReadAllText(scenarioPath))!.AsObject();
        scenario["data"]!["combatants"] = new JsonArray();
        File.WriteAllText(scenarioPath, scenario.ToJsonString());
        return (data, scenarios);
    }

    private AdventureSession Start(string zone, double x, double z, bool bare, SavedCharacter hero, params string[] consumed)
    {
        (string data, string scenarios) = Copy(zone, x, z, bare);
        Directory.CreateDirectory(Path.GetDirectoryName(SavePath)!);
        SaveStore.Write(SavePath, new WorldSave(zone, 0, 0, new[] { PlayerCharacters.PlacesKey }.Concat(consumed), hero));
        AdventureSession a = Adventure(SavePath, data, scenarios);
        a.DrainMessages();
        return a;
    }

    private static int Step(AdventureSession a) => a.Advance(0.05);

    [Fact]
    public void Porte_du_reliquaire_cachee_et_refusee_puis_ouverte_quand_les_gisants_sont_resolus()
    {
        // Les gisants pas encore résolus : à côté de la porte, elle ne se voit pas (ni étiquette, ni repère, ni décor), ne se passe pas.
        AdventureSession a = Start("zone.crypte_abbaye", 6.5, 1.5, false, V321DonjonsMondeTests.HeroAt(21));
        Assert.Equal("zone.crypte_abbaye", a.World.Definition!.Id);
        Assert.NotNull(a.World.LockedDoor("secret_reliquaire"));
        Assert.Null(a.DoorInReach);
        Assert.Null(a.DoorHint);
        Assert.DoesNotContain(a.Doors(), d => d.Id == "secret_reliquaire");
        Assert.DoesNotContain(a.Map.Doors, d => d.Id == "secret_reliquaire");
        string before = File.ReadAllText(SavePath);
        Assert.False(a.UseDoor());
        Assert.Equal("zone.crypte_abbaye", a.World.Definition!.Id);
        Assert.Equal(before, File.ReadAllText(SavePath));   // refus : rien d'écrit

        // Résolus : la porte se trouve en fouillant (secrète tant que le reliquaire n'est pas découvert), et mène au reliquaire.
        Directory.Delete(_folder, true);
        SavedCharacter solved = V321DonjonsMondeTests.HeroAt(21).WithExploration(SavedExploration.Empty.WithDone("puzzle.gisants_de_la_galerie"));
        AdventureSession b = Start("zone.crypte_abbaye", 6.5, 1.5, false, solved);
        Assert.Null(b.World.LockedDoor("secret_reliquaire"));
        Assert.Contains(b.Map.Doors, d => d.Id == "secret_reliquaire");
        Assert.True(b.SecretHidden(b.World.Definition!.DoorOf("secret_reliquaire")!));
        Assert.Equal("secret_reliquaire", b.DoorInReach?.Id);
        Assert.True(b.UseDoor(), string.Join(" | ", b.DrainMessages()) + " / " + b.DoorHint);
        Assert.Equal("zone.crypte_reliquaire", b.World.Definition!.Id);
        Step(b);
        Assert.Equal("zone.crypte_reliquaire", SaveStore.Read(SavePath).Save!.Zone);
    }

    [Fact]
    public void Touche_d_action_desarme_eveille_puis_apaise_et_rouvre_la_session()
    {
        // Au sceau de la crypte de la chapelle, le levier des fléchettes à portée, le sacristain déjà vaincu.
        AdventureSession a = Start("zone.crypte_chapelle", 5, 4, true, V321DonjonsMondeTests.HeroAt(7), "zone.crypte_chapelle/boss/sacristain");
        Dungeon chapelle = a.Dungeons!.DungeonOf("chapelle")!;
        Assert.Equal(SealState.Ready, a.Seal!.State);
        Assert.Equal("flechettes_du_caveau", a.TrapInReach?.Trap.Id);   // les deux à portée : le levier, plus proche, passe avant le sceau
        Assert.True(a.DungeonInReach);
        Assert.Equal(string.Format(Texts.Get("text.ui.v321.trap.lever_hint"), Texts.Get("text.v321.trap.flechettes_du_caveau.disarm")), a.DungeonHint);

        // 1. Désarmer : le piège quitte la session, la marque s'éteint, l'annonce passe au tick suivant.
        Assert.True(a.InteractDungeon());
        Step(a);
        Assert.Contains(string.Format(Texts.Get("text.ui.v321.trap.disarmed"), Texts.Get("text.v321.trap.flechettes_du_caveau.name")), a.DrainMessages());
        TrapState fleches = a.Traps.Single(t => t.Trap.Id == "flechettes_du_caveau");
        Assert.True(fleches.Disarmed && !fleches.Armed);
        Assert.Null(a.TrapInReach);
        Assert.Equal(string.Format(Texts.Get("text.ui.v321.seal.awaken_hint"), 1), a.DungeonHint);

        // 2. Éveiller : sauvegardé (v37, réveil au rang 1), puis la session est rouverte renforcée (140 %) ; le réveil réarme les pièges du
        //    donjon (forts de 140 % eux aussi).
        WorldSession first = a.World;
        Assert.True(a.InteractDungeon());
        Assert.NotSame(first, a.World);
        Assert.Contains(string.Format(Texts.Get("text.ui.v321.erance.awakened"), Texts.Get(chapelle.Name), 1), a.DrainMessages());
        Assert.Equal((1, 140), (a.EranceRank, a.World.ErancePercent));
        Assert.Equal(SealState.Awake, a.Seal!.State);
        Assert.Equal(1, SaveStore.Read(SavePath).Save!.Character!.Erance.Of("chapelle")!.Active);
        Assert.Contains(SaveVersion.Current, File.ReadAllText(SavePath), StringComparison.Ordinal);   // V3.22 : 38 (arène du camp), l'Érance gardée
        TrapState rearmed = a.Traps.Single(t => t.Trap.Id == "flechettes_du_caveau");
        Assert.True(rearmed.Armed && !rearmed.Disarmed);
        Assert.Equal(string.Format(Texts.Get("text.ui.v321.erance.status"), 1, 140), a.DungeonStatus);
        Step(a);
        Assert.Equal(1, a.EranceRank);
        // Le levier de nouveau à portée, plus proche, passe avant le sceau : désarmé sans rouvrir la session ; il le reste jusqu'au prochain réveil.
        WorldSession same = a.World;
        Assert.Equal("flechettes_du_caveau", a.TrapInReach?.Trap.Id);
        Assert.True(a.InteractDungeon());
        Assert.Same(same, a.World);
        Assert.Null(a.TrapInReach);
        Assert.Equal(string.Format(Texts.Get("text.ui.v321.seal.calm_hint"), 1), a.DungeonHint);

        // 3. Apaiser : plus de réveil, rien de gagné, sauvegardé, session rouverte à 100 %.
        WorldSession awake = a.World;
        long money = a.World.Character.Money;
        Assert.True(a.InteractDungeon());
        Assert.NotSame(awake, a.World);
        Assert.Contains(string.Format(Texts.Get("text.ui.v321.erance.calmed"), Texts.Get(chapelle.Name)), a.DrainMessages());
        Assert.Equal((0, 100), (a.EranceRank, a.World.ErancePercent));
        Assert.Equal(SealState.Ready, a.Seal!.State);
        Assert.True(SaveStore.Read(SavePath).Save!.Character!.Erance.IsEmpty);
        Assert.Equal(money, a.World.Character.Money);
        Assert.Equal(0, a.World.Inventory.Count("item.eclat_d_erance"));
        Assert.True(a.Traps.Single(t => t.Trap.Id == "flechettes_du_caveau").Disarmed);   // apaiser ne réarme rien
    }

    [Fact]
    public void Sceau_qui_dort_refuse_sans_rien_ecrire()
    {
        // Le sacristain jamais vaincu : le sceau dort ; la touche d'action le dit, ne rouvre rien, n'écrit rien.
        AdventureSession a = Start("zone.crypte_chapelle", 3.5, 4.0, true, V321DonjonsMondeTests.HeroAt(7));
        Assert.Equal(SealState.Sleeping, a.Seal!.State);
        Assert.Null(a.TrapInReach);
        string before = File.ReadAllText(SavePath);
        WorldSession w = a.World;
        Assert.False(a.InteractDungeon());
        Assert.Same(w, a.World);
        Assert.Contains(string.Format(Texts.Get("text.ui.v321.seal.sleeping"), Texts.Get(a.Dungeons!.DungeonOf("chapelle")!.Name)), a.DrainMessages());
        Assert.Equal(before, File.ReadAllText(SavePath));
        Assert.Equal(0, a.EranceRank);
    }
}
