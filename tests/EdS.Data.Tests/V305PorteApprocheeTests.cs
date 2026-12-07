using System.Text.Json.Nodes;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Zones;
using EdS.World;
using EdS.Runtime;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.05 (3e partie) : zone suivante préparée en approchant d'une porte. <see cref="AdventureSession.ArrivalMap"/> donne la carte que la
/// porte passée donnera (même signature, même espace : le sol préparé d'avance est repris, sa clé en dépend), sans rien changer à
/// l'aventure (zone, carte, sauvegarde) ; rien pour une pièce, une porte inconnue.
/// </summary>
[Trait("Category", "World")]
public sealed class V305PorteApprocheeTests : IDisposable
{
    private static readonly string Scenarios = Path.Combine(AppContext.BaseDirectory, "scenarios");
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v305p_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    /// <summary>Aventure dans l'Envers, au point sûr posé à 1,5 m de la faille des Vallons (données copiées, comme V251aEnversTests).</summary>
    private (AdventureSession Adventure, string Save) AtTheRift()
    {
        string data = Path.Combine(_folder, "data", "v0"), scenarios = Path.Combine(_folder, "scenarios");
        foreach ((string from, string to) in new[] { (DataDirectory, data), (Scenarios, scenarios) })
            foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            {
                string target = Path.Combine(to, Path.GetRelativePath(from, file));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target, true);
            }
        string p = ZoneJsonReader.PathIn(data, "zone.envers_vallons");
        JsonObject root = JsonNode.Parse(File.ReadAllText(p))!.AsObject();
        root["data"]!["safePoints"]![0]!["position"] = new JsonArray(1640.0, -453.5);
        File.WriteAllText(p, root.ToJsonString());
        string save = Path.Combine(_folder, "partie", "sauvegarde.json");
        Directory.CreateDirectory(Path.GetDirectoryName(save)!);
        SaveStore.Write(save, new WorldSave("zone.envers_vallons", 0, 0, Array.Empty<string>(), V11TestData.Hero()));
        AdventureSession a = V11TestData.Adventure(save, data, scenarios);
        a.DrainMessages();
        return (a, save);
    }

    [Fact]
    public void La_carte_d_arrivee_est_celle_de_la_porte_passee_et_rien_ne_change_avant()
    {
        (AdventureSession a, string save) = AtTheRift();
        string zone = a.CurrentZone, here = a.Map.Signature;
        int opened = a.Opened, changes = a.MapChanges;
        byte[] saved = File.ReadAllBytes(save);

        AdventureMap? arrival = a.ArrivalMap("faille_des_vallons");

        Assert.NotNull(arrival);
        Assert.False(arrival!.Envers);
        Assert.NotNull(arrival.Space);
        // Rien n'a changé dans l'aventure : zone, session, carte (la même, pas refaite) et sauvegarde.
        Assert.Equal(zone, a.CurrentZone);
        Assert.Equal(opened, a.Opened);
        Assert.Equal(changes, a.MapChanges);
        Assert.Equal(here, a.Map.Signature);
        Assert.Equal(changes, a.MapChanges);
        Assert.Equal(saved, File.ReadAllBytes(save));
        Assert.Empty(a.DrainMessages());

        Assert.Equal("faille_des_vallons", a.DoorInReach!.Id);
        Assert.True(a.UseDoor(), string.Join(" | ", a.DrainMessages()));
        Assert.Equal("zone.vallons", a.CurrentZone);
        // La porte passée : même carte (signature, espace, aire entière) que celle préparée.
        Assert.Equal(arrival.Signature, a.Map.Signature);
        Assert.Equal(arrival.Whole.Signature, a.Map.Whole.Signature);
        Assert.Equal(arrival.Space!.Min, a.Map.Space!.Min);
        Assert.Equal(arrival.Space.Max, a.Map.Space.Max);
        Assert.NotSame(arrival, a.Map);
        Assert.True(a.Map.Whole.SameContent(arrival.Whole));
    }

    [Fact]
    public async Task La_carte_d_arrivee_se_prepare_sur_un_autre_fil_et_donne_le_meme_relief()
    {
        (AdventureSession a, _) = AtTheRift();
        AdventureMap arrival = a.ArrivalMap("faille_des_vallons")!;
        MapWarmup.Prepared prepared = await Task.Run(() => MapWarmup.Prepare(arrival, null));
        Assert.Same(arrival.Whole, prepared.Whole);
        Assert.True(prepared.Fits(arrival));
        Assert.False(prepared.Relief.IsFlat);
        Assert.True(a.UseDoor(), string.Join(" | ", a.DrainMessages()));
        // Reprise par la vraie carte (MapWarmup.Prepare avec les cartes connues) : même contenu, adopté.
        MapWarmup.Prepared again = MapWarmup.Prepare(a, new[] { prepared });
        Assert.Same(prepared.Relief, again.Relief);
    }

    [Theory]
    [InlineData(2027, 1, 15)]   // lac gelé, praticable : la carte des Vallons n'a plus la bande de glace
    [InlineData(2027, 7, 15)]   // été
    public void En_toute_saison_la_carte_d_arrivee_est_celle_de_la_porte_passee(int year, int month, int day)
    {
        // Relecture indépendante de la PR #324 : la session d'arrivée reçoit les saisons et l'instant civil, comme Commit.
        (AdventureSession a, _) = AtTheRift();
        a.SetCivilTime(new DateTimeOffset(year, month, day, 12, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds());
        AdventureMap arrival = a.ArrivalMap("faille_des_vallons")!;
        Assert.True(a.UseDoor(), string.Join(" | ", a.DrainMessages()));
        Assert.Equal(arrival.Signature, a.Map.Signature);
    }

    [Fact]
    public void Rien_pour_une_porte_inconnue_ni_une_piece()
    {
        (AdventureSession a, _) = AtTheRift();
        Assert.Null(a.ArrivalMap("porte_qui_n_existe_pas"));
        Assert.Throws<ArgumentNullException>(() => a.ArrivalMap(null!));
        Assert.True(a.UseDoor(), string.Join(" | ", a.DrainMessages()));
        // Dans les Vallons : la porte du moulin mène à une pièce (pas de sol à préparer).
        Assert.Null(a.ArrivalMap("porte_moulin_interieur"));
        // V3.05 (8e partie) : un dessous, si (son décor se construit caché pendant l'approche).
        AdventureMap? sewers = a.ArrivalMap("porte_egouts_marche");
        Assert.NotNull(sewers);
        Assert.True(sewers!.Underground);
    }

    [Fact]
    public void Le_relief_d_une_zone_ne_depend_pas_de_l_heure_de_la_visite()
    {
        // Relecture indépendante de la PR #329 : le relief des Vallons s'aplanit aux places de jour des villageois (pas à celles de l'heure).
        (AdventureSession a, _) = AtTheRift();
        Assert.True(a.UseDoor(), string.Join(" | ", a.DrainMessages()));
        AdventureMap map = a.Map;
        Assert.NotEmpty(a.NpcsByDay());
        Assert.All(a.NpcsByDay(), n => Assert.Contains((n.X, n.Z), map.ReliefClearings));
        Assert.All(a.SafePoints(), s => Assert.Contains((s.X, s.Z), map.ReliefClearings));
    }

    [Fact]
    public void L_arrivee_d_une_porte_est_la_ou_le_personnage_parait()
    {
        (AdventureSession a, _) = AtTheRift();
        Assert.Throws<ArgumentNullException>(() => a.ArrivalPoint(null!));
        Assert.Null(a.ArrivalPoint("porte_qui_n_existe_pas"));
        (double X, double Z) at = a.ArrivalPoint("faille_des_vallons")!.Value;
        Assert.True(a.UseDoor(), string.Join(" | ", a.DrainMessages()));
        a.Advance(0.05);
        Assert.True(a.TryPlayerPosition(out double x, out double z));
        Assert.True(Math.Abs(x - at.X) < 6 && Math.Abs(z - at.Z) < 6, $"{x},{z} contre {at.X},{at.Z}");
    }
}
