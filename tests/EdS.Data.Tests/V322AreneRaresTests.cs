using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using EdS.Data.Arena;
using EdS.Data.Collections;
using EdS.Data.Guild;
using EdS.Data.Items;
using EdS.Data.Json;
using EdS.Data.Rares;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.Data.Validation;
using EdS.Data.Zones;
using EdS.Domain.Combat;
using EdS.Domain.Space;
using EdS.Simulation.Engine;
using EdS.World;
using Xunit;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.22 (chantiers 24 et 26 du plan jusqu'à l'alpha, plan des Vallons au max) : créatures rares nommées liées aux avis de chasse de la
/// guilde, et arène du camp. Catalogues <c>rares.json</c> et <c>arena.json</c> (version 1, validateurs uniques à chemin précis), zones en
/// schéma 19 (<c>rare</c> sur une population), guilde en schéma 3 (avis de chasse), collections en version 3 (paliers propres, grandeurs des
/// rares et de l'arène), sauvegarde v38 (<c>character.arena</c>). Apparitions déterministes, récompenses jamais deux fois, refus atomiques.
/// </summary>
[Trait("Category", "World")]
public sealed class V322AreneRaresTests
{
    private static readonly WorldClock Clock = new(50);

    private static IReadOnlyList<ZoneDefinition> Linked { get; } = new[] { GrandeCarteLieux.Vallons.Value }.Concat(V16TestData.Interiors).ToList();

    private static StoryBook StoryOf(ZoneDefinition zone) =>
        StoryJsonReader.ReadStoryFile(StoryJsonReader.StoryPathIn(DataDirectory), Texts, zone, ItemsCatalog, V16TestData.Interiors, null, V16TestData.WorldFacts).Story!;

    private static GuildBook GuildOf(ZoneDefinition zone) =>
        GuildJsonReader.ReadFile(GuildJsonReader.PathIn(DataDirectory), Texts, StoryOf(zone), zone, new[] { zone }.Concat(V16TestData.Interiors).ToList(), ItemsCatalog, ShippedMerchants).Book!;

    private static readonly Lazy<GuildBook> ShippedGuild = new(() => GuildOf(GrandeCarteLieux.Vallons.Value));

    private static string RaresJson => File.ReadAllText(RaresJsonReader.PathIn(DataDirectory));
    private static string ArenaJson => File.ReadAllText(ArenaJsonReader.PathIn(DataDirectory));

    private static RaresLoadResult ReadRares(Action<JsonObject>? mutate = null, GuildBook? guild = null)
    {
        JsonObject root = JsonNode.Parse(RaresJson)!.AsObject();
        mutate?.Invoke(root["data"]!.AsObject());
        return RaresJsonReader.Read(root.ToJsonString(), Linked, Texts, guild ?? ShippedGuild.Value);
    }

    private static ArenaLoadResult ReadArena(Action<JsonObject>? mutate = null)
    {
        JsonObject root = JsonNode.Parse(ArenaJson)!.AsObject();
        mutate?.Invoke(root["data"]!.AsObject());
        return ArenaJsonReader.Read(root.ToJsonString(), Linked, ItemsCatalog, StoryOf(GrandeCarteLieux.Vallons.Value), Texts, ScenariosDirectory, ShippedData);
    }

    private static readonly Lazy<RaresBook> Rares = new(() => ReadRares().Book!);
    private static readonly Lazy<ArenaBook> Arena = new(() => ReadArena().Book!);

    // --- Données et formats -----------------------------------------------------------------------------------------------

    [Fact]
    public void Donnees_livrees_valides_versions_schemas()
    {
        RaresLoadResult rares = ReadRares();
        Assert.True(rares.IsValid, rares.Report.ToString());
        ArenaLoadResult arena = ReadArena();
        Assert.True(arena.IsValid, arena.Report.ToString());
        Assert.Equal((1, 1, 21, 3, 5, 49, 38), (RaresValidator.CurrentSchemaVersion, ArenaValidator.CurrentSchemaVersion, ZoneValidator.CurrentSchemaVersion,
            GuildValidator.CurrentSchemaVersion, CollectionsValidator.CurrentSchemaVersion, SaveValidator.CurrentSchemaVersion, SaveValidator.ArenaSince));
        RaresBook book = rares.Book!;
        Assert.Equal(17, book.Rares.Count);   // V3.24.5 : le Fils de l'Orage
        Assert.Equal(12, book.Rares.Count(r => r.Zone == "zone.vallons"));   // V3.24.5 : le Fils de l'Orage
        Assert.Equal(2, book.Rares.Count(r => r.Zone == "zone.envers_vallons"));
        Assert.Equal(3, book.Rares.Count(r => r.Zone != "zone.vallons" && r.Zone != "zone.envers_vallons"));
        Assert.All(book.Rares, r => Assert.NotNull(r.Contract));   // chacune est signalée par la guilde
        Assert.Contains(book.Rares, r => r.When.Seasons.Count > 0);
        Assert.Contains(book.Rares, r => r.When.Weather.Count > 0);
        Assert.Contains(book.Rares, r => r.When.Facts.Count > 0);
        Assert.Contains(book.Rares, r => r.When.Level > 0);
        ArenaBook a = arena.Book!;
        Assert.Equal(10, a.Challenges.Count);
        Assert.Equal(4, a.Challenges.Count(c => c.Kind == ChallengeKind.Duel));
        Assert.Single(a.Challenges, c => c.Requires is null);
        Assert.True(MiniJsonSchema.Load(Path.Combine(AppContext.BaseDirectory, "data", "schemas", "rares.schema.json")).IsValid(JsonDocument.Parse(RaresJson).RootElement));
        Assert.True(MiniJsonSchema.Load(Path.Combine(AppContext.BaseDirectory, "data", "schemas", "arena.schema.json")).IsValid(JsonDocument.Parse(ArenaJson).RootElement));
    }

    // --- Refus des validateurs, au chemin précis ----------------------------------------------------------------------------

    private static IReadOnlyList<string> PathsOf(ValidationReport report) => report.Errors.Select(e => e.Path).ToList();

    private static JsonObject RareEntry(JsonObject data, string id) => data["rares"]!.AsArray().Select(n => n!.AsObject()).Single(n => (string)n["id"]! == id);

    [Fact]
    public void Rares_refusees_au_chemin_precis()
    {
        // Une rare nommée d'une zone reliée sans entrée au catalogue : elle ne viendrait jamais.
        RaresLoadResult r = ReadRares(d => d["rares"]!.AsArray().RemoveAt(0));
        Assert.False(r.IsValid);
        Assert.Contains(r.Report.Errors, e => e.Path == "$.data.rares" && e.Message.Contains("loup_rare_croc_d_argent", StringComparison.Ordinal));
        // Une population qui n'est pas marquée « rare ».
        r = ReadRares(d => RareEntry(d, "croc_d_argent")["creature"] = "loup1");
        Assert.Contains("$.data.rares[0].creature", PathsOf(r.Report));
        // Le temps ne compte pas sous terre.
        r = ReadRares(d => RareEntry(d, "dent_de_fer")["when"]!["weather"] = new JsonArray("mist"));
        int dent = JsonNode.Parse(RaresJson)!["data"]!["rares"]!.AsArray().Select(n => (string)n!["id"]!).ToList().IndexOf("dent_de_fer");
        Assert.Contains($"$.data.rares[{dent}].when.weather", PathsOf(r.Report));
        // Fait de victoire en double, chance hors bornes, moment inconnu, avis de chasse d'une autre rare.
        r = ReadRares(d => RareEntry(d, "grand_groin")["fact"] = "fact.rare.croc_d_argent.vaincu");
        Assert.Contains("$.data.rares[1].fact", PathsOf(r.Report));
        r = ReadRares(d => RareEntry(d, "croc_d_argent")["chancePercent"] = 0);
        Assert.Contains("$.data.rares[0].chancePercent", PathsOf(r.Report));
        r = ReadRares(d => RareEntry(d, "croc_d_argent")["when"]!["phases"] = new JsonArray("minuit"));
        Assert.Contains("$.data.rares[0].when.phases[0]", PathsOf(r.Report));
        r = ReadRares(d => RareEntry(d, "grand_groin")["contract"] = "contract.rare_croc_d_argent");
        Assert.Contains("$.data.rares[1].contract", PathsOf(r.Report));
        r = ReadRares(d => RareEntry(d, "croc_d_argent")["contract"] = "contract.loups_du_pre");
        Assert.Contains("$.data.rares[0].contract", PathsOf(r.Report));
        // Données d'essai réduites : la rare d'une zone non reliée est laissée de côté, celles des zones reliées restent exigées.
        RaresLoadResult reduced = RaresJsonReader.Read(RaresJson, new[] { GrandeCarteLieux.Vallons.Value }, Texts, null, skipUnlinked: true);
        Assert.True(reduced.IsValid, reduced.Report.ToString());
        Assert.Equal(12, reduced.Book!.Rares.Count);   // V3.24.5 : le Fils de l'Orage
    }

    [Fact]
    public void Zones_en_schema_19_rare_exclusive_et_jamais_au_depart()
    {
        string path = ZoneJsonReader.PathIn(DataDirectory, "zone.vallons");
        JsonObject root = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        JsonObject pop = root["data"]!["populations"]!.AsArray().Select(n => n!.AsObject()).Single(n => (string)n["creature"]! == "loup_rare_croc_d_argent");
        int index = root["data"]!["populations"]!.AsArray().IndexOf(pop);
        pop["night"] = new JsonObject { ["chancePercent"] = 10, ["signMs"] = 1000, ["sign"] = "text.zone.loup_blanc.signe" };
        ZoneLoadResult z = ZoneJsonReader.Read(root.ToJsonString(), ScenariosDirectory, ShippedData, ItemsCatalog);
        Assert.Contains($"$.data.populations[{index}].rare", PathsOf(z.Report));
        // En schéma 18, « rare » est refusé.
        root = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        root["schemaVersion"] = 18;
        z = ZoneJsonReader.Read(root.ToJsonString(), ScenariosDirectory, ShippedData, ItemsCatalog);
        Assert.Contains($"$.data.populations[{index}].rare", PathsOf(z.Report));
        // Une rare nommée n'est jamais présente au départ de la session : ni dans la zone livrée, ni dans la session qui s'ouvre la nuit.
        ZoneDefinition vallons = GrandeCarteLieux.Vallons.Value;
        Population croc = vallons.Populations.Single(p => p.Creature == "loup_rare_croc_d_argent");
        Assert.NotNull(croc.Rare);
        Assert.True(croc.Summoned);
        Assert.NotNull(croc.Template.ArrivalMs);
        Assert.DoesNotContain(ZoneSetups.For(vallons, Array.Empty<string>(), DayPhase.Night).Combatants, c => c.Id == croc.Creature);
        Assert.Equal(128, vallons.Setup.Combatants.Count(c => c.ArrivalMs is null) + 10 - 2);   // 120 créatures d'avant au départ (plafond 128), et les 10 rares en route
    }

    [Fact]
    public void Arene_refusee_au_chemin_precis()
    {
        ArenaLoadResult a = ReadArena(d => d["challenges"]![0]!["waves"]![0]![0] = "dragon");
        Assert.Contains("$.data.challenges[0].waves[0][0]", PathsOf(a.Report));
        a = ReadArena(d => d["challenges"]![2]!["waves"]![0]!.AsArray().Add("loup_arene"));
        Assert.Contains("$.data.challenges[2].waves", PathsOf(a.Report));
        a = ReadArena(d => d["challenges"]![1]!["requires"] = "duel_gontran");
        Assert.Contains("$.data.challenges[1].requires", PathsOf(a.Report));
        a = ReadArena(d => d["spots"]![0] = new JsonArray(-8.5, -7));   // dans un pilier
        Assert.Contains("$.data.spots[0]", PathsOf(a.Report));
        a = ReadArena(d => d["zone"] = "zone.vallons");
        Assert.Contains("$.data.zone", PathsOf(a.Report));
        a = ReadArena(d => d["challenges"]![0]!["fee"] = -1);
        Assert.Contains("$.data.challenges[0].fee", PathsOf(a.Report));
        a = ReadArena(d => d["challenges"]![0]!["first"] = new JsonObject());
        Assert.Contains("$.data.challenges[0].first", PathsOf(a.Report));
        a = ReadArena(d => d["challenges"]![0]!["limitMs"] = 10_025);
        Assert.Contains("$.data.challenges[0].limitMs", PathsOf(a.Report));
        a = ReadArena(d => { foreach (JsonNode? c in d["challenges"]!.AsArray()) c!["requires"] = "premier_sang"; d["challenges"]![0]!["requires"] = "fauves"; });
        Assert.False(a.IsValid);
    }

    // --- Règles des rares : occasions et tirages déterministes --------------------------------------------------------------

    private static WorldTime TimeAt(long day, int minute) => Clock.At(WorldEventSchedule.TickAt(Clock, checked(day * WorldClock.MinutesPerDay + minute)));

    [Fact]
    public void Occasion_de_5_h_a_5_h_et_tirage_deterministe()
    {
        Assert.Equal(3, RareRules.Occasion(TimeAt(3, 5 * 60)));
        Assert.Equal(2, RareRules.Occasion(TimeAt(3, 5 * 60 - 1)));   // 4 h 59 : encore la nuit d'avant
        Assert.Equal(3, RareRules.Occasion(TimeAt(3, 23 * 60 + 30)));
        Assert.Equal(0, RareRules.Occasion(TimeAt(0, 8 * 60)));
        Assert.Equal("zone.vallons/rare/12/loup_rare_croc_d_argent", RareRules.Key("zone.vallons", 12, "loup_rare_croc_d_argent"));
        foreach (NamedRare r in Rares.Value.Rares)
        {
            int hits = 0;
            for (long o = 0; o < 2000; o++)
            {
                bool roll = RareRules.Rolls(r.Zone, o, r);
                Assert.Equal(roll, RareRules.Rolls(r.Zone, o, r));   // même occasion, même tirage
                if (roll) hits++;
            }
            Assert.InRange(hits, (r.ChancePercent - 5) * 20, (r.ChancePercent + 5) * 20);   // la chance du catalogue, à 5 points près
        }
        NamedRare givre = Rares.Value.ById("givre_crin")!;
        Assert.True(RareRules.Moment(givre.When, DayPhase.Night, WeatherKind.Clear, (int)EdS.Domain.Time.Season.Winter, false));
        Assert.False(RareRules.Moment(givre.When, DayPhase.Night, WeatherKind.Clear, (int)EdS.Domain.Time.Season.Summer, false));
        Assert.False(RareRules.Moment(givre.When, DayPhase.Day, WeatherKind.Clear, (int)EdS.Domain.Time.Season.Winter, false));
        NamedRare brise = Rares.Value.ById("brise_roc")!;
        Assert.True(RareRules.Moment(brise.When, DayPhase.Day, WeatherKind.Storm, 0, false));
        Assert.False(RareRules.Moment(brise.When, DayPhase.Day, WeatherKind.Clear, 0, false));
        NamedRare couleuvre = Rares.Value.ById("la_couleuvre")!;
        Assert.False(RareRules.Unlocked(couleuvre.When, _ => false, 30));
        Assert.True(RareRules.Unlocked(couleuvre.When, f => f == "fact.chef_des_bandits.vaincu", 1));
        NamedRare chat = Rares.Value.ById("chat_huant")!;
        Assert.False(RareRules.Unlocked(chat.When, _ => true, 16));
        Assert.True(RareRules.Unlocked(chat.When, _ => true, 17));
    }

    // --- Les rares dans une session du monde --------------------------------------------------------------------------------

    private const string Croc = "loup_rare_croc_d_argent";
    private static readonly (double X, double Z) CrocHome = (-1170, 1052);

    /// <summary>Vallons livrés, entrée près de Croc-d'Argent, créatures à moins de 45 m emmenées, Croc-d'Argent fragile (1 PV, 1 dégât).</summary>
    private static ZoneDefinition CrocZone() => Zone(CrocHome.X, CrocHome.Z - 6, root =>
    {
        int moved = 0;
        foreach (JsonNode? c in root["data"]!["combatants"]!.AsArray())
        {
            if (c?["type"]?.GetValue<string>() != "assailant" || !(c["position"] is JsonArray p)) continue;
            if ((string)c["id"]! == Croc)
            {
                c["health"] = 1;
                foreach (JsonNode? atk in c["attacks"]!.AsArray()) atk!["rawDamage"] = 1;
                continue;
            }
            double dx = p[0]!.GetValue<double>() - CrocHome.X, dz = p[1]!.GetValue<double>() - CrocHome.Z;
            if (dx * dx + dz * dz > 45 * 45) continue;
            c["position"] = new JsonArray(600 + 3 * (moved % 20), -220 + 3 * (moved / 20));
            moved++;
        }
    });

    private static readonly Lazy<ZoneDefinition> CrocVallons = new(CrocZone);

    /// <summary>Une nuit de brume (ou de nuages) où Croc-d'Argent peut venir, dont le tirage de l'occasion donne <paramref name="rolls"/>.</summary>
    private static (long Day, int Minute) CrocNight(bool rolls, int skip = 0)
    {
        NamedRare croc = Rares.Value.ById("croc_d_argent")!;
        for (long day = 1; day < 2000; day++)
        {
            const int minute = 23 * 60 + 30;
            WorldTime t = TimeAt(day, minute);
            WeatherKind k = WorldWeather.At("zone.vallons", t).Kind;
            if (!RareRules.Moment(croc.When, t.Phase, k, 0, false)) continue;
            if (RareRules.Rolls("zone.vallons", RareRules.Occasion(t), croc) != rolls) continue;
            if (skip-- > 0) continue;
            return (day, minute);
        }
        throw new InvalidOperationException("aucune nuit");
    }

    private static WorldSession CrocSession(long day, int minute, SavedCharacter hero, bool guild = false, IEnumerable<string>? consumed = null)
    {
        ZoneDefinition zone = CrocVallons.Value;
        StoryBook? story = guild ? StoryOf(zone) : null;
        var w = new WorldSession(new WorldSave("zone.vallons", WorldEventSchedule.TickAt(Clock, checked(day * WorldClock.MinutesPerDay + minute)), 0,
                (consumed ?? Array.Empty<string>()).Append(PlayerCharacters.PlacesKey).Distinct(StringComparer.Ordinal), hero), zone,
            ShippedData, Progression, ItemsCatalog, story, safePoint: "place_du_village", guild: guild ? GuildOf(zone) : null);
        w.UseRares(Rares.Value);
        w.Step();
        return w;
    }

    private static bool Present(WorldSession w, string creature)
    {
        string current = w.CurrentCreature(creature);
        if (!w.Zone.Engine.CombatantIds.Contains(current)) return false;   // dormante : pas encore entrée dans le moteur
        CombatantPresence v = w.Zone.Engine.PresenceOf(current);
        return v.IsPresent && !v.IsDead;
    }

    private static bool ComesWithin(WorldSession w, string creature, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            if (Present(w, creature)) return true;
            w.Step();
        }
        return Present(w, creature);
    }

    private static SavedCharacter Hero(int level = 1)
    {
        SavedCharacter c = PlayerCharacters.Create("bastion", "class.bastion", Progression);
        return level <= 1 ? c : c.WithXp(Progression.XpToLevel[level - 1]);
    }

    [Fact]
    public void Rare_vient_dans_ses_conditions_quand_l_occasion_la_tire()
    {
        (long day, int minute) = CrocNight(rolls: true);
        WorldSession w = CrocSession(day, minute, Hero());
        Assert.False(Present(w, Croc));   // jamais là au départ : d'abord son signe
        Assert.True(ComesWithin(w, Croc, 400));
        // Le même jour, à midi (hors de ses moments) : elle ne vient pas.
        WorldSession noon = CrocSession(day + 1, 12 * 60, Hero());
        Assert.False(ComesWithin(noon, Croc, 400));
        // Une nuit de brume dont le tirage ne la fait pas venir : elle ne vient pas.
        (long other, int m2) = CrocNight(rolls: false);
        Assert.False(ComesWithin(CrocSession(other, m2, Hero()), Croc, 400));
        // Déterministe : la même nuit rejouée donne la même venue au même tick.
        WorldSession a = CrocSession(day, minute, Hero()), b = CrocSession(day, minute, Hero());
        int ta = 0, tb = 0;
        while (!Present(a, Croc) && ta < 400) { a.Step(); ta++; }
        while (!Present(b, Croc) && tb < 400) { b.Step(); tb++; }
        Assert.Equal(ta, tb);
        // Vaincue cette occasion-là (clé au registre) : elle ne revient pas avant la suivante.
        long occasion = RareRules.Occasion(TimeAt(day, minute));
        Assert.False(ComesWithin(CrocSession(day, minute, Hero(), consumed: new[] { RareRules.Key("zone.vallons", occasion, Croc) }), Croc, 400));
    }

    private static SavedCharacter Hunter(long day, params string[] contracts)
    {
        var active = contracts.ToDictionary(c => c, _ => 0L, StringComparer.Ordinal);
        var card = new SavedGuildCard("e", 400, 0, new[] { "title.guilde.recrue" }, null, active, day, contracts);
        return Hero().WithStory(new SavedStory(guild: card));
    }

    [Fact]
    public void Avis_de_chasse_en_cours_la_fait_venir_dans_ses_conditions_seulement()
    {
        (long day, int minute) = CrocNight(rolls: false);
        Assert.False(ComesWithin(CrocSession(day, minute, Hunter(day), guild: true), Croc, 400));   // inscrit, sans l'avis : le tirage décide
        Assert.True(ComesWithin(CrocSession(day, minute, Hunter(day, "contract.rare_croc_d_argent"), guild: true), Croc, 400));
        // Hors de ses moments (en plein jour), même l'avis ne la fait pas venir.
        Assert.False(ComesWithin(CrocSession(day + 1, 12 * 60, Hunter(day + 1, "contract.rare_croc_d_argent"), guild: true), Croc, 400));
        // Relecture indépendante de la PR #372 : une seule venue par occasion, avis ou non (vaincue, la clé de l'occasion est au registre).
        long occasion = RareRules.Occasion(Clock.At(WorldEventSchedule.TickAt(Clock, checked(day * WorldClock.MinutesPerDay + minute))));
        Assert.False(ComesWithin(CrocSession(day, minute, Hunter(day, "contract.rare_croc_d_argent"), guild: true,
            consumed: new[] { RareRules.Key("zone.vallons", occasion, Croc) }), Croc, 400));
    }

    private static bool Kill(WorldSession w, string creature, List<SessionStep>? steps = null)
    {
        for (int i = 0; i < 1600; i++)
        {
            if (i % 10 == 0)
                try { w.Zone.Engine.Submit(new CombatCommand(w.Zone.Engine.CurrentTick * 50, w.CombatantId, "skill.bastion.frappe_du_rempart", w.CurrentCreature(creature))); }
                catch (ArgumentException) { }
                catch (InvalidOperationException) { }
            SessionStep step = w.Step();
            steps?.Add(step);
            if (step.Experience.Any(g => g.Source.Combatant.StartsWith(creature, StringComparison.Ordinal))) return true;
        }
        return false;
    }

    [Fact]
    public void Premiere_victoire_fait_appris_points_butin_trophee_une_seule_fois()
    {
        (long day, int minute) = CrocNight(rolls: true);
        WorldSession w = CrocSession(day, minute, Hunter(day, "contract.rare_croc_d_argent"), guild: true);
        w.UseCollections(CollectionsJsonReader.ReadFile(CollectionsJsonReader.PathIn(DataDirectory), Texts, ItemsCatalog).Book!);
        Assert.True(ComesWithin(w, Croc, 400));
        var steps = new List<SessionStep>();
        Assert.True(Kill(w, Croc, steps));
        // Butin propre (le poil d'argent, toujours).
        Assert.True(steps.SelectMany(s => s.Loot).Any(l => l.Item == "item.v322.poil_d_argent" && l.Kept),
            string.Join(", ", steps.SelectMany(s => s.Experience).Select(g => g.Source.Combatant + ":" + g.Xp)) + " | " + string.Join(", ", steps.SelectMany(s => s.Loot).Select(l => l.Item)));
        Assert.Contains(w.RareNotices, n => n.Kind == RareNoticeKind.FirstVictory && n.Rare == "croc_d_argent");   // publiée au tick de la victoire
        for (int i = 0; i < 25; i++) w.Step();
        NamedRare croc = Rares.Value.ById("croc_d_argent")!;
        Assert.True(w.RareSlain(croc));
        Assert.Contains(Croc, w.Narrative!.Hunted);
        Assert.Equal(1, w.RaresSlain());
        // L'occasion est gardée : elle ne revient pas cette nuit.
        Assert.True(w.Registered(RareRules.Key("zone.vallons", RareRules.Occasion(TimeAt(day, minute)), Croc)));
        // Bestiaire : sa fiche (paliers propres 1, 3, 10) révèle ses points faibles dès la première victoire ; trophée remis une fois.
        Assert.Equal(1, w.CollectionsState.WinsOf("species.v322.croc_d_argent"));
        Assert.Contains("trophy.v322.croc_d_argent", w.CollectionsState.Trophies);
        Assert.Equal(1, w.Inventory.Count("item.trophee_croc_d_argent"));
        // Sauvegardée puis relue : le fait reste, le trophée n'est pas redonné.
        WorldSave save = SaveJsonReader.Read(SaveJsonReader.Write(w.Save())).Save!;
        Assert.Contains("fact.rare.croc_d_argent.vaincu", save.Character!.Story.Facts);
        Assert.Contains(Croc, save.Character.Story.Hunted);
    }

    // --- Avis de chasse au tableau de la guilde -----------------------------------------------------------------------------

    [Fact]
    public void Avis_de_chasse_tires_a_part_selon_la_saison_et_la_condition()
    {
        GuildBook guild = ShippedGuild.Value;
        Assert.Equal((3, 1), (guild.SchemaVersion, guild.RareDaily));
        Assert.Equal(17, guild.Contracts.Count(c => c.Rare));   // V3.24.2 : Brisaille ; V3.24.5 : le Fils de l'Orage
        Assert.All(guild.Contracts.Where(c => c.Rare), c => Assert.Equal(ContractKind.Bounty, c.Kind));
        // Les contrats ordinaires du tableau ne changent pas : ce sont ceux d'une guilde sans avis de chasse.
        JsonObject root = JsonNode.Parse(File.ReadAllText(GuildJsonReader.PathIn(DataDirectory)))!.AsObject();
        JsonArray contracts = root["data"]!["contracts"]!.AsArray();
        foreach (JsonNode? c in contracts.Where(c => c!["rare"] != null).ToList()) contracts.Remove(c);
        root["data"]!.AsObject().Remove("rareDaily");
        ZoneDefinition vallons = GrandeCarteLieux.Vallons.Value;
        GuildBook plain = GuildJsonReader.Read(root.ToJsonString(), Texts, StoryOf(vallons), vallons, Linked, ItemsCatalog, ShippedMerchants).Book!;
        for (long day = 0; day < 40; day++)
        {
            IReadOnlyList<GuildContract> board = GuildBoard.Of(guild, 2, day);
            Assert.Equal(GuildBoard.Of(plain, 2, day).Select(c => c.Id), board.Where(c => !c.Rare).Select(c => c.Id));
            Assert.Equal(new[] { 1, 1 }, new[] { "f", "e" }.Select(r => board.Count(c => c.Rare && c.Rank == r)));   // un avis par rang ouvert qui en a
            Assert.Equal(board.Select(c => c.Id), GuildBoard.Of(guild, 2, day).Select(c => c.Id));   // même jour, même tableau
        }
        // Un avis dont la rare ne peut pas venir (hors saison, condition) n'est pas au tableau.
        Assert.All(Enumerable.Range(0, 40), d => Assert.DoesNotContain(GuildBoard.Of(guild, 2, d, c => c.Id != "contract.rare_givre_crin"), c => c.Id == "contract.rare_givre_crin"));
        Assert.Contains(Enumerable.Range(0, 80).SelectMany(d => GuildBoard.Of(guild, 2, d)), c => c.Id == "contract.rare_givre_crin");
        // La version 2 est encore lue ; « rare » y est refusé ; un avis n'est jamais pressé.
        JsonObject v2 = JsonNode.Parse(root.ToJsonString())!.AsObject();
        v2["schemaVersion"] = 2;
        Assert.True(GuildJsonReader.Read(v2.ToJsonString(), Texts, StoryOf(vallons), vallons, Linked, ItemsCatalog, ShippedMerchants).Book is GuildBook);
        JsonObject bad = JsonNode.Parse(File.ReadAllText(GuildJsonReader.PathIn(DataDirectory)))!.AsObject();
        bad["schemaVersion"] = 2;
        GuildLoadResult refused = GuildJsonReader.Read(bad.ToJsonString(), Texts, StoryOf(vallons), vallons, Linked, ItemsCatalog, ShippedMerchants);
        Assert.Contains("$.data.rareDaily", PathsOf(refused.Report));
        JsonObject rush = JsonNode.Parse(File.ReadAllText(GuildJsonReader.PathIn(DataDirectory)))!.AsObject();
        JsonArray rc = rush["data"]!["contracts"]!.AsArray();
        int at = rc.Select(c => (string)c!["id"]!).ToList().IndexOf("contract.rare_croc_d_argent");
        rc[at]!["rush"] = true;
        Assert.Contains($"$.data.contracts[{at}].rare", PathsOf(GuildJsonReader.Read(rush.ToJsonString(), Texts, StoryOf(vallons), vallons, Linked, ItemsCatalog, ShippedMerchants).Report));
        // Partie dont l'Envers n'est pas relié : ses deux avis de chasse sont refusés, sauf laissés de côté (lecture de la partie).
        List<ZoneDefinition> noEnvers = Linked.Where(z => z.Id != "zone.envers_vallons").ToList();
        string shipped = File.ReadAllText(GuildJsonReader.PathIn(DataDirectory));
        GuildLoadResult strict = GuildJsonReader.Read(shipped, Texts, StoryOf(vallons), vallons, noEnvers, ItemsCatalog, ShippedMerchants);
        Assert.Null(strict.Book);
        Assert.Contains(strict.Report.Errors, e => e.Message.Contains("chien_reflet_rare_gueule_de_cendre", StringComparison.Ordinal));
        GuildBook partial = GuildJsonReader.Read(shipped, Texts, StoryOf(vallons), vallons, noEnvers, ItemsCatalog, ShippedMerchants, skipUnlinkedRares: true).Book!;
        Assert.Equal(guild.Contracts.Count - 2, partial.Contracts.Count);
        Assert.DoesNotContain(partial.Contracts, c => c.Id == "contract.rare_gueule_de_cendre" || c.Id == "contract.rare_heraut_sans_visage");
        Assert.Equal(guild.RarePoints.Count - 2, partial.RarePoints.Count);
    }

    // --- L'arène du camp ---------------------------------------------------------------------------------------------------

    private readonly string _scenarios = Path.Combine(Path.GetTempPath(), "eds_v322_" + Guid.NewGuid().ToString("N"));

    /// <summary>L'arène livrée, combattants fragiles (1 PV, 1 dégât) ; <paramref name="mutate"/> retouche le catalogue.</summary>
    private ArenaBook SoftArena(Action<JsonObject>? mutate = null)
    {
        Directory.CreateDirectory(Path.Combine(_scenarios, "zones"));
        JsonObject s = JsonNode.Parse(File.ReadAllText(ScenarioPath("zones/arene_du_camp_combattants")))!.AsObject();
        foreach (JsonNode? c in s["data"]!["combatants"]!.AsArray())
        {
            c!["health"] = 1;
            foreach (JsonNode? a in c["attacks"]!.AsArray()) a!["rawDamage"] = 1;
        }
        File.WriteAllText(Path.Combine(_scenarios, "zones", "arene_du_camp_combattants.json"), s.ToJsonString());
        JsonObject root = JsonNode.Parse(ArenaJson)!.AsObject();
        mutate?.Invoke(root["data"]!.AsObject());
        ArenaLoadResult r = ArenaJsonReader.Read(root.ToJsonString(), Linked, ItemsCatalog, StoryOf(GrandeCarteLieux.Vallons.Value), Texts, _scenarios, ShippedData);
        Assert.True(r.IsValid, r.Report.ToString());
        return r.Book!;
    }

    private static ZoneDefinition ArenaZone => Linked.Single(z => z.Id == "zone.arene_du_camp");

    private static WorldSession InArena(SavedCharacter hero, ArenaBook book, long minute = 10 * 60)
    {
        var w = new WorldSession(new WorldSave("zone.arene_du_camp", WorldEventSchedule.TickAt(Clock, minute), 0, new[] { PlayerCharacters.PlacesKey }, hero), ArenaZone,
            ShippedData, Progression, ItemsCatalog, StoryOf(GrandeCarteLieux.Vallons.Value), safePoint: "gradins", storyZone: "zone.vallons");
        w.UseArena(book);
        w.Step();
        return w;
    }

    private static SavedCharacter Champion(long money = 10_000, params string[] facts) =>
        Hero(15).WithStory(new SavedStory(facts.Length == 0 ? new[] { "fact.chef_des_bandits.vaincu" } : facts)).WithMoney(money);

    private static string State(WorldSession w) => Snapshot(w) + "|" + w.Character.Xp + "|" + SaveJsonReader.Write(w.Save());

    /// <summary>Retour auprès d'Edwige (à la barrière), après une manche où l'on a bougé.</summary>
    private static void BackToEdwige(WorldSession w)
    {
        CombatEngine e = w.Zone.Engine;
        for (int i = 0; i < 1200; i++)
        {
            GroundVector me = e.View(w.CombatantId).Position!.Value;
            double dx = -0.5 - me.X.Raw / 1e4, dz = -13 - me.Z.Raw / 1e4, d = Math.Sqrt(dx * dx + dz * dz);
            long now = e.CurrentTick * 50;
            if (d < 0.5)
            {
                e.Submit(new CombatCommand(now, w.CombatantId, CombatAction.Stop));
                w.Step();
                return;
            }
            e.Submit(new CombatCommand(now, w.CombatantId, new GroundVector(EdS.Domain.Numerics.Fixed.FromRaw((long)(dx / d * 1e4)), EdS.Domain.Numerics.Fixed.FromRaw((long)(dz / d * 1e4)))));
            w.Step();
        }
        throw new Xunit.Sdk.XunitException("pas revenu auprès d'Edwige");
    }

    /// <summary>Le combattant de l'arène debout le plus proche du personnage, ou null.</summary>
    private static string? NearestFighter(WorldSession w)
    {
        CombatEngine e = w.Zone.Engine;
        GroundVector me = e.View(w.CombatantId).Position!.Value;
        return e.CombatantIds.Where(id => w.IsArenaFighter(id) && e.PresenceOf(id) is var v && v.IsPresent && !v.IsDead)
            .OrderBy(id => { GroundVector p = e.View(id).Position!.Value; long dx = p.X.Raw - me.X.Raw, dz = p.Z.Raw - me.Z.Raw; return dx * dx + dz * dz; })
            .FirstOrDefault();
    }

    /// <summary>Joue la manche en cours jusqu'à sa fin, en frappant les combattants de l'arène ; rend les annonces.</summary>
    private static List<ArenaNotice> Fight(WorldSession w, bool strike = true, int ticks = 12_000)
    {
        var notices = new List<ArenaNotice>();
        for (int i = 0; i < ticks; i++)
        {
            if (strike && i % 10 == 0)
            {
                string? target = NearestFighter(w);
                if (target != null)
                    try { w.Zone.Engine.Submit(new CombatCommand(w.Zone.Engine.CurrentTick * 50, w.CombatantId, "skill.bastion.frappe_du_rempart", target)); }
                    catch (ArgumentException) { }
                    catch (InvalidOperationException) { }
            }
            w.Step();
            notices.AddRange(w.ArenaNotices);
            if (w.ArenaNow is null && notices.Any(n => n.Kind == ArenaNoticeKind.Victory || n.Kind == ArenaNoticeKind.Defeat)) break;
        }
        BackToEdwige(w);
        return notices;
    }

    [Fact]
    public void Arene_fermee_avant_machefer_et_refus_atomiques()
    {
        ArenaBook book = SoftArena();
        WorldSession w = InArena(Hero().WithMoney(10_000), book);
        Assert.False(w.ArenaUnlocked);
        string before = State(w);
        Assert.Equal(ArenaRefusal.Locked, w.StartArena("premier_sang"));
        Assert.Equal(before, State(w));
        w = InArena(Champion(), book);
        Assert.True(w.ArenaUnlocked);
        before = State(w);
        Assert.Equal(ArenaRefusal.NotOpened, w.StartArena("duel_bertrand"));
        Assert.Equal(ArenaRefusal.UnknownChallenge, w.StartArena("dragon"));
        Assert.Equal(ArenaRefusal.NothingOwed, w.ClaimArena("premier_sang"));
        Assert.Equal(ArenaRefusal.NotRunning, w.AbandonArena());
        Assert.Equal(before, State(w));
        WorldSession poor = InArena(Champion(money: 50), book);
        before = State(poor);
        Assert.Equal(ArenaRefusal.NotEnoughMoney, poor.StartArena("premier_sang"));
        Assert.Equal(before, State(poor));
        // Ailleurs que dans l'arène : rien.
        WorldSession outside = CrocSession(1, 12 * 60, Champion());
        outside.UseArena(book);
        Assert.Equal(ArenaRefusal.NoArena, outside.StartArena("premier_sang"));
    }

    [Fact]
    public void Victoire_premiere_recompense_une_fois_puis_prime_du_jour_une_fois()
    {
        ArenaBook book = SoftArena();
        WorldSession w = InArena(Champion(), book);
        long money = w.Money;
        Assert.Equal(ArenaRefusal.None, w.StartArena("premier_sang"));
        Assert.Equal(money - 100, w.Money);   // l'entrée est payée
        Assert.Equal(ArenaRefusal.Running, w.StartArena("premier_sang"));
        List<ArenaNotice> n = Fight(w);
        Assert.Equal(new[] { 1, 2, 3 }, n.Where(x => x.Kind == ArenaNoticeKind.WaveArrived).Select(x => x.Wave));
        Assert.True(n.Any(x => x.Kind == ArenaNoticeKind.Victory), string.Join(", ", n.Select(x => x.Kind + ":" + x.Wave + ":" + x.End)) + " | PV " + w.Zone.Engine.View(w.CombatantId).Health + " mort " + w.Zone.Engine.View(w.CombatantId).IsDead + " présent " + w.Zone.Engine.View(w.CombatantId).IsPresent + " fini " + w.Zone.Engine.IsFinished + " id " + w.CombatantId);
        ArenaNotice victory = n.Single(x => x.Kind == ArenaNoticeKind.Victory);
        Assert.True(victory.First);
        Assert.Contains(n, x => x.Kind == ArenaNoticeKind.RewardGiven);
        Assert.Equal(money - 100 + 600, w.Money);
        Assert.Equal(2, w.Inventory.Count("item.potion_de_soin") - Hero().Inventory.Count(s => s.Item == "item.potion_de_soin"));
        Assert.True(w.ArenaState.HasCleared("premier_sang"));
        Assert.Equal(victory.Ms, w.ArenaState.BestOf("premier_sang"));
        Assert.Equal(1, w.ArenaState.WinsOf("premier_sang"));
        for (int i = 0; i < 3; i++) w.Step();
        Assert.True(w.Narrative!.Knows("fact.arene.premier_sang.vaincu"));
        // Deuxième victoire du jour : la prime du jour (120), jamais la première récompense de nouveau.
        money = w.Money;
        Assert.Equal(ArenaRefusal.None, w.StartArena("premier_sang"));
        n = Fight(w);
        Assert.False(n.Single(x => x.Kind == ArenaNoticeKind.Victory).First);
        Assert.Contains(n, x => x.Kind == ArenaNoticeKind.DailyReward);
        Assert.DoesNotContain(n, x => x.Kind == ArenaNoticeKind.RewardGiven);
        Assert.Equal(money - 100 + 120, w.Money);
        // Troisième victoire le même jour : rien que la gloire (et une victoire de plus).
        money = w.Money;
        Assert.Equal(ArenaRefusal.None, w.StartArena("premier_sang"));
        n = Fight(w);
        Assert.DoesNotContain(n, x => x.Kind == ArenaNoticeKind.DailyReward || x.Kind == ArenaNoticeKind.RewardGiven);
        Assert.Equal(money - 100, w.Money);
        Assert.Equal(3, w.ArenaState.WinsOf("premier_sang"));
        Assert.Equal(new[] { "premier_sang" }, w.ArenaState.Cleared);
        // Sauvegardée en version 39 (V3.23 : boss du monde ; l'arène depuis la 38), relue telle quelle.
        string text = SaveJsonReader.Write(w.Save());
        Assert.Contains(SaveVersion.Current, text, StringComparison.Ordinal);
        SavedArena read = SaveJsonReader.Read(text).Save!.Character!.Arena;
        Assert.Equal((w.ArenaState.BestOf("premier_sang"), 3L, w.Day), (read.BestOf("premier_sang"), read.WinsOf("premier_sang"), read.PaidOn("premier_sang")!.Value));
        // L'épreuve suivante s'ouvre.
        Assert.Equal(ArenaRefusal.None, w.CanStartArena("crocs_et_defenses"));
    }

    [Fact]
    public void Recompense_due_sac_plein_reclamee_une_seule_fois()
    {
        ArenaBook book = SoftArena();
        // Sac plein : la première récompense (des potions) ne tient pas.
        SavedCharacter hero = Champion();
        var stuffed = new List<ItemStack>();
        for (int i = 0; i < 24; i++) stuffed.Add(new ItemStack("item.peau_de_loup", 20));
        WorldSession w = InArena(hero.WithItems(stuffed, new Dictionary<string, string>()), book);
        Assert.Equal(ArenaRefusal.None, w.StartArena("premier_sang"));
        long money = w.Money;
        List<ArenaNotice> n = Fight(w);
        Assert.Contains(n, x => x.Kind == ArenaNoticeKind.RewardOwed);
        Assert.Equal(money, w.Money);   // rien n'est donné, pas même l'or
        Assert.True(w.ArenaState.IsOwed("premier_sang"));
        string before = State(w);
        Assert.Equal(ArenaRefusal.BagFull, w.ClaimArena("premier_sang"));
        Assert.Equal(before, State(w));   // refus atomique
        // De la place : réclamée une fois, puis plus rien.
        Assert.Equal(InventoryRefusal.None, w.Inventory.Remove("item.peau_de_loup", 40));
        Assert.Equal(ArenaRefusal.None, w.ClaimArena("premier_sang"));
        Assert.Equal(money + 600, w.Money);
        Assert.False(w.ArenaState.IsOwed("premier_sang"));
        Assert.Equal(ArenaRefusal.NothingOwed, w.ClaimArena("premier_sang"));
        Assert.Equal(money + 600, w.Money);
    }

    [Fact]
    public void Combattant_reste_apres_sa_manche_toujours_passager()
    {
        // Relecture indépendante de la PR #372 : un combattant dont le départ est refusé à la fin de sa manche reste passager (ni expérience,
        // ni butin, ni bestiaire) ; c'est ce que fait EndArena quand Zone.Leave échoue.
        ArenaBook book = SoftArena();
        WorldSession w = InArena(Champion(), book);
        Assert.Equal(ArenaRefusal.None, w.StartArena("premier_sang"));
        string? fighter = null;
        for (int i = 0; i < 400 && fighter == null; i++) { w.Step(); fighter = NearestFighter(w); }
        Assert.NotNull(fighter);
        w.StrandArenaFighter(fighter!);
        Assert.Equal(ArenaRefusal.None, w.AbandonArena());
        Assert.Null(w.ArenaNow);
        Assert.True(w.IsArenaFighter(fighter!));
        Assert.False(w.IsArenaFighter("loup1"));
        string source = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "src", "EdS.World", "WorldSession.Arena.cs"));
        Assert.Contains("StrandArenaFighter(id);", source, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("absente")]
    [InlineData("nombre")]
    public void Partie_refusee_si_la_zone_de_l_arene_est_mal_declaree(string how)
    {
        // Revue Codex de la PR #372 : un arena.json dont « data.zone » manque ou n'est pas un texte n'est pas ignoré : la partie est refusée
        // au chemin précis. Seule une zone bien déclarée mais non reliée (données d'essai réduites) laisse la partie sans arène.
        string data = CopyData((file, text) =>
        {
            if (file != "world/arena.json") return text;
            JsonObject root = JsonNode.Parse(text)!.AsObject();
            if (how == "absente") root["data"]!.AsObject().Remove("zone");
            else root["data"]!["zone"] = 12;
            return root.ToJsonString();
        });
        string save = Path.Combine(Path.GetTempPath(), "eds_v322_zone_" + Guid.NewGuid().ToString("N"), "sauvegarde.json");
        Directory.CreateDirectory(Path.GetDirectoryName(save)!);
        SaveStore.Write(save, new WorldSave("zone.vallons", 0, 0, Array.Empty<string>(),
            PlayerCharacters.Create(EdS.Runtime.AdventureSession.PlayerId, EdS.Runtime.AdventureSession.PlayerClass, Progression)));
        InvalidDataException x = Assert.Throws<InvalidDataException>(() =>
            EdS.Runtime.AdventureSession.Load(data, Path.Combine(AppContext.BaseDirectory, "scenarios"), save));
        Assert.Contains("arène du camp", x.Message, StringComparison.Ordinal);
        Assert.Contains("$.data.zone", x.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Abandon_au_tick_de_l_annonce_ceux_en_route_partent_sans_rien_rapporter()
    {
        // Revue Codex de la PR #372 : à l'annonce d'une vague, ses combattants sont entrés au moteur mais n'arrivent qu'au tick suivant ;
        // un abandon à ce moment ne doit pas laisser arriver des combattants hostiles qui rapporteraient de l'expérience.
        ArenaBook book = SoftArena();
        WorldSession w = InArena(Champion(), book);
        long xp = w.Character.Xp;
        Assert.Equal(ArenaRefusal.None, w.StartArena("premier_sang"));
        var steps = new List<SessionStep>();
        bool announced = false;
        for (int i = 0; i < 400 && !announced; i++)
        {
            steps.Add(w.Step());
            announced = w.ArenaNotices.Any(n => n.Kind == ArenaNoticeKind.WaveArrived);
        }
        Assert.True(announced);
        List<string> fighters = w.Zone.Engine.CombatantIds.Where(w.IsArenaFighter).ToList();
        Assert.NotEmpty(fighters);
        Assert.Equal(ArenaRefusal.None, w.AbandonArena());
        Assert.Null(w.ArenaNow);
        for (int i = 0; i < 200; i++)
        {
            if (i % 10 == 0)
                foreach (string id in fighters)
                    try { w.Zone.Engine.Submit(new CombatCommand(w.Zone.Engine.CurrentTick * 50, w.CombatantId, "skill.bastion.frappe_du_rempart", id)); }
                    catch (ArgumentException) { }
                    catch (InvalidOperationException) { }
            steps.Add(w.Step());
        }
        // Ceux qui sont arrivés sont repartis (ou tombés) ; tous restent des combattants de l'arène ; rien n'a été rapporté.
        Assert.All(fighters, id =>
        {
            CombatantPresence v = w.Zone.Engine.PresenceOf(id);
            Assert.True(v.HasLeft || v.IsDead || !v.IsPresent, id);
            Assert.True(w.IsArenaFighter(id), id);
        });
        Assert.Empty(steps.SelectMany(s => s.Experience));
        Assert.Empty(steps.SelectMany(s => s.Loot));
        Assert.Equal(xp, w.Character.Xp);
        Assert.True(w.ArenaState.IsEmpty);
    }

    [Fact]
    public void Unity_teinte_partagee_et_textes_gardes()
    {
        // Relecture indépendante de la PR #372 : la teinte des rares passe par des matières partagées (une par rare et par matière d'origine),
        // rendues avec la vue ; jamais « r.materials » (une copie par rendu et par créature).
        string Unity(string file) => File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", file));
        string style = Unity("StyleLook.cs");
        Assert.Contains("RareCreatureLook.Tint(look, rare);", style, StringComparison.Ordinal);
        int branch = style.IndexOf("RareLooks.Of(id) is RareLook rare", StringComparison.Ordinal);
        int next = style.IndexOf("else if", branch + 10, StringComparison.Ordinal);
        Assert.DoesNotContain("r.materials", style.Substring(branch, next - branch), StringComparison.Ordinal);
        Assert.Contains("StyleLook.Retint(", Unity("RareCreatureLook.cs"), StringComparison.Ordinal);
        Assert.Contains("RareCreatureLook.Release();", Unity("ArenaView.cs"), StringComparison.Ordinal);
        // Les textes du panneau et de la ligne d'état sont gardés tant que rien ne change (pas de LINQ ni de Format à chaque image).
        EdS.Runtime.AdventureSession a = LoadAtBourg(Path.Combine(Path.GetTempPath(), "eds_v322_cache_" + Guid.NewGuid().ToString("N"), "sauvegarde.json"));
        Assert.Same(a.RareEntries(), a.RareEntries());
        Assert.Same(a.ArenaEntries(), a.ArenaEntries());
        IReadOnlyList<EdS.Runtime.RareEntry> before = a.RareEntries();
        a.Advance(0.2);
        Assert.NotSame(before, a.RareEntries());   // le monde a avancé : refaits
        Assert.Equal(before.Select(r => r.Id), a.RareEntries().Select(r => r.Id));
    }

    [Fact]
    public void Abandon_et_sablier_vide_rien_de_gagne()
    {
        ArenaBook book = SoftArena(d => d["challenges"]![0]!["limitMs"] = 10_000);
        WorldSession w = InArena(Champion(), book);
        long money = w.Money;
        Assert.Equal(ArenaRefusal.None, w.StartArena("premier_sang"));
        List<ArenaNotice> n = Fight(w, strike: false);
        Assert.Equal(ArenaEnd.TimeOut, n.Single(x => x.Kind == ArenaNoticeKind.Defeat).End);
        Assert.Equal(money - 100, w.Money);
        Assert.True(w.ArenaState.IsEmpty);
        for (int i = 0; i < 3; i++) w.Step();
        Assert.DoesNotContain(w.Zone.Engine.CombatantIds, id => w.Zone.Engine.PresenceOf(id).IsPresent && id.EndsWith("_arene", StringComparison.Ordinal) == false && id.Contains("_arene_v", StringComparison.Ordinal));
        // Abandon : ses combattants s'en vont, l'entrée est perdue.
        Assert.Equal(ArenaRefusal.None, w.StartArena("premier_sang"));
        for (int i = 0; i < 120; i++) w.Step();
        Assert.NotNull(w.ArenaNow);
        Assert.Equal(ArenaRefusal.None, w.AbandonArena());
        Assert.Null(w.ArenaNow);
        w.Step();
        Assert.Contains(w.ArenaNotices, x => x.Kind == ArenaNoticeKind.Defeat && x.End == ArenaEnd.Abandoned);
        for (int i = 0; i < 3; i++) w.Step();
        Assert.DoesNotContain(w.Zone.Engine.CombatantIds, id => id.Contains("_arene_v", StringComparison.Ordinal) && w.Zone.Engine.PresenceOf(id).IsPresent);
        Assert.Equal(money - 200, w.Money);
        Assert.True(w.ArenaState.IsEmpty);
    }

    [Fact]
    public void Combattants_passagers_ni_experience_ni_butin_ni_bestiaire()
    {
        ArenaBook book = SoftArena();
        WorldSession w = InArena(Champion(), book);
        w.UseCollections(CollectionsJsonReader.ReadFile(CollectionsJsonReader.PathIn(DataDirectory), Texts, ItemsCatalog).Book!);
        long xp = w.Character.Xp;
        Assert.Equal(ArenaRefusal.None, w.StartArena("premier_sang"));
        var steps = new List<SessionStep>();
        for (int i = 0; i < 12_000 && w.ArenaNow != null; i++)
        {
            if (i % 10 == 0)
            {
                string? target = NearestFighter(w);
                if (target != null)
                    try { w.Zone.Engine.Submit(new CombatCommand(w.Zone.Engine.CurrentTick * 50, w.CombatantId, "skill.bastion.frappe_du_rempart", target)); }
                    catch (ArgumentException) { }
                    catch (InvalidOperationException) { }
            }
            steps.Add(w.Step());
        }
        Assert.True(w.ArenaState.HasCleared("premier_sang"));
        Assert.Empty(steps.SelectMany(s => s.Experience));
        Assert.Empty(steps.SelectMany(s => s.Loot));
        Assert.Equal(xp + 400, w.Character.Xp);   // l'expérience de la récompense seulement
        Assert.Equal(0, w.CollectionsState.WinsOf("species.loup"));
        Assert.DoesNotContain(w.Save().Consumed, k => k.Contains("/death/loup_arene", StringComparison.Ordinal));
    }

    // --- Sauvegarde v38 -----------------------------------------------------------------------------------------------------

    [Fact]
    public void Sauvegarde_v38_arene_et_lectures_d_avant()
    {
        var arena = new SavedArena(new[] { "premier_sang", "duel_bertrand" }, new[] { new KeyValuePair<string, long>("premier_sang", 61_250) },
            new[] { new KeyValuePair<string, long>("premier_sang", 4), new KeyValuePair<string, long>("duel_bertrand", 1) },
            new[] { new KeyValuePair<string, long>("premier_sang", 12) }, new[] { "duel_bertrand" });
        var save = new WorldSave("zone.vallons", 0, 0, new[] { PlayerCharacters.PlacesKey }, Hero().WithArena(arena));
        string text = SaveJsonReader.Write(save);
        Assert.Contains("\"arena\": {\"cleared\": [\"duel_bertrand\", \"premier_sang\"], \"best\": {\"premier_sang\": 61250}", text, StringComparison.Ordinal);
        SaveLoadResult read = SaveJsonReader.Read(text);
        Assert.True(read.IsValid, read.Report.ToString());
        Assert.Equal(text, SaveJsonReader.Write(read.Save!));   // forme canonique
        // Une version 36 (forge) ou 37 (donjons) est lue sans arène et réécrite en 40 ; « arena » y est inconnu.
        string v36 = SaveJsonReader.Write(new WorldSave("zone.vallons", 0, 0, new[] { PlayerCharacters.PlacesKey }, Hero())).Replace(SaveVersion.Current, "\"schemaVersion\": 36");
        SaveLoadResult old = SaveJsonReader.Read(v36);
        Assert.True(old.IsValid, old.Report.ToString());
        Assert.True(old.Save!.Character!.Arena.IsEmpty);
        Assert.Contains(SaveVersion.Current, SaveJsonReader.Write(old.Save), StringComparison.Ordinal);
        Assert.Contains("$.data.character.arena", PathsOf(SaveJsonReader.Read(text.Replace(SaveVersion.Current, "\"schemaVersion\": 36")).Report));
        SaveLoadResult v37 = SaveJsonReader.Read(v36.Replace("\"schemaVersion\": 36", "\"schemaVersion\": 37"));
        Assert.True(v37.IsValid, v37.Report.ToString());
        Assert.True(v37.Save!.Character!.Arena.IsEmpty);
        Assert.Contains("$.data.character.arena", PathsOf(SaveJsonReader.Read(text.Replace(SaveVersion.Current, "\"schemaVersion\": 37")).Report));
        // V3.23 : une version 38 (arène, sans boss du monde) est lue avec son arène et réécrite en 40 (V3.23.11).
        SaveLoadResult v38 = SaveJsonReader.Read(text.Replace(SaveVersion.Current, "\"schemaVersion\": 38"));
        Assert.True(v38.IsValid, v38.Report.ToString());
        Assert.Equal(read.Save!.Character!.Arena.Cleared, v38.Save!.Character!.Arena.Cleared);
        Assert.Contains(SaveVersion.Current, SaveJsonReader.Write(v38.Save), StringComparison.Ordinal);
        // Formes refusées au chemin précis.
        Assert.Contains("$.data.character.arena.best.fauves", PathsOf(SaveJsonReader.Read(text.Replace("\"best\": {\"premier_sang\": 61250}", "\"best\": {\"fauves\": 61250}")).Report));
        Assert.Contains("$.data.character.arena.owed[0]", PathsOf(SaveJsonReader.Read(text.Replace("\"owed\": [\"duel_bertrand\"]", "\"owed\": [\"fauves\"]")).Report));
        Assert.Contains("$.data.character.arena.cleared", PathsOf(SaveJsonReader.Read(text.Replace("\"cleared\": [\"duel_bertrand\", \"premier_sang\"]", "\"cleared\": []")).Report));
        Assert.Throws<ArgumentException>(() => new SavedArena(new[] { "a" }, Array.Empty<KeyValuePair<string, long>>(), Array.Empty<KeyValuePair<string, long>>(),
            Array.Empty<KeyValuePair<string, long>>(), new[] { "b" }));
    }

    // --- Collections v3, objets, places -------------------------------------------------------------------------------------

    [Fact]
    public void Collections_v3_paliers_propres_et_grandeurs_des_rares_et_de_l_arene()
    {
        CollectionsBook book = CollectionsJsonReader.ReadFile(CollectionsJsonReader.PathIn(DataDirectory), Texts, ItemsCatalog).Book!;
        Assert.Equal(5, book.SchemaVersion);   // V3.24.6d : version 5
        Species croc = book.SpeciesOf(Croc)!;
        Assert.Equal(new[] { 1, 3, 10 }, book.ThresholdsOf(croc));
        Assert.Equal((0, 1, 2, 3), (book.TierOf(croc, 0), book.TierOf(croc, 1), book.TierOf(croc, 3), book.TierOf(croc, 10)));
        Assert.Equal(book.Thresholds, book.ThresholdsOf(book.SpeciesOf("loup1")));
        Assert.All(Rares.Value.Rares, r => Assert.Equal("rares", book.SpeciesOf(r.Creature)!.Group));
        Assert.All(Rares.Value.Rares, r => Assert.Contains(book.Trophies, t => t.Fact == r.Fact));
        // En version 2, les paliers propres et les grandeurs nouvelles sont refusés.
        JsonObject root = JsonNode.Parse(File.ReadAllText(CollectionsJsonReader.PathIn(DataDirectory)))!.AsObject();
        root["schemaVersion"] = 2;
        CollectionsLoadResult v2 = CollectionsJsonReader.Read(root.ToJsonString(), Texts, ItemsCatalog);
        Assert.Null(v2.Book);
        Assert.Contains(v2.Report.Errors, e => e.Path.EndsWith(".thresholds", StringComparison.Ordinal));
        Assert.Contains(v2.Report.Errors, e => e.Path.EndsWith(".metric", StringComparison.Ordinal) && e.Message.Contains("arène", StringComparison.Ordinal));
    }

    [Fact]
    public void Equipement_des_rares_et_de_l_arene_borne()
    {
        IReadOnlyList<ItemDefinition> named = ItemsCatalog.Items.Where(i => i.Named && i.Slot != null).ToList();
        IReadOnlyList<ItemDefinition> mine = named.Where(i => i.Id.StartsWith("item.v322.", StringComparison.Ordinal)).ToList();
        Assert.Equal(14, mine.Count);
        foreach (ItemDefinition it in mine)
        {
            List<ItemDefinition> before = named.Where(i => i.Slot == it.Slot && !i.Id.StartsWith("item.v322.", StringComparison.Ordinal)).ToList();
            Assert.NotEmpty(before);
            foreach (KeyValuePair<string, int> stat in Bonus(it))
                Assert.True(stat.Value <= before.Max(b => Bonus(b).TryGetValue(stat.Key, out int v) ? v : 0), $"{it.Id} : {stat.Key}");
            Assert.True(Bonus(it).Values.Sum() <= before.Max(b => Bonus(b).Values.Sum()), it.Id);
        }
    }

    private static Dictionary<string, int> Bonus(ItemDefinition item)
    {
        JsonNode node = JsonNode.Parse(File.ReadAllText(ItemJsonReader.PathIn(DataDirectory)))!["data"]!["items"]!.AsArray().Single(n => (string)n!["id"]! == item.Id)!;
        return node["bonus"]?.AsObject().ToDictionary(e => e.Key, e => e.Value!.GetValue<int>()) ?? new Dictionary<string, int>();
    }

    [Fact]
    public void Rares_placees_dans_leur_secteur_loin_des_portes_et_des_points_surs_au_niveau_de_leur_lieu()
    {
        foreach (NamedRare r in Rares.Value.Rares)
        {
            ZoneDefinition zone = Linked.Single(z => z.Id == r.Zone);
            Population p = zone.Populations.Single(x => x.Creature == r.Creature);
            GroundVector home = p.Template.Placement!.Position;
            double Dist(GroundVector a) => Math.Sqrt(Math.Pow((a.X.Raw - home.X.Raw) / 1e4, 2) + Math.Pow((a.Z.Raw - home.Z.Raw) / 1e4, 2));
            double margin = zone.Sheltered ? 6 : 12;
            Assert.All(zone.Doors, d => Assert.True(Dist(d.Position) > margin, $"{r.Id} : porte {d.Id}"));
            Assert.All(zone.SafePoints, s => Assert.True(Dist(s.Position) > margin, $"{r.Id} : point sûr {s.Id}"));
            // Une rare est au moins du niveau de départ de son lieu.
            Assert.True(p.Level >= zone.MinLevelAt(home) - 1, $"{r.Id} : niveau {p.Level}, lieu {zone.MinLevelAt(home)}");
        }
    }
}
