using EdS.Data.Merchants;
using System.Text.Json.Nodes;
using EdS.Data.Json;
using EdS.Data.Moon;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.Data.Zones;
using EdS.Domain.Time;
using EdS.Runtime;
using EdS.Tools.Saves;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.24.7 (« Nuits de lune fendue », décision 1 de Damien du 19 décembre 2026 : la nuit de lune fendue est la Nuit Rouge, une fois par mois
/// réel, annoncée la veille et au calendrier) : catalogue de la lune (<c>moon.json</c>, version 1), créatures de la Nuit Rouge, Échos de la
/// brume tous dehors, failles de la lune, marchands fermés sauf l'auberge, colporteur de l'Envers, villageois derrière leur porte
/// (histoire en schéma 20, condition <c>moon</c>), veille annoncée ; rien sans date fournie ; lieu d'essai « lune ».
/// </summary>
[Trait("Category", "World")]
public sealed class V3247LuneTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v3247_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private static readonly string Scenarios = Path.Combine(AppContext.BaseDirectory, "scenarios");

    private static readonly Lazy<ZoneDefinition> Vallons = new(() => ZoneJsonReader.ReadLinked(DataDirectory, "zone.vallons", Scenarios, ShippedData,
        V11TestData.ItemsCatalog).Zones[0]);

    private static MoonLoadResult Read(string json) => MoonJsonReader.Read(json, Vallons.Value, V11TestData.ItemsCatalog, V11TestData.ShippedMerchants, V11TestData.Texts);

    private static readonly Lazy<MoonBook> Book = new(() =>
    {
        MoonLoadResult r = MoonJsonReader.ReadFile(MoonJsonReader.PathIn(DataDirectory), Vallons.Value, V11TestData.ItemsCatalog, V11TestData.ShippedMerchants,
            V11TestData.Texts);
        Assert.True(r.IsValid, r.Report.ToString());
        return r.Book!;
    });

    private static MoonLoadResult Mutated(Action<JsonObject> mutate)
    {
        JsonObject root = JsonNode.Parse(File.ReadAllText(MoonJsonReader.PathIn(DataDirectory)))!.AsObject();
        mutate(root);
        return Read(root.ToJsonString());
    }

    private static string First(MoonLoadResult r)
    {
        Assert.False(r.IsValid);
        return r.Report.Errors[0].Path;
    }

    /// <summary>La condition de lune d'une réplique (l'autre est « déjà rencontré », comme toutes les répliques).</summary>
    private static IReadOnlyList<StoryCondition> Moon(DialogueLine line) => line.Conditions.Where(c => c.Kind == ConditionKind.Moon).ToList();

    private static JsonObject D(JsonObject root) => root["data"]!.AsObject();

    private static JsonObject Rift(JsonObject root, int i = 0) => D(root)["rifts"]![i]!.AsObject();

    /// <summary>La Nuit Rouge de janvier 2027 (le 7, de 19 h à 22 h 07 à Paris) ; dix minutes après son début.</summary>
    private static readonly RedNight January = LunarCalendar.RedNightOf(2027, 1);

    private static readonly long InRedNight = January.StartUtc + 600, Ordinary = LunarCalendar.RedNightOf(2027, 1).EndUtc + 3 * 86400,
        OmenEve = January.StartUtc - 3 * 3600;

    private AdventureSession At(int day, int minute, long? utc, string? at = null)
    {
        string save = Path.Combine(_folder, Guid.NewGuid().ToString("N"), "sauvegarde.json");
        Directory.CreateDirectory(Path.GetDirectoryName(save)!);
        SaveStore.Write(save, new WorldSave("zone.vallons", EssaiSave.TickAt(day, minute), 0, Array.Empty<string>(), V11TestData.Hero()));
        AdventureSession a = utc is long u ? AdventureSession.LoadAt(DataDirectory, Scenarios, save, u) : AdventureSession.Load(DataDirectory, Scenarios, save);
        a.Advance(0.05);
        return a;
    }

    // ---- Catalogue et validation -------------------------------------------------------------------------------------------------

    [Fact]
    public void Catalogue_livre_valide_et_ses_valeurs()
    {
        MoonBook b = Book.Value;
        Assert.Equal((3, "0.4.0-provisoire", "zone.vallons"), (b.SchemaVersion, b.ContentVersion, b.ZoneId));
        Assert.Equal(new[] { "garde_reflet_lune1", "garde_reflet_lune2", "garde_reflet_lune3", "garde_reflet_lune4" }, b.Creatures);
        Assert.True(b.MistEchoes);
        Assert.Equal(new[] { "lune_faille_bourg", "lune_faille_moulin", "lune_faille_lac" }, b.Rifts.Select(e => e.Id));
        Assert.All(b.Rifts, e =>
        {
            Assert.True(e.RedNight);
            Assert.Equal((WorldEventKind.Rift, 1, 100, 0, 22 * 60, 0, 360), (e.Kind, e.EveryDays, e.ChancePercent, e.FirstDay, e.StartMinute, e.SpreadMinutes, e.DurationMinutes));
            Assert.Null(e.Scar);
            Assert.Null(e.LostFact);
            Assert.Equal(0, e.AftermathMinutes);
            Assert.Equal("fact.v3247.lune.faille_refermee", e.Reward!.Fact);
        });
        Assert.Equal(new[] { "merchant.auberge" }, b.OpenMerchants);
        Assert.Equal("merchant.colporteur_envers", b.Peddler);
        Assert.Equal(("text.v3247.lune.signe.rouge", "text.v3247.lune.signe.veille", "text.v3247.lune.signe.fin"), (b.RedSign, b.OmenSign, b.EndSign));
        Assert.False(b.ClosedOnRedNight("merchant.auberge"));
        Assert.False(b.ClosedOnRedNight("merchant.colporteur_envers"));
        Assert.True(b.ClosedOnRedNight("merchant.boulangerie"));
        // Les reflets : de la nuit, sur les routes, arrivant en route, butin de la Nuit Rouge.
        foreach (string c in b.Creatures)
        {
            Population p = Vallons.Value.Populations.Single(x => x.Creature == c);
            Assert.True(p.Hours!.IsActive(0));
            Assert.Equal(50, p.Template.ArrivalMs);
            Assert.Equal("loot.lune_fendue", p.Loot);
            Assert.False(p.RedNight);   // la zone seule ne les connaît pas
        }
        Assert.Equal(("Reflet de la lune rouge", true), (DisplayNames.Of("garde_reflet_lune3_v2"), DisplayNames.IsNamed("garde_reflet_lune1")));
        Assert.True(EchoLooks.FromEnvers("garde_reflet_lune2"));
    }

    [Fact]
    public void Applique_a_la_zone_reflets_appeles_failles_ajoutees_une_fois()
    {
        ZoneDefinition plain = Vallons.Value;
        Assert.DoesNotContain(plain.Events, e => e.RedNight);
        ZoneDefinition applied = Book.Value.ApplyTo(plain);
        Assert.Same(applied, Book.Value.ApplyTo(applied));   // une seule fois
        Assert.Equal(plain.Events.Count + 3, applied.Events.Count);
        Assert.Equal(4, applied.Populations.Count(p => p.RedNight));
        Assert.All(applied.Populations.Where(p => p.RedNight), p => Assert.True(p.Summoned));
        Assert.Equal(plain.Populations.Count, applied.Populations.Count);
        // Le renforcement (Érance, corruption) garde la marque.
        Assert.Equal(4, applied.Strengthened(_ => 150).Populations.Count(p => p.RedNight));
        ZoneDefinition elsewhere = ZoneJsonReader.ReadLinked(DataDirectory, "zone.vallons", Scenarios, ShippedData, V11TestData.ItemsCatalog).Zones[1];
        Assert.Throws<ArgumentException>(() => Book.Value.ApplyTo(elsewhere));
        Assert.Throws<ArgumentNullException>(() => Book.Value.ApplyTo(null!));
    }

    [Fact]
    public void Refus_au_chemin_precis()
    {
        Assert.Equal("$.data.zone", First(Mutated(r => D(r)["zone"] = "zone.ailleurs")));
        Assert.Equal("$.data.creatures[0]", First(Mutated(r => D(r)["creatures"]![0] = "inconnue")));
        Assert.Equal("$.data.creatures[1]", First(Mutated(r => D(r)["creatures"]![1] = "garde_reflet_lune1")));
        Assert.Equal("$.data.creatures[0]", First(Mutated(r => D(r)["creatures"]![0] = "loup_echo_brume_lac1")));   // déjà Écho de la brume
        Assert.Equal("$.data.creatures[0]", First(Mutated(r => D(r)["creatures"]![0] = "loup1")));   // pas de la nuit, présent au départ
        Assert.Equal("$.data.creatures", First(Mutated(r => D(r)["creatures"] = new JsonArray())));
        Assert.Equal("$.data.creatures", First(Mutated(r => D(r).Remove("creatures"))));
        Assert.Equal("$.data.rifts[0].kind", First(Mutated(r => Rift(r)["kind"] = "rift")));
        Assert.Equal("$.data.rifts[0].everyDays", First(Mutated(r => Rift(r)["everyDays"] = 3)));
        Assert.Equal("$.data.rifts[1].chancePercent", First(Mutated(r => Rift(r, 1)["chancePercent"] = 50)));
        Assert.Equal("$.data.rifts[0].lostFact", First(Mutated(r => Rift(r)["lostFact"] = "fact.v3247.perdu")));
        Assert.Equal("$.data.rifts[0].aftermathMinutes", First(Mutated(r => Rift(r)["aftermathMinutes"] = 60)));
        Assert.Equal("$.data.rifts[0].start", First(Mutated(r => Rift(r)["start"] = "21:00")));
        Assert.Equal("$.data.rifts[0].durationMinutes", First(Mutated(r => Rift(r)["durationMinutes"] = 421)));
        Assert.True(Mutated(r => Rift(r)["durationMinutes"] = 420).IsValid);   // jusqu'à 5 h pile
        // Revue Codex de la PR #416 : valeurs extrêmes, un rapport au bon chemin et jamais d'exception (aucune addition qui déborde).
        foreach (string start in new[] { "22:00", "23:59" })
            foreach (int dur in new[] { int.MaxValue, int.MaxValue - 1, int.MinValue, -1, 0 })
                Assert.Equal("$.data.rifts[0].durationMinutes", First(Mutated(r => { Rift(r)["start"] = start; Rift(r)["durationMinutes"] = dur; })));
        Assert.True(Mutated(r => { Rift(r)["start"] = "23:59"; Rift(r)["durationMinutes"] = 301; }).IsValid);   // 23 h 59 + 301 min : 5 h pile
        Assert.Equal("$.data.rifts[0].durationMinutes", First(Mutated(r => { Rift(r)["start"] = "23:59"; Rift(r)["durationMinutes"] = 302; })));
        Assert.Equal("$.data.rifts[2].id", First(Mutated(r => Rift(r, 2)["id"] = "faille_du_seuil")));   // déjà dans la zone
        Assert.Equal("$.data.rifts[1].id", First(Mutated(r => Rift(r, 1)["id"] = "lune_faille_bourg")));
        Assert.Equal("$.data.rifts[0].groups[0].creatures[0].like", First(Mutated(r => Rift(r)["groups"]![0]!["creatures"]![0]!["like"] = "personne")));
        Assert.Equal("$.data.rifts[0].reward", First(Mutated(r => Rift(r).Remove("reward"))));
        Assert.Equal("$.data.rifts", First(Mutated(r => D(r)["rifts"] = new JsonArray())));
        Assert.Equal("$.data.openMerchants[0]", First(Mutated(r => D(r)["openMerchants"]![0] = "merchant.inconnu")));
        Assert.Equal("$.data.openMerchants[0]", First(Mutated(r => D(r)["openMerchants"]![0] = "auberge")));
        Assert.Equal("$.data.peddler", First(Mutated(r => D(r)["openMerchants"]!.AsArray().Add("merchant.colporteur_envers"))));
        Assert.Equal("$.data.peddler", First(Mutated(r => D(r)["peddler"] = "merchant.personne")));
        Assert.Equal("$.data.signs.red", First(Mutated(r => D(r)["signs"]!["red"] = "text.v3247.absent")));
        Assert.Equal("$.data.signs.omen", First(Mutated(r => D(r)["signs"]!.AsObject().Remove("omen"))));
        Assert.Equal("$.data.signs.end", First(Mutated(r => D(r)["signs"]!["end"] = "pas une clé")));
        Assert.Equal("$.data.mistEchoes", First(Mutated(r => D(r)["mistEchoes"] = "oui")));
        Assert.Equal("$.schemaVersion", First(Mutated(r => r["schemaVersion"] = 4)));
        Assert.Equal("$.kind", First(Mutated(r => r["kind"] = "seasons")));
        Assert.Equal("$.data.surprise", First(Mutated(r => D(r)["surprise"] = 1)));
        // Facultatifs : sans colporteur, sans marchands ouverts, sans signe de fin, sans Échos.
        MoonLoadResult bare = Mutated(r => { D(r).Remove("peddler"); D(r).Remove("openMerchants"); D(r)["signs"]!.AsObject().Remove("end"); D(r).Remove("mistEchoes"); });
        Assert.True(bare.IsValid, bare.Report.ToString());
        Assert.Equal((null, 0, null, false), (bare.Book!.Peddler, bare.Book.OpenMerchants.Count, bare.Book.EndSign, bare.Book.MistEchoes));
        Assert.True(bare.Book.ClosedOnRedNight("merchant.auberge"));
    }

    /// <summary>Revue Codex de la PR #416 : chaque condition de faits refusée sur une faille de la lune l'est à son propre chemin.</summary>
    [Fact]
    public void Faille_de_lune_conditions_de_faits_refusees_a_leur_champ()
    {
        Assert.Equal("$.data.rifts[0].facts", First(Mutated(r => Rift(r)["facts"] = new JsonArray("fact.v3247.x"))));
        Assert.Equal("$.data.rifts[0].notFacts", First(Mutated(r => Rift(r)["notFacts"] = new JsonArray("fact.v3247.x"))));
        Assert.Equal("$.data.rifts[0].stronger", First(Mutated(r => Rift(r)["stronger"] = new JsonObject { ["fact"] = "fact.v3247.x", ["percent"] = 120 })));
    }

    [Fact]
    public void Histoire_schema_20_condition_moon()
    {
        StoryBook story = V11TestData.Book(V11TestData.Zone());
        Assert.Equal((21, "0.59.0-provisoire"), (story.SchemaVersion, story.ContentVersion));
        Npc peddler = story.Npc("npc.colporteur_envers");
        Assert.Equal(new[] { (ConditionKind.Moon, "red") }, peddler.Present.Select(c => (c.Kind, c.Id)));
        Assert.Equal("Vesprin, colporteur de l'Envers", V11TestData.Texts.Get(peddler.Name));
        // Ceux qui restent dehors : la réplique de la Nuit Rouge passe avant les autres (ceux qui rentrent ont la leur dans moon.json depuis le
        // 22 décembre 2026, V3247RepliquesRougesTests) ; leurs quêtes restent devant (entrées de dialogue), rien n'est bloqué.
        foreach (string who in new[] { "habitant", "gaspard" })
        {
            Dialogue d = story.Dialogue("dialogue." + who);
            DialogueNode node = d.Nodes.Single(n => n.Id == d.Entries.Last(e => e.Conditions.Count == 0).Node);
            Assert.Equal(new[] { (ConditionKind.Moon, "red"), (ConditionKind.Fact, "fact.met." + who) }, node.Lines[0].Conditions.Select(c => (c.Kind, c.Id)));
            Assert.True(V11TestData.Texts.Has(node.Lines[0].Text), node.Lines[0].Text);
        }
        // Versions 18 et 19 encore lues ; la condition « moon » y est refusée ; un état de lune inconnu refusé.
        Assert.Equal((21, 19, 18, 12, 8), (StoryValidator.CurrentSchemaVersion, StoryValidator.Schema19, StoryValidator.Schema18, StoryValidator.MaxLines,
            StoryValidator.MaxLinesBefore20));
        JsonObject Story() => JsonNode.Parse(File.ReadAllText(StoryJsonReader.StoryPathIn(DataDirectory)))!.AsObject();
        StoryLoadResult Read(JsonObject s) => StoryJsonReader.ReadStory(s.ToJsonString(), V11TestData.Texts, V11TestData.Zone(), V11TestData.ItemsCatalog, V16TestData.Interiors, null, V16TestData.WorldFacts);
        foreach (int version in new[] { 18, 19 })
        {
            JsonObject before = Story();
            before["schemaVersion"] = version;
            StoryLoadResult old = Read(before);
            Assert.False(old.IsValid);
            Assert.Contains(old.Report.Errors, e => e.Path.EndsWith(".if", StringComparison.Ordinal) && e.Message.Contains("moon", StringComparison.Ordinal)
                && e.Message.Contains("version 20", StringComparison.Ordinal));
        }
        // Une histoire de version 19 sans la lune (celle de main avant la V3.24.7 : 128 PNJ et dialogues au plus, 8 répliques par nœud) est lue
        // telle quelle ; plus de 8 répliques y sont refusées ; en version 18, plus de 64 PNJ refusés.
        JsonObject WithoutMoon(int version)
        {
            JsonObject s = Story();
            V257TestData.WithoutNoces(s);   // V3.25.4 : ce qui demande la version 21
            s["schemaVersion"] = version;
            JsonObject data = s["data"]!.AsObject();
            JsonArray people = data["npcs"]!.AsArray();
            people.Remove(people.Single(n => (string?)n!["id"] == "npc.colporteur_envers"));
            JsonArray dialogues = data["dialogues"]!.AsArray();
            dialogues.Remove(dialogues.Single(x => (string?)x!["id"] == "dialogue.colporteur_envers"));
            foreach (JsonNode? dialogue in dialogues)
                foreach (JsonNode? node in dialogue!["nodes"]!.AsArray())
                    if (node!["lines"] is JsonArray lines)
                        foreach (JsonNode? line in lines.ToList())
                            if (line!["conditions"]!.AsArray().Any(c => (string?)c!["if"] == "moon")
                                || ((string)line["text"]!).StartsWith("text.v325.", StringComparison.Ordinal)) lines.Remove(line);   // V3.25.1 : la lettre de trente ans, venue après
            return s;
        }
        StoryLoadResult v19 = Read(WithoutMoon(19));
        Assert.True(v19.IsValid, v19.Report.ToString());
        Assert.Equal((19, story.Npcs.Count - 1), (v19.Story!.SchemaVersion, v19.Story.Npcs.Count));
        Assert.True(v19.Story.Npcs.Count > StoryValidator.MaxNpcsBefore19);
        Assert.DoesNotContain(v19.Story.Npcs, n => n.Present.Any(c => c.Kind == ConditionKind.Moon));
        JsonObject nine = WithoutMoon(19);
        JsonArray crowded = nine["data"]!["dialogues"]!.AsArray().Select(x => x!["nodes"]![0]!).First(n => n["lines"] is JsonArray)["lines"]!.AsArray();
        while (crowded.Count < 9) crowded.Add(crowded[0]!.DeepClone());
        StoryLoadResult tooMany = Read(nine);
        Assert.False(tooMany.IsValid);
        Assert.Contains(tooMany.Report.Errors, e => e.Path.EndsWith(".lines", StringComparison.Ordinal) && e.Code == EdS.Data.Validation.ValidationCode.LimitExceeded);
        StoryLoadResult v18 = Read(WithoutMoon(18));
        Assert.False(v18.IsValid);
        Assert.Contains(v18.Report.Errors, e => e.Path == "$.data.npcs");
        JsonObject unknown = Story();
        JsonArray npcs = unknown["data"]!["npcs"]!.AsArray();
        npcs.Single(n => (string?)n!["id"] == "npc.colporteur_envers")!["present"]![0]!["id"] = "blue";
        StoryLoadResult bad = Read(unknown);
        Assert.False(bad.IsValid);
        Assert.EndsWith(".present[0].id", bad.Report.Errors[0].Path, StringComparison.Ordinal);
    }

    // ---- Règles pures ------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Regles_pures_nuit_du_monde_projetee_sur_le_temps_reel()
    {
        var clock = new WorldClock(50);
        Assert.Null(MoonRules.NightOf(new WorldTime(3, 12 * 60)));
        Assert.Equal((3 * 1440 + 1320L, 4 * 1440 + 300L), MoonRules.NightOf(new WorldTime(3, 23 * 60)));
        Assert.Equal((2 * 1440 + 1320L, 3 * 1440 + 300L), MoonRules.NightOf(new WorldTime(3, 4 * 60)));
        Assert.Equal((0L, 300L), MoonRules.NightOf(new WorldTime(0, 1 * 60)));   // avant le début du monde : ramené à 0
        Assert.Equal(1000L, MoonRules.UtcAtTick(1000, 50, 50, 50));
        Assert.Equal(1001L, MoonRules.UtcAtTick(1000, 50, 50, 70));   // 20 ticks : 1 s
        Assert.Equal(999L, MoonRules.UtcAtTick(1000, 50, 50, 49));   // vers le passé
        Assert.Equal(0L, MoonRules.UtcAtTick(0, 10, 50, 0));   // borné au calendrier
        Assert.Throws<ArgumentOutOfRangeException>(() => MoonRules.UtcAtTick(0, 0, 0, 0));
        // Une nuit du monde dure 52 min 30 s en vrai (7 h sur 24, une journée de 3 h). La date fournie au tick de 23 h du jour 10.
        long tick23 = EssaiSave.TickAt(10, 23 * 60);
        bool Red(long utc, int day, int minute) => MoonRules.RedNightAt(clock, utc, tick23, clock.At(EssaiSave.TickAt(day, minute)));
        // Fournie 10 min avant la Nuit Rouge, à 23 h : la nuit en cours finit 45 min plus tard, elle touche la Nuit Rouge.
        Assert.True(Red(January.StartUtc - 600, 10, 23 * 60));
        Assert.True(Red(January.StartUtc - 600, 11, 2 * 60));   // la même nuit
        Assert.False(Red(January.StartUtc - 600, 11, 12 * 60));   // le jour du monde : jamais
        // Fournie 50 min avant : la nuit finit 5 min avant la Nuit Rouge.
        Assert.False(Red(January.StartUtc - 3000, 10, 23 * 60));
        // Une nuit commencée dans la Nuit Rouge le reste jusqu'à l'aube, même après sa fin réelle.
        Assert.True(Red(January.EndUtc - 60, 11, 4 * 60 + 50));
        // La nuit du monde suivante (3 h plus tard en vrai) est hors de la Nuit Rouge.
        Assert.False(Red(January.EndUtc - 60, 11, 23 * 60));
        Assert.Equal(MoonSky.Red, MoonRules.SkyAt(January.StartUtc, true));
        Assert.Equal(MoonSky.Omen, MoonRules.SkyAt(January.StartUtc, false));   // la Nuit Rouge en vrai, le jour du monde
        Assert.Equal(MoonSky.Omen, MoonRules.SkyAt(January.StartUtc - 1, false));
        Assert.Equal(MoonSky.Ordinary, MoonRules.SkyAt(January.StartUtc - LunarCalendar.OmenSeconds - 1, false));
        Assert.Equal(MoonSky.Ordinary, MoonRules.SkyAt(January.EndUtc, false));
        // Chaque Nuit Rouge touche au moins une nuit du monde, quelle que soit l'heure du monde où la date arrive.
        for (int minute = 0; minute < 1440; minute += 7)
        {
            long tick = EssaiSave.TickAt(10, 8 * 60) + minute * clock.TicksPerDay / 1440;
            bool any = false;
            for (long t = tick; t < tick + 2 * clock.TicksPerDay && !any; t += clock.TicksPerDay / 96)
                any = MoonRules.RedNightAt(clock, January.StartUtc, tick, clock.At(t));
            Assert.True(any, $"minute {minute}");
        }
    }

    // ---- En jeu ------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Sans_date_ou_sans_nuit_rouge_rien_ne_deborde()
    {
        foreach (AdventureSession a in new[] { At(20, 22 * 60 + 5, null), At(20, 22 * 60 + 5, Ordinary) })
        {
            Assert.Equal(MoonSky.Ordinary, a.World.MoonSky);
            Assert.False(a.World.RedNightNow);
            foreach (Population p in a.World.Definition!.Populations.Where(p => p.RedNight)) Assert.False(a.World.IsAvailable(p));
            Assert.True(a.World.MoonClosed("merchant.colporteur_envers"));   // le colporteur n'est pas là
            Assert.False(a.World.MoonClosed("merchant.boulangerie"));
            Assert.True(a.World.NpcAway(a.World.Narrative!.Book.Npc("npc.colporteur_envers")));
            for (int i = 0; i < 20; i++) a.Advance(0.05);
            Assert.DoesNotContain(a.World.WorldEvents, v => v.Event.RedNight);
            Assert.False(a.MoonAlert);   // V3.26.1 : la ligne du lieu peut s'effacer
            Assert.Null(a.MoonLine);   // décembre : la Nuit Rouge de janvier est à plus de 7 jours (ou aucune date)
        }
        AdventureSession none = At(20, 22 * 60 + 5, null);
        Assert.Null(none.MoonCalendarText);
        Assert.False(none.MoonShown.Known);
        // Sans date fournie, la faille de la lune de cette nuit n'est pas jugée (elle attend la date) : rien n'est noté pour elle au registre
        // (la première ligne, posée à l'ouverture, ne compte que les nuits passées).
        for (int i = 0; i < 20; i++) none.Advance(0.05);
        WorldEventDefinition rift = none.World.Definition!.Events.First(e => e.RedNight);
        Assert.True(none.World.Character.Events.Single(x => x.Id == WorldEventSchedule.RegistryKey("zone.vallons", rift.Id)).Last < 20);
    }

    /// <summary>
    /// Fusion avec la V3.24.8 (PR #414) et décision de Damien du 21 décembre 2026 (vers 17 h) : les deux Échos de lune fendue (« La porte »,
    /// « La lune dans le lac ») se montrent la nuit de Nuit Rouge et la nuit de sa veille (ciel « omen »), deux soirs par mois réel ; ni une
    /// nuit ordinaire, ni sans date fournie, ni le jour ; le verdict de la nuit est celui de la lune (gardé jusqu'à l'aube) ; les autres Échos
    /// ne changent pas.
    /// </summary>
    [Fact]
    public void Echos_de_lune_fendue_la_Nuit_Rouge_et_sa_veille()
    {
        AdventureSession red = At(20, 22 * 60 + 5, InRedNight);
        EdS.Data.Exploration.ExplorationBook book = red.World.ExplorationBook!;
        EdS.Data.Exploration.EchoMemory[] moon = book.Echoes.Where(e => e.Moon).ToArray();
        Assert.Equal(new[] { "la_porte", "la_lune_dans_le_lac" }, moon.Select(e => e.Id));
        Assert.All(moon, e => Assert.Equal("zone.vallons", e.Zone));
        AdventureSession eve = At(20, 22 * 60 + 5, OmenEve);
        Assert.Equal((true, false, true), (red.World.SplitMoonNight, red.World.EveNightNow, red.World.MoonEchoNight));
        Assert.Equal((false, true, true), (eve.World.SplitMoonNight, eve.World.EveNightNow, eve.World.MoonEchoNight));
        Assert.Equal(MoonSky.Omen, eve.World.MoonSky);
        foreach (AdventureSession a in new[] { red, eve })
            foreach (EdS.Data.Exploration.EchoMemory e in moon)
            {
                Assert.True(a.World.EchoShown(e), e.Id);
                Assert.Contains(e.Id, a.World.EchoesShown.Select(x => x.Id));   // chaque partie a son catalogue
                Assert.NotEqual(EdS.World.DiscoveryRefusal.Hidden, a.World.WatchEcho(e.Id, out _));   // visible : la portée décide ensuite
            }
        // Une nuit ordinaire, la nuit juste avant la veille (elle finit avant ses 24 h) et sans date fournie (lune ordinaire) : cachés, regard
        // refusé sans rien changer.
        foreach (AdventureSession a in new[] { At(20, 22 * 60 + 5, Ordinary), At(20, 22 * 60 + 5, January.StartUtc - LunarCalendar.OmenSeconds - 3600),
            At(20, 22 * 60 + 5, null) })
        {
            Assert.False(a.World.MoonEchoNight);
            SavedCharacter before = a.World.Character;
            foreach (EdS.Data.Exploration.EchoMemory e in moon)
            {
                Assert.False(a.World.EchoShown(e), e.Id);
                Assert.DoesNotContain(e.Id, a.World.EchoesShown.Select(x => x.Id));
                Assert.Equal(EdS.World.DiscoveryRefusal.Hidden, a.World.WatchEcho(e.Id, out EdS.World.DiscoveryNotice? n));
                Assert.Null(n);
            }
            Assert.Same(before, a.World.Character);
        }
        // Le jour d'une Nuit Rouge ou de sa veille (avant la nuit du monde) : la lune fendue se voit la nuit seulement.
        foreach (long utc in new[] { InRedNight, OmenEve })
        {
            AdventureSession day = At(20, 12 * 60, utc);
            Assert.False(day.World.MoonEchoNight);
            Assert.All(moon, e => Assert.False(day.World.EchoShown(e), e.Id));
        }
        // Le verdict suit celui de la lune : une date resynchronisée ailleurs ne les fait ni disparaître ni changer de nature avant l'aube.
        red.SetCivilTime(Ordinary);
        eve.SetCivilTime(Ordinary);
        Assert.Equal((true, false), (red.World.SplitMoonNight, red.World.EveNightNow));
        Assert.Equal((false, true), (eve.World.SplitMoonNight, eve.World.EveNightNow));
        Assert.All(moon, e => Assert.True(red.World.EchoShown(e) && eve.World.EchoShown(e), e.Id));
        Assert.Equal(January, eve.World.MoonNightKept!.Value.Eve);
        Assert.Null(red.World.MoonNightKept!.Value.Eve);   // la Nuit Rouge l'emporte sur la veille
        // Les Échos qui ne demandent pas la lune ne la regardent pas.
        AdventureSession plain = At(20, 22 * 60 + 5, Ordinary);
        foreach (EdS.Data.Exploration.EchoMemory e in book.Echoes.Where(e => !e.Moon))
            Assert.Equal(red.World.EchoMoment(e), plain.World.EchoMoment(e));
    }

    /// <summary>Décision de Damien du 21 décembre 2026 : la veille touchée par un intervalle de temps réel (bornes exactes).</summary>
    [Fact]
    public void Veille_de_la_Nuit_Rouge_touchee_aux_bornes()
    {
        long s = January.StartUtc, eveStart = s - LunarCalendar.OmenSeconds;
        Assert.Null(LunarCalendar.EveTouched(eveStart - 600, eveStart));       // finit au début de la veille : pas touchée
        Assert.Equal(January, LunarCalendar.EveTouched(eveStart - 600, eveStart + 1));
        Assert.Equal(January, LunarCalendar.EveTouched(s - 600, s + 600));      // à cheval : la veille (la Nuit Rouge, elle, l'emporte en jeu)
        Assert.Null(LunarCalendar.EveTouched(s, s + 600));                      // commencé dans la Nuit Rouge : plus la veille
        Assert.Null(LunarCalendar.EveTouched(s - 600, s - 600));                // vide
        Assert.Null(LunarCalendar.EveTouched(January.EndUtc, January.EndUtc + 3600));
        // Comme la Nuit Rouge, la veille touche toujours au moins une nuit du monde entière (24 h réelles, une journée du monde dure 3 h).
        WorldClock clock = new(50);
        Assert.True(LunarCalendar.OmenSeconds > 3 * 3600);
        Assert.Equal(January, MoonRules.EveTouched(clock, OmenEve, EssaiSave.TickAt(20, 22 * 60), clock.At(EssaiSave.TickAt(20, 22 * 60 + 5))));
        Assert.Null(MoonRules.EveTouched(clock, OmenEve, EssaiSave.TickAt(20, 12 * 60), clock.At(EssaiSave.TickAt(20, 12 * 60))));   // le jour
    }

    [Fact]
    public void Nuit_rouge_reflets_echos_failles_marchands_colporteur_et_portes_closes()
    {
        AdventureSession a = At(20, 22 * 60 + 5, InRedNight);
        WorldSession w = a.World;
        Assert.Equal(MoonSky.Red, w.MoonSky);
        Assert.Equal(MoonPhase.Full, w.MoonPhaseNow);
        Assert.Equal(January, w.NextRedNight);
        foreach (Population p in w.Definition!.Populations.Where(p => p.RedNight)) Assert.True(w.IsAvailable(p), p.Creature);
        foreach (Population p in w.Definition.Populations.Where(p => p.MistEcho != null)) Assert.True(w.IsAvailable(p), p.Creature);   // tous dehors
        // Marchands : fermés, sauf l'auberge et le colporteur de l'Envers.
        Assert.True(w.MoonClosed("merchant.boulangerie"));
        Assert.True(w.MoonClosed("merchant.armurier"));
        Assert.False(w.MoonClosed("merchant.auberge"));
        Assert.False(w.MoonClosed("merchant.colporteur_envers"));
        Assert.Equal(TradeRefusal.Closed, w.TradeStatus("merchant.armurier"));
        Assert.Equal(TradeRefusal.None, w.TradeStatus("merchant.colporteur_envers"));
        Assert.False(w.NpcAway(w.Narrative!.Book.Npc("npc.colporteur_envers")));
        // Répliques sous condition « moon » : celle de la Nuit Rouge (Gaspard), pas celle de la veille.
        DialogueNode garde = w.Narrative.Book.Dialogue("dialogue.gaspard").Nodes.Single(n => n.Id == "garde");
        Assert.True(w.Narrative.Allows(Moon(garde.Lines[0])));
        Assert.False(w.Narrative.Allows(Moon(garde.Lines[1])));   // pas la veille
        // Les failles de la lune s'ouvrent (une occurrence par nuit, la nuit de lune fendue).
        for (int i = 0; i < 40; i++) a.Advance(0.05);
        Assert.Equal(new[] { "lune_faille_bourg", "lune_faille_lac", "lune_faille_moulin" },
            w.WorldEvents.Where(v => v.Event.RedNight && v.Rift != null).Select(v => v.Event.Id).OrderBy(x => x, StringComparer.Ordinal));
        // L'affichage : lune rouge, pleine ; ligne de l'écran ; calendrier.
        Assert.Equal(MoonSky.Red, a.MoonShown.Sky);
        Assert.Equal(1.0, a.MoonShown.Red);
        Assert.Equal("Nuit Rouge", a.MoonLine);
        Assert.Equal("Lune fendue : pleine lune. Prochaine Nuit Rouge : jeudi 7 janvier 2027, de 19 h à 22 h 07 (heure de Paris).", a.MoonCalendarText);
        Assert.Contains(a.DrainMessages(), m => m.StartsWith("La lune fendue rougit", StringComparison.Ordinal));
    }

    [Fact]
    public void Veille_et_jour_de_la_nuit_rouge_annonces()
    {
        AdventureSession eve = At(20, 12 * 60, OmenEve);
        Assert.Equal(MoonSky.Omen, eve.World.MoonSky);
        Assert.True(eve.MoonAlert);   // V3.26.1
        // Décision de Damien du 29 décembre 2026 : la veille et le jour même, de minuit à minuit à Paris (elle commence à 19 h).
        AdventureSession first = At(20, 12 * 60, January.StartUtc - (24 + 19) * 3600), before = At(20, 12 * 60, January.StartUtc - (24 + 19) * 3600 - 60);
        Assert.True(first.MoonAlert);
        Assert.Equal("Nuit Rouge demain soir, 19 h", first.MoonLine);
        Assert.False(before.MoonAlert);
        Assert.NotNull(before.MoonLine);   // toujours annoncée dans la semaine, mais elle s'efface avec la ligne du lieu
        Assert.Equal("Nuit Rouge ce soir, 19 h", eve.MoonLine);   // le 7 janvier à 16 h à Paris
        Assert.Contains(eve.DrainMessages(), m => m.StartsWith("La lune fendue se teinte", StringComparison.Ordinal));
        Assert.Equal(MoonLooks.OmenRed, eve.MoonShown.Red);
        DialogueNode accueil = eve.World.Narrative!.Book.Dialogue("dialogue.gaspard").Nodes.Single(n => n.Id == "garde");
        Assert.True(eve.World.Narrative.Allows(Moon(accueil.Lines[1])));
        Assert.False(eve.World.Narrative.Allows(Moon(accueil.Lines[0])));
        // La veille, le jour d'avant : « demain soir » ; une semaine avant : le jour et l'heure.
        Assert.Equal("Nuit Rouge demain soir, 19 h", At(20, 12 * 60, January.StartUtc - 20 * 3600).MoonLine);
        Assert.Equal("Nuit Rouge jeudi 7, 19 h", At(20, 12 * 60, January.StartUtc - 3 * 86400).MoonLine);
        // Le temps de la Nuit Rouge, de jour dans le monde : annoncée, pas encore là ; les marchands ouverts.
        AdventureSession day = At(20, 12 * 60, InRedNight);
        Assert.Equal(MoonSky.Omen, day.World.MoonSky);
        Assert.Equal("Nuit Rouge à la tombée de la nuit", day.MoonLine);
        Assert.True(day.MoonAlert);   // V3.26.1
        Assert.False(day.World.MoonClosed("merchant.boulangerie"));
        Assert.True(day.World.MoonClosed("merchant.colporteur_envers"));
    }

    [Fact]
    public void Faille_de_la_lune_d_une_nuit_ordinaire_notee_sans_issue_et_manquee_jamais_perdue()
    {
        AdventureSession a = At(20, 22 * 60 + 5, Ordinary);
        for (int i = 0; i < 20; i++) a.Advance(0.05);
        WorldEventDefinition rift = a.World.Definition!.Events.First(e => e.RedNight);
        SavedEvent entry = a.World.Character.Events.Single(x => x.Id == WorldEventSchedule.RegistryKey("zone.vallons", rift.Id));
        Assert.Equal((20L, EventOutcome.None, 0L, 0L), (entry.Last, entry.Outcome, entry.Won, entry.Lost));
        // Manquée (le personnage revient après une Nuit Rouge passée ailleurs) : jamais perdue.
        AdventureSession red = At(20, 22 * 60 + 5, InRedNight);
        for (int i = 0; i < 20; i++) red.Advance(0.05);
        string path = Path.Combine(_folder, "apres.json");
        WorldSave later = red.World.Save();
        SaveStore.Write(path, new WorldSave(later.Zone, EssaiSave.TickAt(23, 12 * 60), later.Sessions, later.Consumed, later.Character));
        AdventureSession back = AdventureSession.LoadAt(DataDirectory, Scenarios, path, InRedNight + 3 * 86400);
        back.Advance(0.05);
        foreach (WorldEventDefinition e in back.World.Definition!.Events.Where(e => e.RedNight))
        {
            SavedEvent x = back.World.Character.Events.Single(s => s.Id == WorldEventSchedule.RegistryKey("zone.vallons", e.Id));
            Assert.Equal(0L, x.Lost);
        }
    }

    /// <summary>
    /// Revue Codex de la PR #416 : en session continue, une faille de la lune restée ouverte jusqu'à sa fin (le joueur ne l'a pas visitée)
    /// est réglée sans issue, comme au rattrapage du chargement : ni échec compté, ni avis d'échec ou d'absence, ni cicatrice. Une faille
    /// réussie pendant la nuit garde sa réussite.
    /// </summary>
    [Fact]
    public void Faille_de_la_lune_restee_ouverte_en_session_continue_jamais_perdue()
    {
        // Le 21 à 3 h 50 du monde, pendant la Nuit Rouge : les failles de la nuit du 20 sont ouvertes, elles se ferment à 4 h.
        AdventureSession a = At(21, 3 * 60 + 50, InRedNight);
        WorldSession w = a.World;
        Assert.Equal(MoonSky.Red, w.MoonSky);
        var notices = new List<WorldEventNotice>();
        for (int i = 0; i < 40; i++) notices.AddRange(w.Step().Events);
        WorldEventDefinition[] rifts = w.Definition!.Events.Where(e => e.RedNight).ToArray();
        Assert.Equal(3, rifts.Length);
        Assert.All(rifts, e => Assert.Contains(w.WorldEvents, v => v.Event.Id == e.Id && v.Occurrence.Day == 20 && v.Rift != null));
        // L'une est réussie pendant la nuit (comme à sa fermeture par le joueur) : elle le reste après la fin de la nuit.
        WorldEventView won = w.WorldEvents.Single(v => v.Event.Id == "lune_faille_bourg");
        w.SettleEvent(won.Event, won.Occurrence, EventOutcome.Won, null, notices);
        for (int i = 0; i < 3000 && w.WorldEvents.Any(v => v.Event.RedNight); i++) notices.AddRange(w.Step().Events);
        Assert.DoesNotContain(w.WorldEvents, v => v.Event.RedNight);
        Assert.True(w.Zone.Time.Hour >= 4);
        Assert.DoesNotContain(notices, n => rifts.Any(e => e.Id == n.Event)
            && n.Kind is WorldEventNoticeKind.Lost or WorldEventNoticeKind.Missed or WorldEventNoticeKind.ScarBorn or WorldEventNoticeKind.ScarGrew);
        foreach (WorldEventDefinition e in rifts)
        {
            SavedEvent x = w.Character.Events.Single(s => s.Id == WorldEventSchedule.RegistryKey("zone.vallons", e.Id));
            Assert.Equal(e.Id == won.Event.Id ? (20L, EventOutcome.Won, 1L, 0L) : (20L, EventOutcome.None, 0L, 0L), (x.Last, x.Outcome, x.Won, x.Lost));
        }
        Assert.Single(notices, n => n.Kind == WorldEventNoticeKind.Won && n.Event == won.Event.Id);
    }

    [Fact]
    public void Lieu_d_essai_lune_la_nuit_rouge_tombe_a_22_h()
    {
        EssaiSaveResult r = EssaiSave.Build(DataDirectory, Scenarios, EssaiSave.MoonPlace, EssaiSave.RedNightProbe);
        Assert.Equal(r.Text, EssaiSave.Build(DataDirectory, Scenarios, EssaiSave.MoonPlace, EssaiSave.RedNightProbe).Text);   // déterministe
        Assert.Contains(r.Summary, l => l.StartsWith("Nuit Rouge à la date réelle : la prochaine commence le jeudi 7 janvier 2027, 19 h 00", StringComparison.Ordinal));
        Assert.Contains(EssaiSave.MoonPlace, EssaiSave.Usage, StringComparison.Ordinal);
        Assert.Equal(EssaiSave.RedNightProbe, InRedNight);
        // Le colporteur de l'Envers est bien à la place du lieu (donnée de l'histoire).
        Npc peddler = V11TestData.Book(V11TestData.Zone()).Npc("npc.colporteur_envers");
        Assert.Equal((EssaiSave.PeddlerX, EssaiSave.PeddlerZ), (peddler.Position.X.Raw / 10000.0, peddler.Position.Z.Raw / 10000.0));
        // Sans date fournie à la fabrication, rien ne se juge ; la faille de la place n'est pas notée pour cette nuit.
        Assert.All(r.Save.Character!.Events.Where(e => e.Id.Contains("/lune_faille_", StringComparison.Ordinal)), e => Assert.True(e.Last < EssaiSave.WorldDay));
        // Rechargée avec la date de la Nuit Rouge (le menu d'essai de Unity) : à 21 h 45, l'annonce ; à 22 h, la Nuit Rouge.
        string path = Path.Combine(_folder, "lune.json");
        Directory.CreateDirectory(_folder);
        File.WriteAllText(path, r.Text);
        AdventureSession a = AdventureSession.LoadAt(DataDirectory, Scenarios, path, EssaiSave.RedNightProbe);
        a.Advance(0.05);
        Assert.Equal((21, 45), (a.World.Zone.Time.Hour, a.World.Zone.Time.Minute % 60));
        Assert.Equal(MoonSky.Omen, a.World.MoonSky);
        Assert.True(a.World.NpcAway(a.World.Narrative!.Book.Npc("npc.colporteur_envers")));
        for (int i = 0; i < 4000 && a.World.Zone.Time.Phase != DayPhase.Night; i++) a.Advance(0.25);   // un quart d'heure du monde : 112,5 s de jeu
        Assert.Equal((22, 0), (a.World.Zone.Time.Hour, a.World.Zone.Time.Minute % 60));
        Assert.Equal(MoonSky.Red, a.World.MoonSky);
        Assert.False(a.World.NpcAway(a.World.Narrative.Book.Npc("npc.colporteur_envers")));
        Assert.Equal(TradeRefusal.None, a.World.TradeStatus("merchant.colporteur_envers"));
        for (int i = 0; i < 4; i++) a.Advance(0.5);
        WorldEventView bourg = a.World.WorldEvents.Single(v => v.Event.Id == "lune_faille_bourg");
        Assert.NotNull(bourg.Rift);
        Assert.Contains(a.DrainMessages(), m => m.StartsWith("La lune fendue rougit", StringComparison.Ordinal));
    }

    [Fact]
    public void Affichage_de_la_lune_par_phase()
    {
        Assert.False(MoonLooks.Of(null, MoonSky.Red).Known);
        Assert.Equal(1.0, MoonLooks.GlowOf(MoonPhase.Full));
        Assert.Equal(0.2, MoonLooks.GlowOf(MoonPhase.New), 9);
        Assert.Equal(MoonLooks.GlowOf(MoonPhase.WaxingCrescent), MoonLooks.GlowOf(MoonPhase.WaningCrescent));
        MoonLook red = MoonLooks.Of(MoonPhase.New, MoonSky.Red);
        Assert.Equal((MoonPhase.Full, 1.0, 1.0), (red.Phase, red.Red, red.Glow));   // la Nuit Rouge est toujours pleine
        Assert.Equal(MoonLooks.Red, red.Tint);
        Assert.Equal(MoonLooks.Ordinary, MoonLooks.Of(MoonPhase.FirstQuarter, MoonSky.Ordinary).Tint);
        Assert.Equal(0.0, MoonLooks.Of(MoonPhase.FirstQuarter, MoonSky.Ordinary).Red);
    }

    // ---- Relecture indépendante de la PR #416 -----------------------------------------------------------------------------------

    /// <summary>Avance l'aventure jusqu'à ce que <paramref name="until"/> soit vrai (au plus <paramref name="max"/> pas d'un quart de seconde).</summary>
    private static void AdvanceUntil(AdventureSession a, Func<bool> until, int max = 400)
    {
        for (int i = 0; i < max && !until(); i++) a.Advance(0.25);
        Assert.True(until());
    }

    [Fact]
    public void Nuit_rouge_gardee_jusqu_a_l_aube_malgre_les_dates_qui_sautent()
    {
        // La date resynchronisée toutes les 30 s alors que le monde ne tourne pas (pause, arrière-plan) : la nuit projetée glisse hors de la
        // Nuit Rouge. Le verdict de la nuit en cours reste jusqu'à l'aube : ciel, reflets, Échos, boutiques, colporteur.
        AdventureSession a = At(20, 22 * 60 + 5, InRedNight);
        WorldSession w = a.World;
        Assert.Equal(MoonSky.Red, w.MoonSky);
        long night = 20 * 1440 + 22 * 60;
        Assert.Equal(new MoonNight(night, night + 7 * 60, January), w.MoonNightKept);
        foreach (long jump in new[] { January.EndUtc + 4 * 3600, Ordinary, OmenEve, InRedNight + 86400, January.EndUtc })
        {
            a.SetCivilTime(jump);
            a.Advance(0.05);
            Assert.Equal(MoonSky.Red, w.MoonSky);
            Assert.True(w.RedNightNow);
            Assert.Equal(January, w.RedNightTonight);
            foreach (Population p in w.Definition!.Populations.Where(p => p.RedNight)) Assert.True(w.IsAvailable(p), p.Creature);
            foreach (Population p in w.Definition.Populations.Where(p => p.MistEcho != null)) Assert.True(w.IsAvailable(p), p.Creature);
            Assert.True(w.MoonClosed("merchant.boulangerie"));
            Assert.False(w.MoonClosed("merchant.colporteur_envers"));
            Assert.False(w.NpcAway(w.Narrative!.Book.Npc("npc.colporteur_envers")));
            Assert.Equal("Nuit Rouge", a.MoonLine);
        }
        // Dans l'autre sens : une nuit jugée ordinaire ne devient pas rouge en plein milieu (la Nuit Rouge tombe à la nuit suivante).
        AdventureSession b = At(20, 22 * 60 + 5, Ordinary);
        b.SetCivilTime(InRedNight);
        b.Advance(0.05);
        Assert.Equal(MoonSky.Omen, b.World.MoonSky);   // la Nuit Rouge en vrai, pas cette nuit du monde
        foreach (Population p in b.World.Definition!.Populations.Where(p => p.RedNight)) Assert.False(b.World.IsAvailable(p));
        Assert.False(b.World.MoonClosed("merchant.boulangerie"));
        // Déterministe : la même suite de dates aux mêmes ticks, les mêmes verdicts.
        AdventureSession twin = At(20, 22 * 60 + 5, InRedNight);
        foreach (long jump in new[] { January.EndUtc + 4 * 3600, Ordinary, OmenEve, InRedNight + 86400, January.EndUtc })
        {
            twin.SetCivilTime(jump);
            twin.Advance(0.05);
        }
        Assert.Equal(w.MoonNightKept, twin.World.MoonNightKept);
        // Le verdict suit le personnage d'une session à l'autre (porte, voyage) : la nuit en cours reste rouge.
        AdventureSession other = At(20, 22 * 60 + 5, Ordinary);
        Assert.Equal(MoonSky.Ordinary, other.World.MoonSky);
        other.World.CarryMoonNight(w.MoonNightKept);
        Assert.Equal(MoonSky.Red, other.World.MoonSky);
        // Celui d'une autre nuit ne compte pas : la nuit en cours est jugée avec la date fournie.
        AdventureSession stale = At(20, 22 * 60 + 5, Ordinary);
        stale.World.CarryMoonNight(new MoonNight(night - 1440, night - 1440 + 420, January));
        Assert.Equal(MoonSky.Ordinary, stale.World.MoonSky);
        // Hors sauvegarde (inchangée : v47 de la V3.24.8) : la partie reprise juge sa nuit avec la date fournie à la reprise, comme à l'ouverture.
        string path = Path.Combine(_folder, "reprise.json");
        SaveStore.Write(path, w.Save());
        Assert.Equal(50, SaveValidator.CurrentSchemaVersion);
        AdventureSession back = AdventureSession.LoadAt(DataDirectory, Scenarios, path, Ordinary);
        back.Advance(0.05);
        WorldClock clock = back.World.Zone.Clock;
        Assert.Equal(MoonRules.RedNightAt(clock, Ordinary, w.Save().WorldTick, back.World.Zone.Time), back.World.RedNightNow);
        Assert.False(back.World.RedNightNow);
    }

    [Fact]
    public void Nuit_rouge_finie_a_l_aube_et_nuit_suivante_jugee_avec_la_derniere_date()
    {
        // À 4 h 58 du monde, dans la Nuit Rouge ; la date saute hors d'elle : la nuit reste rouge jusqu'à 5 h, puis le jour.
        AdventureSession c = At(21, 4 * 60 + 58, InRedNight);
        Assert.Equal(MoonSky.Red, c.World.MoonSky);
        c.SetCivilTime(Ordinary);
        c.Advance(0.05);
        Assert.Equal(MoonSky.Red, c.World.MoonSky);
        AdvanceUntil(c, () => c.World.Zone.Time.Phase != DayPhase.Night);
        Assert.Equal(MoonSky.Ordinary, c.World.MoonSky);
        Assert.False(c.World.MoonClosed("merchant.boulangerie"));
        // La nuit suivante est jugée à son début, avec la dernière date fournie.
        AdventureSession e = At(20, 21 * 60 + 58, Ordinary);
        e.SetCivilTime(InRedNight);
        AdvanceUntil(e, () => e.World.Zone.Time.Phase == DayPhase.Night);
        Assert.Equal(MoonSky.Red, e.World.MoonSky);
    }

    [Fact]
    public void Signes_une_fois_par_nuit_rouge_et_fin_apres_la_vraie_fin()
    {
        RedNight february = LunarCalendar.RedNightOf(2027, 2);
        var watch = new MoonSignWatch();
        Assert.Equal(MoonSign.None, watch.See(null, Ordinary - 40 * 86400, January));   // ni veille ni Nuit Rouge
        Assert.Equal(MoonSign.Omen, watch.See(null, OmenEve, January));
        Assert.Equal(MoonSign.None, watch.See(null, OmenEve + 60, January));
        Assert.Equal(MoonSign.Red, watch.See(January, January.StartUtc + 600, January));
        Assert.Equal(MoonSign.None, watch.See(January, January.StartUtc + 900, January));
        // Le jour du monde entre deux nuits de lune fendue de la même Nuit Rouge : rien (ni fin, ni veille).
        Assert.Equal(MoonSign.None, watch.See(null, January.StartUtc + 3600, January));
        // La seconde nuit du monde de la même Nuit Rouge : pas de second signe rouge.
        Assert.Equal(MoonSign.None, watch.See(January, January.StartUtc + 2 * 3600 + 3000, January));
        // La nuit de lune fendue continue après la fin réelle (jusqu'à l'aube du monde) : rien encore.
        Assert.Equal(MoonSign.None, watch.See(January, January.EndUtc + 600, february));
        // Le jour, la Nuit Rouge réelle finie : la fin, une fois.
        Assert.Equal(MoonSign.End, watch.See(null, January.EndUtc + 1200, february));
        Assert.Equal(MoonSign.None, watch.See(null, January.EndUtc + 1300, february));
        // Le mois suivant : la veille et la Nuit Rouge de nouveau.
        Assert.Equal(MoonSign.Omen, watch.See(null, february.StartUtc - 3600, february));
        Assert.Equal(MoonSign.Red, watch.See(february, february.StartUtc + 60, february));
        // Au premier regard, dans la Nuit Rouge réelle mais de jour dans le monde : rien (le signe rouge viendra à la nuit du monde).
        Assert.Equal(MoonSign.None, new MoonSignWatch().See(null, January.StartUtc + 600, January));
        // Une date d'essai revenue avant la Nuit Rouge pendant son attente de fin : rien, et pas de veille redite pour elle.
        var trial = new MoonSignWatch();
        Assert.Equal(MoonSign.Red, trial.See(January, InRedNight, January));
        Assert.Equal(MoonSign.None, trial.See(null, OmenEve, January));
        Assert.Equal(MoonSign.None, trial.See(null, January.EndUtc + 60, february));
        // En jeu : à 4 h 58 du monde, dans la Nuit Rouge ; l'aube passe avant la fin réelle : ni fin ni veille ; la fin réelle passée : la
        // fin, une fois.
        AdventureSession a = At(21, 4 * 60 + 58, InRedNight);
        Assert.Single(a.DrainMessages(), m => m.StartsWith("La lune fendue rougit", StringComparison.Ordinal));
        AdvanceUntil(a, () => a.World.Zone.Time.Phase != DayPhase.Night);
        a.Advance(0.05);
        Assert.DoesNotContain(a.DrainMessages(), m => m.Contains("lune", StringComparison.OrdinalIgnoreCase));
        a.SetCivilTime(January.EndUtc + 60);
        a.Advance(0.05);
        string end = V11TestData.Texts.Get("text.v3247.lune.signe.fin");
        Assert.Single(a.DrainMessages(), m => m == end);
        a.Advance(0.05);
        Assert.DoesNotContain(a.DrainMessages(), m => m == end);
    }

    [Fact]
    public void Ligne_de_l_ecran_gardee_et_calendrier_dans_l_onglet_chronique()
    {
        AdventureSession eve = At(20, 12 * 60, OmenEve);
        string line = eve.MoonLine!;
        Assert.Same(line, eve.MoonLine);   // la même demi-minute, le même ciel : la même chaîne
        string calendar = eve.MoonCalendarText!;
        Assert.Same(calendar, eve.MoonCalendarText);
        eve.SetCivilTime(January.StartUtc - 20 * 3600);
        Assert.Equal("Nuit Rouge demain soir, 19 h", eve.MoonLine);
        eve.SetCivilTime(January.StartUtc + 60);
        Assert.Equal("Nuit Rouge à la tombée de la nuit", eve.MoonLine);
        Assert.Equal(0L, LunarCalendar.PhaseSeconds % AdventureSession.MoonLineStepSeconds);   // la fin d'une Nuit Rouge tombe sur un pas
        // Le calendrier est montré dans l'onglet Chronique du livre, deux lignes au plus (le pire : la phase et la date les plus longues).
        string page = File.ReadAllText(Path.Combine(UnityGame, "AdventureBook.Chronicle.cs"));
        Assert.Contains("string moon = a.MoonCalendarText;", page, StringComparison.Ordinal);
        Assert.Contains("MoonCalendarFont = 16f, MoonCalendarWidth = 800f, ChronicleCountWidth = 540f", page, StringComparison.Ordinal);
        string worst = string.Format(System.Globalization.CultureInfo.InvariantCulture, eve.Text("text.ui.v3247.lune.calendrier"),
            eve.Text("text.ui.v3247.lune.phase.5"), "mercredi 30 septembre 2026", "20 h", "23 h 07");
        Assert.True(JournalLayout.Lines(worst, 16, 800) <= 2, JournalLayout.Lines(worst, 16, 800) + " lignes");
        Assert.True(JournalLayout.Lines(string.Format(System.Globalization.CultureInfo.InvariantCulture, eve.Text("text.ui.v3249.chronique.compte"), 999), 30, 540) <= 1);
    }

    private static readonly string UnityGame = Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game");

    [Fact]
    public void Boutiques_fermees_seulement_dans_le_monde_du_catalogue()
    {
        AdventureSession a = At(20, 22 * 60 + 5, InRedNight);
        WorldSession w = a.World;
        Assert.True(w.MoonClosed("merchant.boulangerie"));
        // Le même catalogue, réglé pour une autre zone : la Nuit Rouge ne ferme rien ici, n'y fait pas sortir les Échos, et le colporteur de
        // l'Envers n'y vient pas.
        MoonBook b = Book.Value;
        var elsewhere = (MoonBook)typeof(MoonBook).GetConstructors(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Single()
            .Invoke(new object?[] { b.SchemaVersion, b.ContentVersion, "zone.ailleurs", b.Creatures, b.MistEchoes, b.Rifts, b.OpenMerchants, b.Peddler,
                b.RedSign, b.OmenSign, b.EndSign, b.Homes });
        w.UseMoon(elsewhere);
        Assert.Equal(MoonSky.Red, w.MoonSky);   // la lune est la même partout
        Assert.False(w.MoonClosed("merchant.boulangerie"));
        Assert.False(w.MoonClosed("merchant.armurier"));
        Assert.True(w.MoonClosed("merchant.colporteur_envers"));
        Assert.Equal(TradeRefusal.Closed, w.TradeStatus("merchant.colporteur_envers"));
        Assert.False(w.RedNightHere);   // correctifs du 21 décembre 2026 : ni les PNJ n'y rentrent
        Assert.False(w.NpcBehindDoor(w.Narrative!.Book.Npc("npc.renart")));
        w.UseMoon(b);
        Assert.True(w.NpcBehindDoor(w.Narrative.Book.Npc("npc.renart")));
        Assert.True(w.MoonClosed("merchant.boulangerie"));
        Assert.False(w.MoonClosed("merchant.colporteur_envers"));
    }

    [Fact]
    public void Valider_deux_fois_le_meme_document_ne_le_modifie_pas()
    {
        var report = new EdS.Data.Validation.ValidationReport();
        byte[] json = File.ReadAllBytes(MoonJsonReader.PathIn(DataDirectory));
        var document = (MoonDocument)typeof(MoonJsonReader).GetMethod("ReadDocument", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!
            .Invoke(null, new object?[] { json, report })!;
        Assert.True(report.IsValid, report.ToString());
        for (int i = 0; i < 2; i++)
        {
            MoonLoadResult r = MoonValidator.Validate(document, Vallons.Value, V11TestData.ItemsCatalog, V11TestData.ShippedMerchants, V11TestData.Texts);
            Assert.True(r.IsValid, r.Report.ToString());
            Assert.Equal(Book.Value.Rifts.Select(e => (e.Id, e.Kind, e.EveryDays, e.ChancePercent)), r.Book!.Rifts.Select(e => (e.Id, e.Kind, e.EveryDays, e.ChancePercent)));
            Assert.All(document.Data!.Rifts!, e => Assert.Equal((null, null, null, null, null), (e!.Kind, e.EveryDays, e.ChancePercent, e.FirstDay, e.SpreadMinutes)));
        }
    }

    [Fact]
    public void Empreinte_d_une_nuit_rouge_sans_troncature()
    {
        // Deux Nuits Rouges qui ne diffèrent que par les bits hauts de leur début (ou par leur fin) n'ont pas la même empreinte.
        var a = new RedNight(3, 1L << 33, (1L << 33) + 100);
        var b = new RedNight(3, (1L << 33) + (1L << 40), (1L << 33) + (1L << 40) + 100);
        var c = new RedNight(3, 1L << 33, (1L << 33) + 200);
        Assert.NotEqual(a.GetHashCode(), b.GetHashCode());
        Assert.NotEqual(a.GetHashCode(), c.GetHashCode());
        Assert.Equal(a.GetHashCode(), new RedNight(3, 1L << 33, (1L << 33) + 100).GetHashCode());
        var nights = Enumerable.Range(2027, 20).SelectMany(y => Enumerable.Range(1, 12).Select(m => LunarCalendar.RedNightOf(y, m))).ToList();
        Assert.Equal(nights.Count, nights.Select(n => n.GetHashCode()).Distinct().Count());
    }

    // --- Essai du 23 décembre 2026 : « Herboristerie de Sauge · ouverte » pendant la Nuit Rouge -----------------------------------------

    [Fact]
    public void La_Nuit_Rouge_toutes_les_enseignes_suivent_la_fermeture()
    {
        AdventureSession red = At(20, 22 * 60 + 5, InRedNight), plain = At(20, 22 * 60 + 5, Ordinary);
        Assert.True(red.RedNight);
        IReadOnlyList<Merchant> shops = red.World.Market!.Book.Merchants.Where(m => m.Shop != null).ToList();
        Assert.True(shops.Count > 10);
        foreach (Merchant m in shops)
        {
            bool closed = red.World.MoonClosed(m.Id);
            Assert.Equal(closed ? ShopState.ClosedHours : plain.World.ShopStateOf(m.Id), red.World.ShopStateOf(m.Id));
            Assert.Equal(closed, red.World.TradeStatus(m.Id) == TradeRefusal.Closed || red.ShopStateText(m.Id) == "fermée");
        }
        Assert.Equal("ouverte", plain.ShopStateText("merchant.herboriste"));
        Assert.Equal("fermée", red.ShopStateText("merchant.herboriste"));
        Assert.Equal("ouverte", red.ShopStateText("merchant.auberge"));
        IReadOnlyList<WorldMarker> signs = red.ShopSigns();
        Assert.True(signs.Count >= 5);
        foreach (WorldMarker sign in signs)
            if (red.World.MoonClosed(sign.Id.Substring("enseigne/".Length))) Assert.EndsWith(" · fermée", sign.Name, StringComparison.Ordinal);
        Assert.Contains(signs, s => s.Name == "Auberge de l'Aube · ouverte");
    }

    [Fact]
    public void La_Nuit_Rouge_aucune_reouverture_annoncee_ne_tombe_dans_une_nuit_fermee()
    {
        // Relecture indépendante de la PR #429 : le texte de la boutique ne promet jamais une heure où elle sera encore fermée.
        foreach (int minute in new[] { 22 * 60 + 5, 23 * 60 + 30, 2 * 60, 4 * 60 + 58 })
        {
            AdventureSession a = At(minute < 12 * 60 ? 21 : 20, minute, InRedNight);
            Assert.True(a.RedNight);
            foreach (Merchant m in a.World.Market!.Book.Merchants.Where(m => m.Shop != null && a.World.MoonClosed(m.Id)))
            {
                (long day, int at) = a.World.NextOpening(m.Id)!.Value;
                Assert.True(day > a.World.Zone.Time.Day || at > minute, m.Id);
                Assert.True(m.Shop!.IsOpen(EdS.Data.Story.WorldCalendar.WeekdayOf(day), at), m.Id);
                Assert.False(a.World.RedNightAt(new WorldTime(day, at)), $"{m.Id} : jour {day}, {at / 60} h {at % 60:00}");
                Assert.True(day == 21 && at >= MoonRules.NightEnd || day > 21, $"{m.Id} : pas avant l'aube");
                Assert.Contains("éouverture", a.ClosedText(m.Id)!, StringComparison.Ordinal);
            }
            // Ouverte jour et nuit, l'herboristerie rouvre à l'aube, quand la Nuit Rouge finit.
            Assert.Equal((21L, MoonRules.NightEnd), a.World.NextOpening("merchant.herboriste"));
        }
    }
}
