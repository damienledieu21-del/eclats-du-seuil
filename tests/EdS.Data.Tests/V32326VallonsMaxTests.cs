using System.Text.Json.Nodes;
using EdS.Data.Exploration;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Seasons;
using EdS.Data.Zones;
using EdS.Domain.Numerics;
using EdS.Domain.Time;
using EdS.Runtime;
using EdS.Tools.Saves;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23.26 (décision de Damien du 19 décembre 2026, 14 h 33 : « Oui » au dernier lot « Vallons au max ») : les <b>Échos de la brume</b>
/// viennent dans le jeu (volumes de brume du contenu saisonnier en version 3, tirage du jour au taux de la saison, au plus deux par volume) ;
/// le <b>coffre des bergers</b> se montre enfoui sous la neige l'hiver ; la <b>neige qui tombe</b> ne traverse plus les toits, se pose en fine
/// couche et a son propre son (affichage seulement). Lieux d'essai « echos » et « coffre-bergers ».
/// </summary>
[Trait("Category", "World")]
public sealed class V32326VallonsMaxTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v32326_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private static readonly string Data = Path.Combine(AppContext.BaseDirectory, "data", "v0");
    private static readonly string Scenarios = Path.Combine(AppContext.BaseDirectory, "scenarios");

    /// <summary>Hiver (15 janvier 2027, midi à Paris), automne (15 octobre 2026), été (15 juillet 2026).</summary>
    private static readonly long Winter = EssaiSave.WinterProbe,
        Autumn = new DateTimeOffset(2026, 10, 15, 12, 0, 0, TimeSpan.FromHours(2)).ToUnixTimeSeconds(),
        Summer = new DateTimeOffset(2026, 7, 15, 12, 0, 0, TimeSpan.FromHours(2)).ToUnixTimeSeconds();

    private static readonly Lazy<ZoneDefinition> Vallons = new(() => ZoneJsonReader.ReadLinked(DataDirectory, "zone.vallons", Scenarios, ShippedData,
        ItemJsonReader.ReadFile(ItemJsonReader.PathIn(DataDirectory), ShippedData).Catalog!).Zones[0]);

    private static readonly Lazy<SeasonBook> Book = new(() =>
    {
        SeasonLoadResult r = SeasonJsonReader.ReadFile(SeasonJsonReader.PathIn(DataDirectory), Vallons.Value);
        Assert.True(r.IsValid, r.Report.ToString());
        return r.Book!;
    });

    private static SeasonLoadResult Mutated(Action<JsonObject> mutate)
    {
        JsonObject root = JsonNode.Parse(File.ReadAllText(SeasonJsonReader.PathIn(DataDirectory)))!.AsObject();
        mutate(root);
        // V3.24.5 : un contenu d'avant la version 4 n'a pas de crue des gués.
        if (root["schemaVersion"] is JsonValue v && v.TryGetValue(out int version) && version < SeasonValidator.CurrentSchemaVersion) root["data"]?.AsObject().Remove("flood");
        return SeasonJsonReader.Read(root.ToJsonString(), Vallons.Value);
    }

    private static string First(SeasonLoadResult r)
    {
        Assert.False(r.IsValid);
        return r.Report.Errors[0].Path;
    }

    private static JsonObject Echoes(JsonObject root) => root["data"]!["mistEchoes"]!.AsObject();

    private static string[] AllEchoes => Book.Value.MistVolumes.SelectMany(v => v.Creatures).ToArray();

    // ---- Contenu et validation ---------------------------------------------------------------------------------------------------

    [Fact]
    public void Volumes_livres_cinq_lieux_deux_echos_chacun_au_bon_lieu()
    {
        SeasonBook b = Book.Value;
        Assert.Equal((4, "0.6.0-provisoire"), (b.SchemaVersion, b.ContentVersion));
        Assert.Equal(new[] { "rives_du_lac", "vallee_de_la_riviere", "marais", "champs_du_sud", "abbaye" }, b.MistVolumes.Select(v => v.Id));
        Assert.All(b.MistVolumes, v => Assert.Equal(b.MaxEchoesPerVolume, v.Creatures.Count));   // au plus deux : la décision du 15 novembre
        Assert.Equal(10, AllEchoes.Distinct().Count());
        ZoneDefinition z = Vallons.Value;
        foreach (MistVolume v in b.MistVolumes)
        {
            Place place = z.Places.Single(p => p.Id == v.Place);
            foreach (string c in v.Creatures)
            {
                Population p = z.Populations.Single(x => x.Creature == c);
                Assert.Equal("echo", p.Family);
                Assert.Equal(new[] { "mist" }, p.Weather!.Kinds);
                Assert.Equal("loot.echo", p.Loot);   // la poussière d'écho, comme les autres échos
                Assert.True(place.Contains(p.Template.Placement!.Position), $"{c} hors de {place.Id}");
                Assert.Equal(50, p.Template.ArrivalMs);   // n'occupe pas de place de départ (comme les rares)
            }
            // Un signe par volume (le premier Écho), jamais deux.
            Assert.Equal(1, v.Creatures.Count(c => z.Populations.Single(x => x.Creature == c).Weather!.Sign != null));
        }
        Assert.Equal("text.zone.v32326.echos_brume.signe", z.Populations.Single(x => x.Creature == "loup_echo_brume_lac1").Weather!.Sign);
        Assert.Equal(("Écho de la brume", true), (DisplayNames.Of("loup_echo_brume_abbaye2_v3"), DisplayNames.IsNamed("loup_echo_brume_lac1")));
        Assert.Equal(EchoKind.Mist, EchoLooks.Of("loup_echo_brume_lac1"));
        Assert.Equal(EchoKind.Mist, EchoLooks.Of("loup_echo_brume_abbaye2_v3"));
        Assert.Equal(EchoKind.Night, EchoLooks.Of("loup_echo5"));   // les échos de brume de la V2.4 gardent leur rendu
    }

    [Fact]
    public void Refus_au_chemin_precis_et_versions()
    {
        const string vp = "$.data.mistEchoes.volumes";
        Assert.Equal(vp + "[0].place", First(Mutated(r => Echoes(r)["volumes"]![0]!["place"] = "nulle_part")));
        Assert.Equal(vp + "[1].id", First(Mutated(r => Echoes(r)["volumes"]![1]!["id"] = "rives_du_lac")));
        Assert.Equal(vp + "[0].creatures[0]", First(Mutated(r => Echoes(r)["volumes"]![0]!["creatures"]![0] = "inconnue")));
        Assert.Equal(vp + "[0].creatures[0]", First(Mutated(r => Echoes(r)["volumes"]![0]!["creatures"]![0] = "loup1")));   // pas de la famille « echo »
        Assert.Equal(vp + "[0].creatures[0]", First(Mutated(r => Echoes(r)["volumes"]![0]!["creatures"]![0] = "loup_echo1")));   // un écho de la nuit, pas de la brume
        Assert.Equal(vp + "[0].creatures[0]", First(Mutated(r => Echoes(r)["volumes"]![0]!["creatures"]![0] = "loup_echo_brume_vallee1")));   // hors de son lieu
        Assert.Equal(vp + "[1].creatures[0]", First(Mutated(r => Echoes(r)["volumes"]![1]!["creatures"]![0] = "loup_echo_brume_lac1")));   // déjà dans un volume
        Assert.Equal(vp + "[0].creatures", First(Mutated(r => Echoes(r)["volumes"]![0]!["creatures"]!.AsArray().Add("loup_echo5"))));   // trois pour deux
        Assert.Equal(vp + "[0].creatures", First(Mutated(r => Echoes(r)["volumes"]![0]!["creatures"] = new JsonArray())));
        Assert.Equal(vp, First(Mutated(r => Echoes(r)["volumes"] = new JsonArray())));
        Assert.Equal(vp, First(Mutated(r => Echoes(r).Remove("volumes"))));   // obligatoire en version 3
        Assert.Equal(vp + "[0].id", First(Mutated(r => Echoes(r)["volumes"]![0]!["id"] = "Lac")));
        // Version 2 encore lue, sans volume (aucun Écho de la brume ne vient) ; avec des volumes, refusée.
        SeasonLoadResult v2 = Mutated(r => { r["schemaVersion"] = 2; Echoes(r).Remove("volumes"); });
        Assert.True(v2.IsValid, v2.Report.ToString());
        Assert.Empty(v2.Book!.MistVolumes);
        Assert.False(v2.Book.ChangesZone && v2.Book.CreatureSeasons.Count == 0);
        Assert.Equal(vp, First(Mutated(r => r["schemaVersion"] = 2)));
        // Un Écho de la brume ne peut pas être aussi une créature de saison.
        Assert.Equal(vp, First(Mutated(r => r["data"]!["creatures"]!.AsArray().Add(JsonNode.Parse("{\"creature\":\"loup_echo_brume_lac1\",\"seasons\":[\"autumn\"]}")))));
    }

    [Fact]
    public void Appliques_a_la_zone_marques_appeles_jamais_la_au_depart()
    {
        ZoneDefinition plain = Vallons.Value;
        Assert.All(plain.Populations, p => Assert.Null(p.MistEcho));   // la zone seule ne les connaît pas
        ZoneDefinition applied = Book.Value.ApplyTo(plain);
        foreach (MistVolume v in Book.Value.MistVolumes)
            for (int i = 0; i < v.Creatures.Count; i++)
            {
                Population p = applied.Populations.Single(x => x.Creature == v.Creatures[i]);
                Assert.Equal((v.Id, i), (p.MistEcho!.Volume, p.MistEcho.Slot));
                Assert.True(p.Summoned && p.Timed);
            }
        Assert.Equal(AllEchoes.Length, applied.Populations.Count(p => p.MistEcho != null));
        Assert.Null(applied.Populations.Single(p => p.Creature == "loup_echo5").MistEcho);   // les échos de brume de la V2.4 restent comme avant
        // Ni au départ par la brume, ni par beau temps : ils arrivent quand le tirage du jour les veut.
        foreach (WeatherKind w in new[] { WeatherKind.Mist, WeatherKind.Clear })
            Assert.DoesNotContain(ZoneSetups.For(applied, Array.Empty<string>(), DayPhase.Dawn, w, Season.Autumn).Combatants, c => AllEchoes.Contains(c.Id));
        // Renforcée par la corruption, la zone les garde (et garde ses rares nommées : revue V3.23.26 de Strengthened).
        ZoneDefinition strong = applied.Strengthened(_ => 150);
        Assert.Equal(AllEchoes.Length, strong.Populations.Count(p => p.MistEcho != null));
        Assert.Equal(applied.Populations.Count(p => p.Rare != null), strong.Populations.Count(p => p.Rare != null));
        Assert.True(applied.Populations.Count(p => p.Rare != null) > 0);
    }

    // ---- Tirage du jour ------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Tirage_deterministe_au_taux_de_la_saison_automne_plus_fort()
    {
        Assert.Equal("zone.vallons/brume/12/loup_echo_brume_lac1", MistEchoes.Key("zone.vallons", 12, "loup_echo_brume_lac1"));
        Assert.Throws<ArgumentOutOfRangeException>(() => MistEchoes.Key("zone.vallons", -1, "x"));
        Assert.Equal(MistEchoes.Roll("zone.vallons", 40, "loup_echo_brume_marais2"), MistEchoes.Roll("zone.vallons", 40, "loup_echo_brume_marais2"));
        Assert.False(MistEchoes.Comes("zone.vallons", 3, "loup_echo_brume_lac1", Fixed.Zero));
        Assert.True(MistEchoes.Comes("zone.vallons", 3, "loup_echo_brume_lac1", Fixed.One));   // au-delà de la borne : toujours
        SeasonBook b = Book.Value;
        const int days = 4000;
        int Count(Season s) => Enumerable.Range(0, days).Sum(d => AllEchoes.Count(c => MistEchoes.Comes("zone.vallons", d, c, b.MistEchoPresence(s))));
        double autumn = Count(Season.Autumn) / (double)(days * AllEchoes.Length), winter = Count(Season.Winter) / (double)(days * AllEchoes.Length);
        Assert.InRange(autumn, 0.38, 0.42);   // 40 %
        Assert.InRange(winter, 0.135, 0.165);   // 15 %
        // Monotone : un Écho qui vient l'hiver vient aussi l'automne (même tirage, seuil plus haut).
        for (int d = 0; d < 500; d++)
            foreach (string c in AllEchoes)
                if (MistEchoes.Comes("zone.vallons", d, c, b.MistEchoPresence(Season.Winter))) Assert.True(MistEchoes.Comes("zone.vallons", d, c, b.MistEchoPresence(Season.Autumn)));
        // Jamais plus de deux par volume, par construction (deux Échos par volume au plus).
        Assert.All(b.MistVolumes, v => Assert.True(v.Creatures.Count <= b.MaxEchoesPerVolume));
    }

    /// <summary>Premier jour (à partir de 20) dont le matin à 6 h est de brume et où <paramref name="wanted"/> tient pour le tirage de l'Écho.</summary>
    private static int MistDay(string creature, Func<uint, bool> wanted, WeatherKind kind = WeatherKind.Mist)
    {
        var clock = new WorldClock(50);
        for (int d = 20; d < 3000; d++)
        {
            WorldTime t = clock.At(EssaiSave.TickAt(d, 6 * 60));
            if (WorldWeather.At(AdventureSession.ZoneId, t).Kind == kind && wanted(MistEchoes.Roll("zone.vallons", t.Day, creature))) return d;
        }
        throw new InvalidOperationException("aucun jour");
    }

    private AdventureSession At(int day, int minute, long utc)
    {
        string save = Path.Combine(_folder, Guid.NewGuid().ToString("N"), "sauvegarde.json");
        Directory.CreateDirectory(Path.GetDirectoryName(save)!);
        SaveStore.Write(save, new WorldSave("zone.vallons", EssaiSave.TickAt(day, minute), 0, Array.Empty<string>(), V11TestData.Hero()));
        AdventureSession a = AdventureSession.LoadAt(DataDirectory, Scenarios, save, utc);
        a.Advance(0.05);
        return a;
    }

    [Fact]
    public void Dans_le_jeu_par_la_brume_au_taux_de_la_saison_reelle()
    {
        const string echo = "loup_echo_brume_champs1";
        int sure = MistDay(echo, r => r < 1500);            // vient en toute saison
        int autumnOnly = MistDay(echo, r => r >= 1500 && r < 4000);   // vient l'automne, pas l'hiver
        int never = MistDay(echo, r => r >= 4000);           // jamais
        int clear = MistDay(echo, r => r < 1500, WeatherKind.Clear);   // tirage bon, mais pas de brume
        bool Available(int day, long utc)
        {
            AdventureSession a = At(day, 6 * 60, utc);
            Population p = a.World.Definition!.Populations.Single(x => x.Creature == echo);
            Assert.NotNull(p.MistEcho);   // le contenu saisonnier est appliqué à la zone jouée
            return a.World.IsAvailable(p);
        }
        Assert.True(Available(sure, Winter));
        Assert.True(Available(autumnOnly, Autumn));
        Assert.False(Available(autumnOnly, Winter));
        Assert.False(Available(never, Autumn));
        Assert.False(Available(clear, Summer));
        // Les Échos du jour : liste déterministe, dans l'ordre des volumes.
        AdventureSession s = At(sure, 6 * 60, Winter);
        Assert.Contains(echo, s.World.MistEchoesToday);
        Assert.Equal(s.World.MistEchoesToday, At(sure, 6 * 60, Winter).World.MistEchoesToday);
    }

    [Fact]
    public void Lieu_d_essai_echos_l_echo_vient_dans_la_partie_rechargee()
    {
        EssaiSaveResult r = EssaiSave.Build(Data, Scenarios, EssaiSave.EchoPlace, Winter);
        Assert.Contains(r.Summary, l => l.StartsWith("Écho de la brume « loup_echo_brume_", StringComparison.Ordinal) && l.Contains("présent", StringComparison.Ordinal));
        Assert.Equal(r.Text, EssaiSave.Build(Data, Scenarios, EssaiSave.EchoPlace, Winter).Text);   // déterministe
        Assert.True(EssaiSave.IsDynamic(EssaiSave.EchoPlace));
        Assert.Contains(EssaiSave.EchoPlace, EssaiSave.Usage, StringComparison.Ordinal);
        Assert.Contains(EssaiSave.ShepherdsChestPlace, EssaiSave.Usage, StringComparison.Ordinal);
    }

    // ---- Coffre des bergers sous la neige d'hiver -----------------------------------------------------------------------------

    [Fact]
    public void Coffre_des_bergers_enfoui_l_hiver_degage_par_F_ordinaire_ensuite()
    {
        // En jeu, au lieu d'essai : l'hiver, le coffre est enfoui ; F (à portée) le dégage et l'ouvre ; hors de l'hiver, coffre ordinaire.
        EssaiSaveResult built = EssaiSave.Build(Data, Scenarios, EssaiSave.ShepherdsChestPlace, Winter);
        string path = Path.Combine(_folder, "coffre.json");
        Directory.CreateDirectory(_folder);
        File.WriteAllText(path, built.Text);
        AdventureSession a = AdventureSession.LoadAt(Data, Scenarios, path, Winter);
        a.Advance(0.05);
        ExplorationBook book = a.Exploration!;
        DiscoveryConditions winterOnly = book.Treasures.Single(t => t.Id == EssaiSave.ShepherdsChest).Conditions;
        Assert.True(ExplorationLooks.UnderWinterSnow(winterOnly));
        // Le seul trésor des Vallons sous la neige d'hiver.
        Assert.Equal(new[] { EssaiSave.ShepherdsChest }, book.Treasures.Where(t => ExplorationLooks.UnderWinterSnow(t.Conditions)).Select(t => t.Id));
        Assert.False(ExplorationLooks.UnderWinterSnow(DiscoveryConditions.None));
        Assert.Equal(TreasureSnow.Buried, ExplorationLooks.SnowOf(winterOnly, opened: false, season: 3, outside: true));
        Assert.Equal(TreasureSnow.Dug, ExplorationLooks.SnowOf(winterOnly, opened: true, season: 3, outside: true));
        Assert.Equal(TreasureSnow.None, ExplorationLooks.SnowOf(winterOnly, opened: true, season: 0, outside: true));
        Assert.Equal(TreasureSnow.None, ExplorationLooks.SnowOf(winterOnly, opened: false, season: 3, outside: false));
        Assert.Equal(TreasureSnow.None, ExplorationLooks.SnowOf(DiscoveryConditions.None, opened: false, season: 3, outside: true));
        var dome = ExplorationLooks.Dome(0.9, 0.6, 0.7);
        Assert.True(dome.Radius > 0.54 && dome.Height > 0.7);   // couvre le coffre en entier

        ExplorationMark Mark(AdventureSession s) => s.ExplorationMarks(-165, 1070).Single(m => m.Key == "treasure/" + EssaiSave.ShepherdsChest);
        Assert.Equal((ExplorationMarkKind.Treasure, TreasureSnow.Buried), (Mark(a).Kind, Mark(a).Snow));
        Assert.Equal(EssaiSave.ShepherdsChest, a.World.TreasureInReach?.Id);   // à portée de F
        string buried = Mark(a).State;
        Assert.Equal(DiscoveryRefusal.None, a.World.OpenTreasure(EssaiSave.ShepherdsChest, out _));
        Assert.Equal((ExplorationMarkKind.TreasureOpened, TreasureSnow.Dug), (Mark(a).Kind, Mark(a).Snow));
        Assert.NotEqual(buried, Mark(a).State);   // la marque se refait (dôme ôté)
        a.Save();
        AdventureSession spring = AdventureSession.LoadAt(Data, Scenarios, path, Summer);
        spring.Advance(0.05);
        Assert.Equal((ExplorationMarkKind.TreasureOpened, TreasureSnow.None), (Mark(spring).Kind, Mark(spring).Snow));
        // Hors de l'hiver, jamais ouvert : il n'est pas là.
        File.WriteAllText(path, built.Text);
        AdventureSession summer = AdventureSession.LoadAt(Data, Scenarios, path, Summer);
        summer.Advance(0.05);
        Assert.DoesNotContain(summer.ExplorationMarks(-165, 1070), m => m.Key == "treasure/" + EssaiSave.ShepherdsChest);
    }

    // ---- Neige qui tombe : se pose, s'abrite, son propre son ------------------------------------------------------------------

    [Fact]
    public void La_neige_se_pose_doucement_et_fond_sans_jamais_descendre_sous_la_neige_de_plaine()
    {
        Assert.Equal(0, SnowfallLooks.Settle(0, 0, 10));
        double half = SnowfallLooks.Settle(0, 1, SnowfallLooks.FillSeconds / 2);
        Assert.Equal(SnowfallLooks.FreshCap / 2, half, 6);
        Assert.Equal(SnowfallLooks.FreshCap, SnowfallLooks.Settle(half, 1, 10_000));   // bornée
        Assert.True(SnowfallLooks.Settle(half, 0.5, 30) < SnowfallLooks.Settle(half, 1, 30));   // chute plus faible : plus lent
        Assert.True(SnowfallLooks.Settle(half, 0, 60) < half && SnowfallLooks.Settle(half, 0, 60) > 0);   // fond doucement
        Assert.Equal(0, SnowfallLooks.Settle(half, 0, SnowfallLooks.MeltSeconds));
        Assert.Equal(half, SnowfallLooks.Settle(half, 1, double.NaN));
        Assert.Equal(half, SnowfallLooks.Settle(half, 1, -1));
        Assert.True(SnowfallLooks.FreshCap < SeasonLook.WinterSnow);   // une fine couche, moins que la plaine à son plein
        // Au sol : jamais moins que la neige de la saison ; rien à l'abri ni là où il ne neige pas (Envers, été).
        Assert.Equal(SeasonLook.WinterSnow, SnowfallLooks.GroundSnow(SeasonLook.WinterSnow, SnowfallLooks.FreshCap, 1, true), 6);
        Assert.Equal(SnowfallLooks.FreshCap, SnowfallLooks.GroundSnow(0.1, SnowfallLooks.FreshCap, 1, true), 6);
        Assert.Equal(0.1, SnowfallLooks.GroundSnow(0.1, SnowfallLooks.FreshCap, 1, false), 6);
        Assert.Equal(0, SnowfallLooks.GroundSnow(0, SnowfallLooks.FreshCap, 0, true));
        Assert.Equal(SnowfallLooks.FreshCap / 2, SnowfallLooks.GroundSnow(0, SnowfallLooks.FreshCap, 0.5, true), 6);   // pluie et neige mêlées
    }

    [Fact]
    public void Neige_fraiche_du_col_jamais_sur_la_plaine_et_sans_dependre_de_la_camera()
    {
        // Revue Codex de la PR #399 : au printemps, seule la neige du col est là ; une chute au col pose sa neige fraîche dans la globale du
        // col (masquée sous sa limite par les shaders), jamais dans celle de la plaine ; et rien ne dépend de la hauteur de la caméra.
        var passOnly = new SeasonLook(0.5f, 0.5f, 0.5f, 0.6f, 0f, 0f, 0, 1f, SeasonLook.WinterSnow / 2, 220f);
        Assert.Equal(0, SnowfallLooks.LowlandShare(passOnly));
        Assert.Equal(0.5, SnowfallLooks.PassShare(passOnly), 6);
        Assert.True(SnowfallLooks.SnowShare(passOnly, 400) > 0 && SnowfallLooks.SnowShare(passOnly, 0) == 0);   // il neige au col, pas en bas
        (double lowland, double pass) = SnowfallLooks.Ground(passOnly, SnowfallLooks.FreshCap, true);
        Assert.Equal(0, lowland);   // la plaine ne blanchit pas
        Assert.Equal(Math.Max(SeasonLook.WinterSnow / 2, SnowfallLooks.FreshCap * 0.5), pass, 5);
        // L'hiver installé : la plaine prend la neige fraîche (et le col aussi, s'il est enneigé).
        var winter = new SeasonLook(0.5f, 0.5f, 0.5f, 0.6f, 0.1f, 0f, 3, 1f, SeasonLook.WinterSnow, 220f);
        Assert.Equal(SnowfallLooks.FreshCap, SnowfallLooks.Ground(winter, SnowfallLooks.FreshCap, true).Lowland, 5);
        Assert.Equal(SeasonLook.WinterSnow, SnowfallLooks.Ground(winter, SnowfallLooks.FreshCap, true).Pass, 5);
        // À l'abri : la neige de la saison seulement.
        Assert.Equal(0.1, SnowfallLooks.Ground(winter, SnowfallLooks.FreshCap, false).Lowland, 5);
        Assert.Equal(SeasonLook.WinterSnow, SnowfallLooks.Ground(winter, SnowfallLooks.FreshCap, false).Pass, 5);
    }

    [Fact]
    public void Les_flocons_ne_traversent_pas_les_toits()
    {
        Assert.True(SnowfallLooks.Roofed("maison_berger_bergers"));
        Assert.True(SnowfallLooks.Roofed("auberge"));
        Assert.True(SnowfallLooks.Roofed("moulin"));
        Assert.True(SnowfallLooks.Roofed("tente1"));
        Assert.False(SnowfallLooks.Roofed("bois_nord"));   // massif d'arbres
        Assert.False(SnowfallLooks.Roofed("mur_nef_abbaye_1"));   // ruine sans toit
        Assert.False(SnowfallLooks.Roofed("haie_roseliere_marais_1"));
        Assert.False(SnowfallLooks.Roofed(null));
        Assert.Equal(4.2 + 3, SnowfallLooks.RoofTop("maison1"), 6);
        var shelter = new SnowShelter(38);
        Assert.True(shelter.Stale(0, 0));
        Assert.False(shelter.Covered(0, 0, 0));
        var house = new (double X, double Z)[] { (2, 2), (8, 2), (8, 7), (2, 7) };
        var roofs = new List<(string, IReadOnlyList<(double X, double Z)>)> { ("maison_essai", house), ("haie_essai", new (double, double)[] { (-6, -6), (-2, -6), (-2, -5), (-6, -5) }) };
        shelter.Build(0, 0, roofs, (x, z) => 1.0);
        Assert.Equal(1, shelter.Roofs);   // la haie n'a pas de toit
        Assert.True(shelter.Covered(5, 3, 4.5));   // dans la maison
        Assert.True(shelter.Covered(8.3, 5, 4.5));   // sous le débord
        Assert.False(shelter.Covered(5, 9, 4.5));   // au-dessus du toit : il tombe encore, il s'y posera
        Assert.Equal(1 + 7.2, shelter.RoofAt(5, 4.5)!.Value, 5);
        Assert.False(shelter.Covered(12, 1, 4.5));   // à ciel ouvert
        Assert.False(shelter.Covered(-4, 0, -5.5));   // la haie ne couvre rien
        Assert.False(shelter.Stale(4, -4));
        Assert.True(shelter.Stale(5, 0));   // la caméra s'éloigne d'un huitième du côté : à refaire
        // Relecture de la PR #399 : entre deux constructions, la boîte des flocons (PC : 30 m de côté) reste dans la grille (côté + 12 m).
        var pc = new SnowShelter(SnowfallLooks.Profile(DeviceTier.Full).Area + 12);
        Assert.True(pc.Side / 2 >= pc.RebuildDistance + SnowfallLooks.Profile(DeviceTier.Full).Area / 2);
        Assert.Throws<ArgumentOutOfRangeException>(() => new SnowShelter(1));
        // Tous les obstacles à toit du village des Vallons couvrent leur propre centre (grille centrée sur eux).
        foreach (var o in Vallons.Value.Setup.Space!.Obstacles.Where(o => SnowfallLooks.Roofed(o.Id) && o.Points.Count >= 3).Take(40))
        {
            var pts = o.Points.Select(p => (p.X.Raw / 1e4, p.Z.Raw / 1e4)).ToArray();
            double cx = pts.Average(p => p.Item1), cz = pts.Average(p => p.Item2);
            var g = new SnowShelter(38);
            g.Build(cx, cz, new List<(string, IReadOnlyList<(double X, double Z)>)> { (o.Id, pts) }, (x, z) => 0);
            Assert.True(g.Covered(cx, 1, cz), o.Id);
        }
    }

    [Fact]
    public void Le_son_de_la_neige_doux_etouffe_sans_clic_et_nul_a_l_abri()
    {
        float[] hush = SnowfallLooks.Hush(22050, 6, 2612);
        Assert.Equal(22050 * 6, hush.Length);
        Assert.Equal(hush, SnowfallLooks.Hush(22050, 6, 2612));   // déterministe
        Assert.True(hush.Max(Math.Abs) <= 0.6f + 1e-6f);
        // Étouffé : d'un échantillon au suivant, il ne saute jamais (pas de clic, pas de grésillement), et la boucle se referme sans claquer.
        double maxStep = 0;
        for (int i = 1; i < hush.Length; i++) maxStep = Math.Max(maxStep, Math.Abs(hush[i] - hush[i - 1]));
        Assert.True(maxStep < 0.1, $"saut {maxStep}");
        Assert.True(Math.Abs(hush[0] - hush[^1]) < 0.1);
        float[] rain = WeatherCycle.Rain(22050, 6, 1106);
        double rainStep = 0;
        for (int i = 1; i < rain.Length; i++) rainStep = Math.Max(rainStep, Math.Abs(rain[i] - rain[i - 1]));
        Assert.True(maxStep < rainStep / 4);   // bien plus doux que la pluie
        Assert.Throws<ArgumentOutOfRangeException>(() => SnowfallLooks.Hush(4000, 6, 1));
        Assert.Equal(0, SnowfallLooks.HushVolume(1, sheltered: true));
        Assert.Equal(0, SnowfallLooks.HushVolume(0, sheltered: false));
        Assert.True(SnowfallLooks.HushVolume(1, false) <= 0.55 && SnowfallLooks.HushVolume(0.25, false) < SnowfallLooks.HushVolume(1, false));
    }

    // ---- Écho de la brume à l'écran ------------------------------------------------------------------------------------------

    [Fact]
    public void Echo_de_la_brume_souvenir_en_morceaux_selon_la_machine()
    {
        EchoStyle mist = EchoLooks.Style(EchoKind.Mist);
        Assert.True(mist.Solidity < EchoLooks.Style(EchoKind.Night).Solidity);   // le plus transparent des échos
        Assert.True(mist.Rim.B > mist.Rim.G && mist.Ember.R > mist.Ember.G);   // violet
        Assert.Equal((3, 2, 1), (EchoLooks.Repeats(EchoKind.Mist, DeviceTier.Full), EchoLooks.Repeats(EchoKind.Mist, DeviceTier.Modest), EchoLooks.Repeats(EchoKind.Mist, DeviceTier.Phone)));
        Assert.Equal(0, EchoLooks.Repeats(EchoKind.Night, DeviceTier.Full));
        Assert.Equal(0.5 * mist.Solidity, EchoLooks.RepeatSolidity(0, mist.Solidity), 6);
        Assert.Equal(0, EchoLooks.RepeatSolidity(EchoLooks.RepeatLife, mist.Solidity));
        Assert.True(EchoLooks.RepeatSolidity(0.3, 0.5) < EchoLooks.RepeatSolidity(0.1, 0.5));
        Assert.Equal((4, 2, 0d), (EchoLooks.ShardRate(EchoKind.Mist, false), EchoLooks.ShardRate(EchoKind.Mist, true), EchoLooks.ShardRate(EchoKind.Rift, false)));
        // L'image saute : rarement (moins d'un dixième du temps), de 0,12 à 0,3 m, jamais pour un autre écho ; toujours la même à graine égale.
        int jumps = 0, steps = 20_000;
        for (int i = 0; i < steps; i++)
        {
            double j = EchoLooks.Jump(EchoKind.Mist, 12.5, i * 0.01);
            Assert.Equal(j, EchoLooks.Jump(EchoKind.Mist, 12.5, i * 0.01));
            if (j != 0) { jumps++; Assert.InRange(Math.Abs(j), 0.12, 0.3); }
            Assert.Equal(0, EchoLooks.Jump(EchoKind.Night, 12.5, i * 0.01));
        }
        Assert.InRange(jumps / (double)steps, 0.01, 0.1);
        Assert.Equal(0, EchoLooks.Jump(EchoKind.Mist, 1, double.NaN));
    }
}
