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
/// (histoire en schéma 19, condition <c>moon</c>), veille annoncée ; rien sans date fournie ; lieu d'essai « lune ».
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
        Assert.Equal((1, "0.1.0-provisoire", "zone.vallons"), (b.SchemaVersion, b.ContentVersion, b.ZoneId));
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
        Assert.Equal("$.schemaVersion", First(Mutated(r => r["schemaVersion"] = 2)));
        Assert.Equal("$.kind", First(Mutated(r => r["kind"] = "seasons")));
        Assert.Equal("$.data.surprise", First(Mutated(r => D(r)["surprise"] = 1)));
        // Facultatifs : sans colporteur, sans marchands ouverts, sans signe de fin, sans Échos.
        MoonLoadResult bare = Mutated(r => { D(r).Remove("peddler"); D(r).Remove("openMerchants"); D(r)["signs"]!.AsObject().Remove("end"); D(r).Remove("mistEchoes"); });
        Assert.True(bare.IsValid, bare.Report.ToString());
        Assert.Equal((null, 0, null, false), (bare.Book!.Peddler, bare.Book.OpenMerchants.Count, bare.Book.EndSign, bare.Book.MistEchoes));
        Assert.True(bare.Book.ClosedOnRedNight("merchant.auberge"));
    }

    [Fact]
    public void Histoire_schema_19_condition_moon()
    {
        StoryBook story = V11TestData.Book(V11TestData.Zone());
        Assert.Equal((19, "0.50.0-provisoire"), (story.SchemaVersion, story.ContentVersion));
        Npc peddler = story.Npc("npc.colporteur_envers");
        Assert.Equal(new[] { (ConditionKind.Moon, "red") }, peddler.Present.Select(c => (c.Kind, c.Id)));
        Assert.Equal("Vesprin, colporteur de l'Envers", V11TestData.Texts.Get(peddler.Name));
        // Les villageois derrière leur porte : la réplique de la Nuit Rouge passe avant les autres, la veille ensuite ; leurs quêtes restent
        // devant (entrées de dialogue), rien n'est bloqué.
        foreach (string who in new[] { "odile", "maelle", "armurier", "epiciere", "doyen", "herboriste_hameau", "habitant", "gaspard" })
        {
            Dialogue d = story.Dialogue("dialogue." + who);
            DialogueNode node = d.Nodes.Single(n => n.Id == d.Entries.Last(e => e.Conditions.Count == 0).Node);
            Assert.Equal(new[] { (ConditionKind.Moon, "red"), (ConditionKind.Fact, "fact.met." + who) }, node.Lines[0].Conditions.Select(c => (c.Kind, c.Id)));
            Assert.True(V11TestData.Texts.Has(node.Lines[0].Text), node.Lines[0].Text);
        }
        // Version 18 encore lue ; la condition « moon » y est refusée ; un état de lune inconnu refusé.
        JsonObject Story() => JsonNode.Parse(File.ReadAllText(StoryJsonReader.StoryPathIn(DataDirectory)))!.AsObject();
        StoryLoadResult Read(JsonObject s) => StoryJsonReader.ReadStory(s.ToJsonString(), V11TestData.Texts, V11TestData.Zone(), V11TestData.ItemsCatalog, V16TestData.Interiors);
        JsonObject v18 = Story();
        v18["schemaVersion"] = 18;
        StoryLoadResult old = Read(v18);
        Assert.False(old.IsValid);
        Assert.Contains(old.Report.Errors, e => e.Path.EndsWith(".if", StringComparison.Ordinal) && e.Message.Contains("moon", StringComparison.Ordinal));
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
        // Les villageois parlent à travers la porte (réplique sous condition « moon »).
        Dialogue odile = w.Narrative.Book.Dialogue("dialogue.odile");
        DialogueNode accueil = odile.Nodes.Single(n => n.Id == "accueil");
        Assert.True(w.Narrative.Allows(Moon(accueil.Lines[0])));
        Assert.False(w.Narrative.Allows(Moon(accueil.Lines[1])));   // pas la veille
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
        Assert.Equal("Nuit Rouge ce soir, 19 h", eve.MoonLine);   // le 7 janvier à 16 h à Paris
        Assert.Contains(eve.DrainMessages(), m => m.StartsWith("La lune fendue se teinte", StringComparison.Ordinal));
        Assert.Equal(MoonLooks.OmenRed, eve.MoonShown.Red);
        DialogueNode accueil = eve.World.Narrative!.Book.Dialogue("dialogue.odile").Nodes.Single(n => n.Id == "accueil");
        Assert.True(eve.World.Narrative.Allows(Moon(accueil.Lines[1])));
        Assert.False(eve.World.Narrative.Allows(Moon(accueil.Lines[0])));
        // La veille, le jour d'avant : « demain soir » ; une semaine avant : le jour et l'heure.
        Assert.Equal("Nuit Rouge demain soir, 19 h", At(20, 12 * 60, January.StartUtc - 20 * 3600).MoonLine);
        Assert.Equal("Nuit Rouge jeudi 7, 19 h", At(20, 12 * 60, January.StartUtc - 3 * 86400).MoonLine);
        // Le temps de la Nuit Rouge, de jour dans le monde : annoncée, pas encore là ; les marchands ouverts.
        AdventureSession day = At(20, 12 * 60, InRedNight);
        Assert.Equal(MoonSky.Omen, day.World.MoonSky);
        Assert.Equal("Nuit Rouge à la tombée de la nuit", day.MoonLine);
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
}
