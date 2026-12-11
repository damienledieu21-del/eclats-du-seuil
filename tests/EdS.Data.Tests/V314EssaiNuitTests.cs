using System.Text.Json.Nodes;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.Data.Zones;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.Simulation.Engine;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.14 (essai joué du 10 décembre 2026, nuit, nouvelle partie) : le second loup du moulin, appelé par la meute, restait engagé derrière la
/// porte condamnée et tenait le personnage « en plein combat » (ni sac, ni halte, ni voyage) ; le premier loup attaquait devant la porte du
/// moulin, avant même Odile ; l'équipement suit maintenant la règle du voyage (choix de Damien du 10 décembre 2026). Parties jouées par
/// la session du jeu (<see cref="AdventureSession"/>), comme l'essai.
/// </summary>
[Trait("Category", "World")]
public class V314EssaiNuitTests : IDisposable
{
    // V3.14.6 : le moulin déplacé vers la rivière. V3.14.7 : sa porte sur la façade sud (2 ; 5,2), le filon à l'ouest du moulin (−3 ; 9) ;
    // on s'arrête devant chacun.
    private static readonly (double X, double Z) PorteMoulin = (2, 4.4), Odile = (-8.5, 2), Filon = (-3.6, 8.4);

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v314_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private AdventureSession NewGame()
    {
        AdventureSession a = AdventureSession.Load(DataDirectory, Path.Combine(AppContext.BaseDirectory, "scenarios"), Path.Combine(_folder, "partie", "sauvegarde.json"));
        a.DrainMessages();
        a.Advance(0.05);
        return a;
    }

    private static (double X, double Z) Pos(AdventureSession a)
    {
        GroundVector p = a.World.Zone.Engine.View(a.World.CombatantId).Position!.Value;
        return (p.X.Raw / (double)Fixed.One.Raw, p.Z.Raw / (double)Fixed.One.Raw);
    }

    private static IEnumerable<string> Engaged(AdventureSession a) => a.World.Zone.Engine.CombatantIds
        .Where(id => id != a.World.CombatantId && a.World.Zone.Engine.View(id) is { IsPresent: true, IsDead: false, Engaged: true });

    /// <summary>Marche droit vers (<paramref name="to"/>) au plus <paramref name="seconds"/> ; rend les ennemis engagés en chemin.</summary>
    private static HashSet<string> Walk(AdventureSession a, (double X, double Z) to, double seconds)
    {
        var engaged = new HashSet<string>(StringComparer.Ordinal);
        for (double t = 0; t < seconds; t += 0.1)
        {
            (double x, double z) = Pos(a);
            double dx = to.X - x, dz = to.Z - z;
            if (Math.Sqrt(dx * dx + dz * dz) < 0.8) break;
            a.Combat.SetMove(dx, dz);
            a.Advance(0.1);
            engaged.UnionWith(Engaged(a));
        }
        a.Combat.SetMove(0, 0);
        a.Advance(0.1);
        return engaged;
    }

    /// <summary>Frappe <paramref name="wolf"/> (une compétence par tick, comme les touches 1 et 2) jusqu'à sa mort.</summary>
    private static HashSet<string> Fight(AdventureSession a, string wolf, double seconds)
    {
        var engaged = new HashSet<string>(StringComparer.Ordinal);
        for (double t = 0; t < seconds; t += 0.1)
        {
            CombatantView v = a.World.Zone.Engine.View(wolf);
            if (v.IsDead || !v.IsPresent) break;
            (double x, double z) = Pos(a);
            double dx = v.Position!.Value.X.Raw / (double)Fixed.One.Raw - x, dz = v.Position.Value.Z.Raw / (double)Fixed.One.Raw - z;
            try { a.Combat.SelectTarget(wolf); } catch (ArgumentException) { }   // pas encore en vue : on s'approche
            if (Math.Sqrt(dx * dx + dz * dz) > 1.8) a.Combat.SetMove(dx, dz);
            else
            {
                a.Combat.SetMove(0, 0);
                if (!a.Combat.UseSlot(0)) a.Combat.UseSlot(1);
            }
            a.Advance(0.1);
            engaged.UnionWith(Engaged(a));
        }
        a.Combat.SetMove(0, 0);
        return engaged;
    }

    [Fact]
    public void Le_premier_loup_n_attaque_plus_sur_le_chemin_d_Odile_ni_du_filon()
    {
        AdventureSession a = NewGame();
        // Le chemin de l'essai : de la place du village à la porte du moulin (le repère de l'étape 1), à Odile, puis au filon du moulin.
        Assert.Empty(Walk(a, PorteMoulin, 30));
        Assert.Empty(Walk(a, Odile, 15));
        Assert.Empty(Walk(a, Filon, 20));
        Assert.False(a.World.InCombatForGear);   // le loup calme du moulin, à 9,2 m du filon (V3.14.7)
        // Il rôde toujours derrière le moulin, contre la haie du nord (texte de l'étape « frapper »), au sud de la haie : on peut l'atteindre.
        GroundVector home = a.World.Zone.Engine.View("loup1").Position!.Value;
        Assert.InRange(home.Z.Raw / (double)Fixed.One.Raw, 16.5, 18.4);
    }

    [Fact]
    public void Le_loup_bloque_derriere_la_porte_lache_et_le_combat_finit()
    {
        AdventureSession a = NewGame();
        Walk(a, Odile, 30);
        // Le pilote va frapper le loup de l'étape « frapper », derrière le moulin.
        HashSet<string> fought = Fight(a, "loup1", 120);
        Assert.True(a.World.Zone.Engine.View("loup1").IsDead, "le loup du moulin n'est pas tombé");
        // La meute l'appelle : le second loup s'engage, mais la porte condamnée le retient au nord de la haie.
        Assert.Contains("loup2", fought);
        // Au plus la durée du blocage (et deux secondes de marge) : il lâche, le personnage n'est plus en plein combat, à côté d'Odile.
        Walk(a, Odile, 15);
        for (double t = 0; t < ZonePopulations.StalledMs / 1000.0 + 2 && Engaged(a).Any(); t += 0.1) a.Advance(0.1);
        Assert.Empty(Engaged(a));
        Assert.False(a.World.InCombat);
        Assert.False(a.World.InCombatForGear);
        Assert.Null(a.World.GearCombatHolder);
    }

    // --- Règle de l'équipement (choix de Damien du 10 décembre 2026) ---------------------------------------------------------------------

    private static WorldSession Open((double X, double Z) at)
    {
        ZoneDefinition zone = Zone(at.X, at.Z);
        var session = new WorldSession(new WorldSave("zone.vallons", 0, 0, new[] { PlayerCharacters.PlacesKey },
            V11TestData.Hero(0, new ItemStack("item.gambison", 1)).WithStory(SavedStory.Empty)), zone, ShippedData, Progression, ItemsCatalog, Book(zone), null);
        for (int i = 0; i < 3; i++) session.Step();
        return session;
    }

    [Fact]
    public void Un_loup_calme_a_huit_metres_n_empeche_plus_de_s_equiper()
    {
        // Le loup du moulin, calme, à environ 8,5 m (au nord du moulin, au bord de la rivière) : plein combat pour la halte (12 m), pas pour l'équipement (5 m, comme le voyage).
        WorldSession w = Open((3.4, 12.6));   // V3.14.6 : le moulin, déplacé vers la rivière (x jusqu'à 5,5, z jusqu'à 12 ; V3.14.7 : même emprise) ; à 8,5 m du loup (aggro 7 m)
        GroundVector wolf = w.Zone.Engine.View("loup1").Position!.Value, me = w.Zone.Engine.View(w.CombatantId).Position!.Value;
        double d = Math.Sqrt(Math.Pow((wolf.X.Raw - me.X.Raw) / (double)Fixed.One.Raw, 2) + Math.Pow((wolf.Z.Raw - me.Z.Raw) / (double)Fixed.One.Raw, 2));
        Assert.InRange(d, 5.5, 11.5);
        Assert.False(w.Zone.Engine.View("loup1").Engaged);
        Assert.True(w.InCombat);
        Assert.False(w.InCombatForGear);
        Assert.Null(w.GearCombatHolder);
        Assert.Equal(InventoryRefusal.None, w.Equip(0));
        Assert.Equal("item.gambison", w.Inventory.Equipped["chest"]);
    }

    [Fact]
    public void Un_loup_calme_tout_pres_ou_engage_empeche_toujours_de_s_equiper_et_le_journal_le_nomme()
    {
        WorldSession w = Open((-4, 14.5));
        Assert.True(w.InCombatForGear);
        Assert.StartsWith("loup1 (", w.GearCombatHolder);
        Assert.Equal(InventoryRefusal.InCombat, w.Equip(0));
        Assert.Equal(InventoryRefusal.InCombat, w.Unequip("weapon"));
    }

    // --- Bête bloquée (moteur seul) -----------------------------------------------------------------------------------------------------

    /// <summary>
    /// Le personnage immobile au sud de la porte du moulin, à l'aggro de <c>loup2</c> (le premier loup éloigné, pour ne laisser que lui) ;
    /// porte condamnée ou ouverte (passage du moulin). Rend le nombre de secondes jusqu'à la laisse de <c>loup2</c> (null : pas de laisse en
    /// <paramref name="seconds"/>), l'écart entre les centres à ce moment, et ses secondes d'engagement avant.
    /// </summary>
    private static (double? LeashedAfter, double Distance, double EngagedFor) AtTheGate(bool open, double seconds)
    {
        ZoneDefinition zone = Zone(-2, 16.5, sc =>
        {
            foreach (JsonNode? c in sc["data"]!["combatants"]!.AsArray())
                if ((string)c!["id"]! == "loup1") c["position"] = new JsonArray(-30, -30);
        });
        var consumed = new List<string> { PlayerCharacters.PlacesKey };
        if (open) consumed.Add(zone.PassageKey("moulin"));
        var w = new WorldSession(new WorldSave("zone.vallons", 0, 0, consumed, V11TestData.Hero(0).WithStory(SavedStory.Empty)), zone, ShippedData,
            Progression, ItemsCatalog, Book(zone), null);
        double t = 0, engagedFor = 0;
        for (; t < seconds; t += 0.05)
        {
            SessionStep step = w.Step();
            CombatantView wolf = w.Zone.Engine.View("loup2");
            if (wolf.Engaged) engagedFor += 0.05;
            GroundVector a = wolf.Position!.Value, b = w.Zone.Engine.View(w.CombatantId).Position!.Value;
            double d = Math.Sqrt(Math.Pow((a.X.Raw - b.X.Raw) / (double)Fixed.One.Raw, 2) + Math.Pow((a.Z.Raw - b.Z.Raw) / (double)Fixed.One.Raw, 2));
            if (step.Population.Any(e => e.Kind == PopulationEventKind.Leashed && e.Creature == "loup2")) return (t, d, engagedFor);
            if (t + 0.05 >= seconds) return (null, d, engagedFor);
        }
        return (null, double.NaN, engagedFor);
    }

    [Fact]
    public void Bloque_derriere_la_porte_condamnee_le_loup_lache_apres_le_delai_dans_sa_laisse()
    {
        (double? leashed, double distance, double engagedFor) = AtTheGate(open: false, 30);
        Assert.NotNull(leashed);
        // Pas la laisse (20 m entre les bords) : il lâche tout près du personnage, contre la porte ; pas avant d'avoir attendu le délai.
        Assert.InRange(distance, 0, 8);
        Assert.InRange(engagedFor, ZonePopulations.StalledMs / 1000.0, ZonePopulations.StalledMs / 1000.0 + 4);
    }

    [Fact]
    public void Porte_ouverte_le_loup_rejoint_le_personnage_et_ne_lache_pas()
    {
        (double? leashed, double distance, double engagedFor) = AtTheGate(open: true, 20);
        Assert.Null(leashed);
        Assert.InRange(distance, 0, 2.5);   // au contact : il se bat
        Assert.True(engagedFor > 15);
    }
}
