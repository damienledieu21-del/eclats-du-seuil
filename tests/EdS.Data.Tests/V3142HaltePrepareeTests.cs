using EdS.Runtime;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.14.2 (essai joué du 10 décembre 2026) : au village, la porte de la forge et celle de l'intérieur du moulin, à 14 et 16 m de la place,
/// comptaient comme « porte proche » : la halte suivante, préparée d'avance quand un passage s'ouvre (V3.13), ne se faisait jamais là où
/// l'on fait halte. <see cref="AdventureSession.DoorPrepares"/> dit, sans construire la carte, si une porte a quelque chose à préparer ;
/// le jeu ne regarde plus que celles-là.
/// </summary>
[Trait("Category", "World")]
public sealed class V3142HaltePrepareeTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v3142_" + Guid.NewGuid().ToString("N"));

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

    [Fact]
    public void Les_pieces_du_village_n_ont_rien_a_preparer_et_DoorPrepares_suit_ArrivalMap()
    {
        AdventureSession a = NewGame();
        Assert.Equal("zone.vallons", a.CurrentZone);
        var doors = a.Doors().Select(d => d.Id).ToList();
        Assert.Contains("porte_forge", doors);
        Assert.Contains("porte_moulin_interieur", doors);
        Assert.False(a.DoorPrepares("porte_forge"));
        Assert.False(a.DoorPrepares("porte_moulin_interieur"));
        Assert.False(a.DoorPrepares("porte_qui_n_existe_pas"));
        Assert.Throws<ArgumentNullException>(() => a.DoorPrepares(null!));
        // Relecture indépendante : au moins une porte du village a quelque chose à préparer (sinon l'accord ci-dessous serait trivial).
        string outdoor = doors.First(d => a.DoorPrepares(d));
        Assert.NotNull(a.ArrivalMap(outdoor));
        // Même réponse que la carte d'arrivée, porte par porte, sans la construire.
        foreach (string door in doors.Take(12)) Assert.Equal(a.ArrivalMap(door) != null, a.DoorPrepares(door));
    }

    [Fact]
    public void Autour_de_la_place_du_village_aucune_porte_a_preparer_a_moins_de_trente_metres()
    {
        AdventureSession a = NewGame();
        // La place du village (point sûr de la halte, où s'ouvre une nouvelle partie) : les portes qui préparent quelque chose sont toutes
        // au-delà de la portée d'approche. (Tick lui-même, côté Unity, se voit dans le journal du jeu : « Porte approchée : halte suivante ».)
        Assert.True(a.TryPlayerPosition(out double px, out double pz));
        Assert.InRange(Math.Sqrt((px + 18) * (px + 18) + (pz + 12) * (pz + 12)), 0, 3);
        var preparing = a.Doors().Where(d => a.DoorPrepares(d.Id)).Select(d => (d.Id, d.X, d.Z));
        Assert.Null(DoorApproach.Nearest(preparing, -18, -12, DoorApproach.ApproachMeters));
        Assert.NotNull(DoorApproach.Nearest(a.Doors().Select(d => (d.Id, d.X, d.Z)), -18, -12, DoorApproach.ApproachMeters));
    }
}
