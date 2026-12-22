using System.Text;
using System.Text.Json.Nodes;
using EdS.Data.Json;
using EdS.Data.Merchants;
using EdS.Data.Saves;
using EdS.Data.Seasons;
using EdS.Data.Zones;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Domain.Time;
using EdS.Runtime;
using EdS.Tools.Saves;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.24.5 (« une météo qui compte », décision de Damien du 19 décembre 2026 ; réponse 4 : le gué en crue est coupé quelques jours au
/// printemps, jamais le chemin) : la crue des gués (saisons, schéma 4), l'incendie d'un champ (zones, schéma 21), le Fils de l'Orage et la
/// pierre de l'orage ; règles pures, validation au chemin précis, refus atomiques, partie (gués fermés, renouvellement, épaves, feu).
/// </summary>
[Trait("Category", "World")]
public class V3245MeteoTests
{
    private const string Vallons = "zone.vallons", GueSud = "gue_vallee_sud", GueNord = "gue_vallee_nord", Fire = "incendie_champ";

    private static readonly Lazy<ZoneDefinition> Plain = new(() => Zone());

    private static readonly Lazy<SeasonBook> Seasons = new(() =>
    {
        SeasonLoadResult r = SeasonJsonReader.ReadFile(SeasonJsonReader.PathIn(DataDirectory), Plain.Value, null, ItemsCatalog);
        Assert.True(r.IsValid, r.Report.ToString());
        return r.Book!;
    });

    private static WorldEventDefinition FireEvent => Plain.Value.Events.Single(e => e.Id == Fire);

    private static long Spring => EssaiSave.SpringProbe;
    private static long Summer => EssaiSave.SummerProbe;
    private static long Winter => EssaiSave.WinterProbe;

    private static long TickOf(long day, int minute) => WorldEventSchedule.TickAt(new WorldClock(50), checked(day * 1440 + minute));

    private static SavedCharacter Hero10(params SavedEvent[] events) => Hero().WithXp(2350).WithEvents(events);

    private static WorldSession Open(ZoneDefinition zone, SavedCharacter hero, long tick, long? utc, IEnumerable<string>? consumed = null, Market? market = null,
        GroundVector? exact = null)
    {
        var w = new WorldSession(new WorldSave(Vallons, tick, 0, (consumed ?? Array.Empty<string>()).Append(PlayerCharacters.PlacesKey).Distinct(StringComparer.Ordinal), hero),
            zone, ShippedData, Progression, ItemsCatalog, Book(zone), market: market, place: exact, exactPlace: exact != null,
            seasons: utc is null ? null : Seasons.Value, civilUtcSeconds: utc);
        return w;
    }

    private static GroundVector? Me(WorldSession w) => w.Zone.Engine.View(w.CombatantId).Position;

    private static bool FordObstacle(WorldSession w, string passage) =>
        w.Zone.Setup.Space!.Obstacles.Any(o => o.Id == Plain.Value.Passages.Single(p => p.Id == passage).Obstacle);

    /// <summary>Premier jour du monde (à partir de 2) en crue d'après la pluie, dont le lendemain ne l'est pas (<paramref name="endsNext"/>).</summary>
    private static long FloodDay(bool endsNext)
    {
        SeasonFlood f = Seasons.Value.Flood!;
        for (long d = 2; d < 2000; d++)
            if (FloodRules.RainBefore(Vallons, d, f.RainDays) >= f.RainNeeded && (!endsNext || FloodRules.RainBefore(Vallons, d + 1, f.RainDays) < f.RainNeeded)) return d;
        throw new InvalidOperationException("aucun jour de crue");
    }

    private static IEnumerable<EventOccurrence> FireOccurrences(long fromDay = 2)
    {
        WorldEventDefinition e = FireEvent;
        for (long window = fromDay / e.EveryDays; window < 400; window++)
            if (WorldEventSchedule.InWindow(Vallons, Vallons, e, window) is EventOccurrence o && o.Day >= fromDay) yield return o;
    }

    // --- Données et versions ---------------------------------------------------------------------------------------------------

    [Fact]
    public void Donnees_livrees_et_versions()
    {
        Assert.Equal((4, 3, 21, 20), (SeasonValidator.CurrentSchemaVersion, SeasonValidator.Schema3, ZoneValidator.CurrentSchemaVersion, ZoneValidator.FactsSchemaVersion));
        SeasonFlood f = Seasons.Value.Flood!;
        Assert.Equal(new[] { GueSud, GueNord }, f.Passages);
        Assert.Equal((3, 20, 25), (f.RainDays, f.RainNeeded, (int)f.WarnMeters.ToDouble()));
        Assert.Equal(new[] { "epave_gue_sud", "epave_gue_nord" }, f.Wrecks.Select(w => w.Id));
        Assert.True(f.Span.Contains(new CivilDate(2027, 3, 1)) && f.Span.Contains(new CivilDate(2027, 5, 31)));
        Assert.False(f.Span.Contains(new CivilDate(2027, 6, 1)) || f.Span.Contains(new CivilDate(2027, 2, 28)));
        // Le pont suspendu n'est jamais coupé par la crue : le chemin reste ouvert.
        Assert.DoesNotContain("pont_suspendu", f.Passages);
        WorldEventDefinition e = FireEvent;
        Assert.Equal((WorldEventKind.Fire, 16, 8, 2, 10, 6, 50), (e.Kind, e.Fire!.Cells, e.Fire.LostCells, e.Fire.SpreadMinutes, e.Fire.BurnMinutes, e.Fire.FarmerMinutes, e.Fire.FarmersPercent));
        Assert.Equal(new[] { "summer" }, e.Fire.Seasons);
        Assert.Equal(new[] { "clear" }, e.Weather!.Kinds);
        Assert.Equal(("fact.event.incendie_champ.eteint", "fact.event.incendie_champ.brule", 5), (e.Reward!.Fact, e.LostFact, e.MinLevel));
        // Le Fils de l'Orage : par orage seulement, aux pierres levées ; la pierre de l'orage ne se lit qu'à l'éclair ; le champ brûlé fait monter la farine.
        JsonNode rares = JsonNode.Parse(File.ReadAllText(RaresJsonReader.PathIn(DataDirectory)))!;
        JsonNode rare = rares["data"]!["rares"]!.AsArray().Single(r => (string)r!["id"]! == "fils_orage")!;
        Assert.Equal("storm", (string)rare["when"]!["weather"]![0]!);
        Assert.Contains(Plain.Value.Populations, p => p.Creature == "echo_rare_fils_orage" && p.Rare != null);
        Assert.True(Plain.Value.Places.Single(p => p.Id == "cercle_des_pierres_levees").Contains(Plain.Value.Setup.Combatants.Single(c => c.Id == "echo_rare_fils_orage").Placement!.Position));
        JsonNode stone = JsonNode.Parse(File.ReadAllText(Path.Combine(DataDirectory, "world", "exploration.json")))!["data"]!["stones"]!.AsArray()
            .Single(s => (string)s!["id"]! == "pierre_de_l_orage")!;
        Assert.Equal("storm", (string)stone["legible"]!["weather"]![0]!);
        MarketShock shock = ShippedMerchants.Shocks.Single(s => s.Id == "champ_brule");
        Assert.Equal(("zone.vallons/incendie_champ", "lost", 3, 130), (shock.Event, shock.Outcome, shock.Days, shock.PricePercent));
        foreach (string key in new[] { "text.event.incendie_champ.debut", "text.event.incendie_champ.passee", "text.v3245.crue.gue", "text.v3245.epave.fouiller",
            "text.v3245.rare.fils_orage.name", "text.v3245.stone.pierre_de_l_orage.text", "text.v3245.fermier.crue", "text.v3245.feu.puiser",
            "text.v3245.fermier.incendie_eteint", "text.v3245.fermier.incendie_brule" })
            Assert.True(Texts.Has(key), key);
    }

    // --- Saisons, schéma 4 : la crue ----------------------------------------------------------------------------------------------

    private static SeasonLoadResult SeasonsMutated(Action<JsonObject> edit)
    {
        JsonObject root = JsonNode.Parse(File.ReadAllText(SeasonJsonReader.PathIn(DataDirectory)))!.AsObject();
        edit(root);
        return SeasonJsonReader.Read(root.ToJsonString(), Plain.Value, null, ItemsCatalog);
    }

    private static JsonObject FloodOf(JsonObject root) => root["data"]!["flood"]!.AsObject();

    private static string FirstError(SeasonLoadResult r)
    {
        Assert.False(r.IsValid);
        return r.Report.Errors[0].Path;
    }

    [Fact]
    public void Saisons_v4_crue_refusee_au_chemin_precis_et_v3_encore_lue()
    {
        SeasonLoadResult v3 = SeasonsMutated(r => { r["schemaVersion"] = 3; r["data"]!.AsObject().Remove("flood"); });
        Assert.True(v3.IsValid, v3.Report.ToString());
        Assert.Null(v3.Book!.Flood);
        Assert.False(v3.Book.FloodsPassage(GueSud));
        Assert.Equal("$.data.flood", FirstError(SeasonsMutated(r => r["schemaVersion"] = 3)));
        Assert.Equal("$.data.flood", FirstError(SeasonsMutated(r => r["data"]!.AsObject().Remove("flood"))));
        Assert.Equal("$.schemaVersion", FirstError(SeasonsMutated(r => r["schemaVersion"] = 5)));
        Assert.Equal("$.data.flood.passages[0]", FirstError(SeasonsMutated(r => FloodOf(r)["passages"]![0] = "gue_imaginaire")));
        Assert.Equal("$.data.flood.passages[0]", FirstError(SeasonsMutated(r => FloodOf(r)["passages"]![0] = "glace_du_lac")));   // déjà la glace
        Assert.Equal("$.data.flood.passages[1]", FirstError(SeasonsMutated(r => FloodOf(r)["passages"]![1] = GueSud)));
        Assert.Equal("$.data.flood.passages", FirstError(SeasonsMutated(r => FloodOf(r)["passages"] = new JsonArray())));
        Assert.Equal("$.data.flood.rainDays", FirstError(SeasonsMutated(r => FloodOf(r)["rainDays"] = 8)));
        Assert.Equal("$.data.flood.rainNeeded", FirstError(SeasonsMutated(r => FloodOf(r)["rainNeeded"] = 0)));
        Assert.Equal("$.data.flood.rainNeeded", FirstError(SeasonsMutated(r => FloodOf(r)["rainNeeded"] = 73)));   // 3 jours : 72 au plus
        Assert.Equal("$.data.flood.warnMeters", FirstError(SeasonsMutated(r => FloodOf(r)["warnMeters"] = 0.5)));
        Assert.Equal("$.data.flood.from.day", FirstError(SeasonsMutated(r => FloodOf(r)["from"]!.AsObject().Remove("day"))));
        Assert.Equal("$.data.flood.wrecks[0].at", FirstError(SeasonsMutated(r => FloodOf(r)["wrecks"]![0]!["at"] = new JsonArray(335, 650))));   // dans le gué
        Assert.Equal("$.data.flood.wrecks[0].items[0].item", FirstError(SeasonsMutated(r => FloodOf(r)["wrecks"]![0]!["items"]![0]!["item"] = "item.epave_inconnue")));
        Assert.Equal("$.data.flood.wrecks[0].items[0].count", FirstError(SeasonsMutated(r => FloodOf(r)["wrecks"]![0]!["items"]![0]!["count"] = 0)));
        Assert.Equal("$.data.flood.wrecks[0].days", FirstError(SeasonsMutated(r => FloodOf(r)["wrecks"]![0]!["days"] = 8)));
        Assert.Equal("$.data.flood.wrecks[0].name", FirstError(SeasonsMutated(r => FloodOf(r)["wrecks"]![0]!["name"] = "Épave")));
        Assert.Equal("$.data.flood.wrecks[1].id", FirstError(SeasonsMutated(r => FloodOf(r)["wrecks"]![1]!["id"] = "epave_gue_sud")));
        Assert.Equal("$.data.flood.wrecks[0]", FirstError(SeasonsMutated(r =>
        {
            JsonObject w = FloodOf(r)["wrecks"]![0]!.AsObject();
            w["xp"] = 0;
            w["money"] = 0;
            w.Remove("items");
        })));
        Assert.Equal("$.data.flood.wrecks[0].vase", FirstError(SeasonsMutated(r => FloodOf(r)["wrecks"]![0]!["vase"] = 1)));   // champ inconnu
    }

    // --- Zones, schéma 21 : l'incendie ---------------------------------------------------------------------------------------------

    private static ZoneLoadResult ZoneMutated(Action<JsonObject> edit)
    {
        JsonObject root = JsonNode.Parse(File.ReadAllText(ZoneJsonReader.PathIn(DataDirectory, Vallons)))!.AsObject();
        edit(root);
        return ZoneJsonReader.Read(root.ToJsonString(), ScenariosDirectory, ShippedData, ItemsCatalog);
    }

    private static int FireIndex => Plain.Value.Events.ToList().FindIndex(e => e.Id == Fire);

    private static JsonObject FireOf(JsonObject root) => root["data"]!["events"]![FireIndex]!.AsObject();

    private static string FirstError(ZoneLoadResult r)
    {
        Assert.False(r.IsValid);
        return r.Report.Errors[0].Path;
    }

    [Fact]
    public void Zone_v21_incendie_refuse_au_chemin_precis()
    {
        int i = FireIndex;
        string p = $"$.data.events[{i}]";
        Assert.Equal(p + ".kind", FirstError(ZoneMutated(r => r["schemaVersion"] = 20)));
        Assert.Equal(p + ".fire", FirstError(ZoneMutated(r => FireOf(r).Remove("fire"))));
        Assert.Equal("$.data.events[0].fire", FirstError(ZoneMutated(r => r["data"]!["events"]![0]!["fire"] = FireOf(r)["fire"]!.DeepClone())));
        Assert.Equal(p + ".groups[0].creatures", FirstError(ZoneMutated(r => FireOf(r)["groups"]![0]!["creatures"] = new JsonArray())));
        Assert.Equal(p + ".groups[0].position", FirstError(ZoneMutated(r => FireOf(r)["groups"]![0]!["position"] = new JsonArray(-10, -54))));   // hors du champ
        Assert.Equal(p + ".groups[0].position", FirstError(ZoneMutated(r => FireOf(r)["groups"]![0]!.AsObject().Remove("position"))));
        Assert.Equal(p + ".fire.seasons[0]", FirstError(ZoneMutated(r => FireOf(r)["fire"]!["seasons"]![0] = "ete")));
        Assert.Equal(p + ".fire.lostCells", FirstError(ZoneMutated(r => FireOf(r)["fire"]!["lostCells"] = 17)));
        Assert.Equal(p + ".fire.columns", FirstError(ZoneMutated(r => FireOf(r)["fire"]!["columns"] = 13)));
        Assert.Equal(p + ".fire.cell", FirstError(ZoneMutated(r => FireOf(r)["fire"]!["cell"] = 1)));
        Assert.Equal(p + ".fire.spreadMinutes", FirstError(ZoneMutated(r => FireOf(r)["fire"]!["spreadMinutes"] = 0)));
        Assert.Equal(p + ".fire.farmersPercent", FirstError(ZoneMutated(r => FireOf(r)["fire"]!["farmersPercent"] = 101)));
        Assert.Equal(p + ".fire.wells[0]", FirstError(ZoneMutated(r => FireOf(r)["fire"]!["wells"]![0] = new JsonArray(-86, -46))));   // dans la grange
        Assert.Equal(p + ".fire.wells", FirstError(ZoneMutated(r => FireOf(r)["fire"]!["wells"] = new JsonArray())));
        Assert.Equal(p + ".fire", FirstError(ZoneMutated(r => FireOf(r)["fire"]!["origin"] = new JsonArray(-92, -50))));   // une case dans la grange
        // Revue Codex de la PR #409 (P2, a26cfaa) : des valeurs extrêmes représentables (922 337 203 685 477,5807 m) ou hors de l'aire sont
        // refusées au chemin précis, sans exception : le coin et le champ entier sont bornés avant tout calcul de centre ; puits et place du
        // feu aussi.
        JsonNode Extreme() => JsonValue.Create(922337203685477.5807m);
        Assert.Equal(p + ".fire.origin", FirstError(ZoneMutated(r => FireOf(r)["fire"]!["origin"]![0] = Extreme())));
        Assert.Equal(p + ".fire.origin", FirstError(ZoneMutated(r => FireOf(r)["fire"]!["origin"]![1] = -Extreme().GetValue<decimal>())));
        Assert.Equal(p + ".fire.origin", FirstError(ZoneMutated(r => FireOf(r)["fire"]!["origin"] = new JsonArray(4000, -68))));   // hors de l'aire
        Assert.Equal(p + ".fire.origin", FirstError(ZoneMutated(r => FireOf(r)["fire"]!["origin"] = new JsonArray(4090, 4090))));   // le champ déborde la borne
        Assert.Equal(p + ".fire.wells[1]", FirstError(ZoneMutated(r => FireOf(r)["fire"]!["wells"]![1] = new JsonArray(Extreme(), 0))));
        Assert.Equal(p + ".groups[0].position", FirstError(ZoneMutated(r => FireOf(r)["groups"]![0]!["position"] = new JsonArray(Extreme(), Extreme()))));
        // Revue Codex de la PR #409 (P2) : un seul incendie par zone (la partie n'en suit qu'un) : un second, valide par ailleurs, est refusé
        // à sa sorte.
        int count = Plain.Value.Events.Count;
        ZoneLoadResult twice = ZoneMutated(r =>
        {
            JsonObject second = FireOf(r).DeepClone().AsObject();
            second["id"] = "incendie_bis";
            r["data"]!["events"]!.AsArray().Add(second);
        });
        Assert.Equal($"$.data.events[{count}].kind", FirstError(twice));
        Assert.Contains("un seul incendie par zone", twice.Report.Errors[0].Message, StringComparison.Ordinal);
        Assert.Single(twice.Report.Errors);
        // Un incendie sans créature n'est pas lié à un secteur ; la version 20 est encore lue sans lui.
        ZoneLoadResult v20 = ZoneMutated(r => { r["schemaVersion"] = 20; r["data"]!["events"]!.AsArray().RemoveAt(i); });
        Assert.True(v20.IsValid, v20.Report.ToString());
        Assert.DoesNotContain(v20.Zone!.Events, e => e.Kind == WorldEventKind.Fire);
    }

    // --- Règles pures -------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Crue_regle_pure_de_la_date_et_de_la_pluie()
    {
        SeasonFlood f = Seasons.Value.Flood!;
        Assert.Equal((0, 1, 2, 3), (FloodRules.RainPoints(WeatherKind.Mist), FloodRules.RainPoints(WeatherKind.Drizzle), FloodRules.RainPoints(WeatherKind.Shower), FloodRules.RainPoints(WeatherKind.Storm)));
        for (long d = 0; d < 60; d++)
        {
            WeatherDay day = WorldWeather.Day(Vallons, d);
            Assert.Equal(Enumerable.Range(0, 8).Sum(s => FloodRules.RainPoints(day.Slot(s))), FloodRules.RainOf(Vallons, d));
        }
        Assert.Equal(0, FloodRules.RainOf(Vallons, -1));
        long flood = FloodDay(false);
        Assert.Equal(FloodRules.RainOf(Vallons, flood - 1) + FloodRules.RainOf(Vallons, flood - 2) + FloodRules.RainOf(Vallons, flood - 3), FloodRules.RainBefore(Vallons, flood, 3));
        Assert.True(FloodRules.Flooded(f, Vallons, flood, new CivilDate(2027, 4, 15)));
        Assert.False(FloodRules.Flooded(f, Vallons, flood, null));   // sans date : jamais
        Assert.False(FloodRules.Flooded(f, Vallons, flood, new CivilDate(2027, 7, 15)));   // pas au printemps
        Assert.False(FloodRules.Flooded(f, Vallons, 0, new CivilDate(2027, 4, 15)));   // jour 0 : beau, aucune pluie avant
        // Environ un jour sur douze de printemps en crue, par épisodes de quelques jours du monde (proposition de Claude).
        int flooded = Enumerable.Range(3, 2000).Count(d => FloodRules.Flooded(f, Vallons, d, new CivilDate(2027, 4, 15)));
        Assert.InRange(flooded, 100, 260);
        Assert.True(SaveValidator.IsEventKey(FloodRules.WreckKey(Vallons, flood, "epave_gue_sud")));
        // Relecture indépendante de la PR #409 : épisodes de crue (deux jours de crue séparés de moins de « days » jours secs : le même).
        FloodWreck wreck = f.Wrecks[0];
        Assert.Equal(2, wreck.Days);
        var days = new HashSet<long> { 10, 12, 20, 30, 33 };
        bool Wet(long d) => days.Contains(d);
        Assert.Equal((10L, 10L, 20L, 30L, 33L), (FloodRules.EpisodeStart(10, 2, Wet), FloodRules.EpisodeStart(12, 2, Wet), FloodRules.EpisodeStart(20, 2, Wet),
            FloodRules.EpisodeStart(30, 2, Wet), FloodRules.EpisodeStart(33, 2, Wet)));   // 30 et 33 : deux jours secs entre eux, deux épisodes
        long Ep(long day) => FloodRules.WreckThere(wreck, day, Wet, out long e) ? e : -1;
        Assert.Equal(new long[] { -1, 10, -1, 10, 10, -1, 20, 20, -1 }, new long[] { 10, 11, 12, 13, 14, 15, 21, 22, 23 }.Select(Ep));
        Assert.Equal(new long[] { 30, 30, -1, 33, 33 }, new long[] { 31, 32, 33, 34, 35 }.Select(Ep));
        Assert.Equal($"zone.vallons/flood/{flood}/epave_gue_sud", FloodRules.WreckKey(Vallons, flood, "epave_gue_sud"));
    }

    [Fact]
    public void Gue_qui_monte_porte_le_joueur_sur_sa_rive()
    {
        SpaceObstacle ford = Plain.Value.Setup.Space!.Obstacles.Single(o => o.Id == "riviere_vallee_gue_sud");
        var center = GroundVector.FromRaw((long)ford.Points.Average(p => p.X.Raw), (long)ford.Points.Average(p => p.Z.Raw));
        Fixed r = Fixed.FromRatio(1, 2);
        // Un peu à l'est du milieu : la rive est d'abord ; les deux rives hors de la bande, à plus d'un mètre de plus que le rayon.
        var east = new GroundVector(center.X + Fixed.FromRatio(3, 10), center.Z);
        IReadOnlyList<GroundVector> banks = FloodRules.BankSpots(ford.Points, east, r);
        Assert.Equal(2, banks.Count);
        Assert.True(banks[0].X > center.X && banks[1].X < center.X);
        var polygon = new ConvexPolygon(ford.Points);
        foreach (GroundVector b in banks) Assert.False(polygon.Contains(b.X.Raw, b.Z.Raw));
        Assert.Equal(FloodRules.BankSpots(ford.Points, east, r), banks);   // déterministe
        var west = new GroundVector(center.X - Fixed.FromRatio(3, 10), center.Z);
        Assert.True(FloodRules.BankSpots(ford.Points, west, r)[0].X < center.X);
        Assert.Empty(FloodRules.BankSpots(ford.Points, new GroundVector(center.X + Fixed.FromInt(30), center.Z), r));
        // La partie s'en sert pour un gué de la crue (pas pour un autre passage).
        Assert.Equal(banks, WorldSession.OffSeasonalStrip(Plain.Value, Seasons.Value, east, r));
    }

    [Fact]
    public void Feu_regle_pure_deterministe_gestes_et_issues()
    {
        EventOccurrence o = FireOccurrences().First();
        var a = new FieldFire(Vallons, FireEvent, o);
        var b = new FieldFire(Vallons, FireEvent, o);
        Assert.Equal(1, a.Count(FireCellState.Burning));
        a.AdvanceTo(o.StartAt + 2);
        Assert.Equal(2, a.Count(FireCellState.Burning));   // une case gagnée toutes les 2 minutes
        b.AdvanceTo(o.StartAt + 2);
        Assert.Equal(Enumerable.Range(0, 16).Select(a.CellState), Enumerable.Range(0, 16).Select(b.CellState));
        // Refus atomiques : jeter sans seau, puiser deux fois, faucher une case loin du feu, jeter sur une case qui ne brûle pas.
        int burning = Enumerable.Range(0, 16).First(i => a.CellState(i) == FireCellState.Burning);
        Assert.False(a.Douse(burning));
        Assert.Equal(FireCellState.Burning, a.CellState(burning));
        Assert.True(a.Fill());
        Assert.False(a.Fill());
        int green = Enumerable.Range(0, 16).First(i => a.CellState(i) == FireCellState.Green && !a.NextToFire(i));
        Assert.False(a.Mow(green));
        Assert.False(a.Douse(green));
        Assert.True(a.Bucket);
        Assert.True(a.Douse(burning));
        Assert.False(a.Bucket);
        Assert.Equal(FireCellState.Doused, a.CellState(burning));
        int edge = Enumerable.Range(0, 16).First(i => a.CellState(i) == FireCellState.Green && a.NextToFire(i));
        Assert.True(a.Mow(edge));
        Assert.Equal(FireCellState.Cut, a.CellState(edge));
        Assert.True(a.Helped);
        // Laissé seul (les fermiers seuls) : l'issue tombe avant la fin, la même à chaque fois.
        var alone = new FieldFire(Vallons, FireEvent, o);
        alone.AdvanceTo(o.EndAt);
        Assert.NotNull(alone.Outcome);
        var again = new FieldFire(Vallons, FireEvent, o);
        again.AdvanceTo(o.EndAt);
        Assert.Equal((alone.Outcome, alone.Count(FireCellState.Burnt)), (again.Outcome, again.Count(FireCellState.Burnt)));
        if (alone.Outcome == EventOutcome.Lost)
            Assert.True(alone.Count(FireCellState.Burnt) >= FireEvent.Fire!.LostCells || alone.Count(FireCellState.Burning) > 0);
        // Éteint tout de suite : réussi.
        var quick = new FieldFire(Vallons, FireEvent, o);
        int start = Enumerable.Range(0, 16).Single(i => quick.CellState(i) == FireCellState.Burning);
        Assert.True(quick.Fill() && quick.Douse(start));
        Assert.Equal(EventOutcome.Won, quick.Outcome);
        Assert.False(quick.Fill());   // fini : plus rien ne change
        Assert.Equal(FieldFire.FarmersSave(Vallons, FireEvent, o), FieldFire.FarmersSave(Vallons, FireEvent, o));
        // Relecture indépendante de la PR #409 : réussi grâce au joueur seulement avec au moins un geste ; sinon les fermiers l'ont éteint.
        Assert.Equal((EventOutcome.Won, (WorldEventNoticeKind?)null), FieldFire.Settlement(EventOutcome.Won, true));
        Assert.Equal((EventOutcome.None, (WorldEventNoticeKind?)WorldEventNoticeKind.Escaped), FieldFire.Settlement(EventOutcome.Won, false));
        Assert.Equal((EventOutcome.Lost, (WorldEventNoticeKind?)WorldEventNoticeKind.Lost), FieldFire.Settlement(EventOutcome.Lost, true));
        Assert.Equal((EventOutcome.Lost, (WorldEventNoticeKind?)WorldEventNoticeKind.Lost), FieldFire.Settlement(EventOutcome.Lost, false));
        Assert.False(alone.Helped);
    }

    // --- Dans la partie : la crue ------------------------------------------------------------------------------------------------------

    [Fact]
    public void Crue_ferme_les_gues_jamais_le_pont_ni_le_registre()
    {
        long day = FloodDay(false);
        string[] opened = { Plain.Value.PassageKey(GueSud), Plain.Value.PassageKey(GueNord), Plain.Value.PassageKey("pont_suspendu") };
        // Au gué sud, le passage ouvert par la quête ; un jour de crue, au printemps : le gué est fermé dès la première session.
        WorldSession w = Open(Zone(342.5, 646), Hero10(), TickOf(day, 12 * 60), Spring, opened);
        w.Step();
        Assert.True(w.Flooded);
        Assert.True(w.FordFlooded(GueSud) && w.FordFlooded(GueNord));
        Assert.False(w.FordFlooded("pont_suspendu"));
        Assert.True(FordObstacle(w, GueSud));
        Assert.Equal(GueSud, w.FloodedFordNear);   // l'avertissement avant d'entrer
        // Rien n'est retiré du registre : la quête des passages reste faite, le gué rouvrira avec la décrue.
        Assert.True(w.IsPassageOpen(GueSud) && w.IsPassageOpen("pont_suspendu"));
        Assert.Contains(Plain.Value.PassageKey(GueSud), w.Save().Consumed);
        // Le même jour en été : pas de crue, le gué est passable.
        WorldSession summer = Open(Zone(342.5, 646), Hero10(), TickOf(day, 12 * 60), Summer, opened);
        summer.Step();
        Assert.False(summer.Flooded);
        Assert.False(FordObstacle(summer, GueSud));
        Assert.Null(summer.FloodedFordNear);
        // Sans date fournie : jamais de crue (option prudente).
        WorldSession undated = Open(Zone(342.5, 646), Hero10(), TickOf(day, 12 * 60), null, opened);
        undated.Step();
        Assert.False(undated.Flooded);
    }

    [Fact]
    public void Crue_qui_monte_en_direct_renouvelle_la_session_et_porte_le_joueur_sur_la_rive()
    {
        long day = FloodDay(false);
        SpaceObstacle ford = Plain.Value.Setup.Space!.Obstacles.Single(o => o.Id == "riviere_vallee_gue_sud");
        double cx = ford.Points.Average(p => p.X.ToDouble()), cz = ford.Points.Average(p => p.Z.ToDouble());
        // Le joueur au milieu du gué, en été (gué passable) ; la date passe au printemps : la crue monte sous lui.
        WorldSession w = Open(Zone(342.5, 646), Hero10(), TickOf(day, 12 * 60), Summer, new[] { Plain.Value.PassageKey(GueSud), Plain.Value.PassageKey(GueNord) },
            exact: new GroundVector(Fixed.FromRaw((long)Math.Round((cx + 0.3) * 10000)), Fixed.FromRaw((long)Math.Round(cz * 10000))));
        w.Step();
        Assert.False(FordObstacle(w, GueSud));
        Assert.True(new ConvexPolygon(ford.Points).Contains(Me(w)!.Value.X.Raw, Me(w)!.Value.Z.Raw));
        w.SetCivilTime(Spring);
        for (int i = 0; i < 6; i++) w.Step();
        Assert.True(w.Flooded);
        Assert.True(FordObstacle(w, GueSud));
        GroundVector at = Me(w)!.Value;
        Assert.False(new ConvexPolygon(ford.Points).Contains(at.X.Raw, at.Z.Raw));
        Assert.True(at.X.ToDouble() > cx);   // sur la rive de son côté (l'est)
        Assert.False(w.IsDefeated);
    }

    [Fact]
    public void Epaves_apres_la_crue_fouillees_une_fois_tout_ou_rien()
    {
        long flood = FloodDay(true);
        FloodWreck sud = Seasons.Value.Flood!.Wrecks.Single(x => x.Id == "epave_gue_sud");
        WorldSession w = Open(Zone(sud.At.X.ToDouble() + 1, sud.At.Z.ToDouble()), Hero10(), TickOf(flood + 1, 9 * 60), Spring);
        w.Step();
        Assert.False(w.Flooded);
        Assert.Equal(new[] { "epave_gue_sud", "epave_gue_nord" }, w.Wrecks.Select(v => v.Wreck.Id));
        // La clé d'une épave est le premier jour de son épisode de crue (une crue intermittente ne la laisse qu'une fois).
        long episode = FloodRules.EpisodeStart(flood, sud.Days, w.FloodOn);
        Assert.All(w.Wrecks, v => Assert.Equal(episode, v.FloodDay));
        Assert.Same(w.Wrecks, w.Wrecks);   // gardées pour le jour (lues à chaque image)
        // Trop loin de l'épave du nord : rien ne change.
        long money = w.Money, xp = w.Character.Xp;
        int planks = w.Inventory.Count("item.planche");
        Assert.Equal(WreckRefusal.TooFar, w.SearchWreck("epave_gue_nord", out WreckView? none));
        Assert.Null(none);
        Assert.Equal((money, xp, planks), (w.Money, w.Character.Xp, w.Inventory.Count("item.planche")));
        Assert.Equal(WreckRefusal.NotHere, w.SearchWreck("epave_inconnue", out _));
        // À l'épave du sud : planches, ferrure, cuivre, expérience ; sa clé de crue au registre du monde.
        Assert.Equal(WreckRefusal.None, w.SearchWreck("epave_gue_sud", out WreckView? found));
        Assert.Equal("epave_gue_sud", found!.Wreck.Id);
        Assert.Equal(planks + 3, w.Inventory.Count("item.planche"));
        Assert.Equal(money + 60, w.Money);
        Assert.Equal(xp + 80, w.Character.Xp);
        Assert.Contains(FloodRules.WreckKey(Vallons, episode, "epave_gue_sud"), w.Save().Consumed);
        Assert.Equal(WreckRefusal.NotHere, w.SearchWreck("epave_gue_sud", out _));
        Assert.Equal(new[] { "epave_gue_nord" }, w.Wrecks.Select(v => v.Wreck.Id));
        // Hors du printemps : ni crue, ni épave.
        WorldSession summer = Open(Zone(sud.At.X.ToDouble() + 1, sud.At.Z.ToDouble()), Hero10(), TickOf(flood + 1, 9 * 60), Summer);
        summer.Step();
        Assert.Empty(summer.Wrecks);
    }

    // --- Dans la partie : l'incendie ---------------------------------------------------------------------------------------------------

    /// <summary>Les Vallons avec le premier puits du champ à la case où le feu de <paramref name="o"/> prend, et le point sûr dessus.</summary>
    private static ZoneDefinition AtTheSpark(EventOccurrence o, GroundVector? well = null)
    {
        WorldEventFire f = FireEvent.Fire!;
        GroundVector c = f.CenterOf(f.CellAt(o.Group.Position!.Value));
        double x = (well ?? c).X.ToDouble(), z = (well ?? c).Z.ToDouble();
        JsonObject root = JsonNode.Parse(File.ReadAllText(ZoneJsonReader.PathIn(DataDirectory, Vallons)))!.AsObject();
        root["data"]!["safePoints"]![0]!["position"] = new JsonArray(x, z);
        root["data"]!["events"]![FireIndex]!["fire"]!["wells"]![0] = new JsonArray(x, z);
        ZoneLoadResult r = ZoneJsonReader.Read(root.ToJsonString(), ScenariosDirectory, ShippedData, ItemsCatalog);
        Assert.True(r.IsValid, r.Report.ToString());
        return r.Zone!;
    }

    [Fact]
    public void Incendie_en_ete_puiser_jeter_eteint_le_feu_et_recompense_une_fois()
    {
        // Le feu qui prend à l'est du champ, loin du sanglier qui y rôde (il chargerait le héros).
        EventOccurrence o = FireOccurrences().First(x => x.Group.Id == "ble_est");
        ZoneDefinition zone = AtTheSpark(o);
        var notices = new List<WorldEventNotice>();
        GroundVector spark = zone.Events.Single(e => e.Id == Fire).Fire!.Wells[0];
        WorldSession w = Open(zone, Hero10(), TickOf(o.StartAt / 1440, (int)(o.StartAt % 1440) - 1), Summer, market: new Market(ShippedMerchants), exact: spark);
        for (int i = 0; i < 400 && w.FieldFireNow is null; i++) notices.AddRange(w.Step().Events);
        Assert.Contains(notices, n => n.Kind == WorldEventNoticeKind.Announced && n.Event == Fire);
        Assert.Contains(notices, n => n.Kind == WorldEventNoticeKind.Started && n.Event == Fire);
        Assert.NotNull(w.FieldFireNow);
        Assert.False(w.FireNeedsBucket);   // au puits : F puise
        Assert.Equal(FireAction.Fill, w.FireActionHere);
        Assert.Equal(FireRefusal.None, w.ActOnFire());
        Assert.True(w.FieldFireNow!.Bucket);
        Assert.True(w.CarriesBucket);   // essai du 21 décembre 2026 : le seau à la main, F ne parle pas au compagnon qui suit
        Assert.Equal(FireAction.Douse, w.FireActionHere);
        int flour = w.Inventory.Count("item.farine_de_ble");
        long money = w.Money;
        Assert.Equal(FireRefusal.None, w.ActOnFire());
        Assert.False(w.CarriesBucket);
        notices.Clear();
        for (int i = 0; i < 3; i++) notices.AddRange(w.Step().Events);
        Assert.Null(w.FieldFireNow);
        Assert.Contains(notices, n => n.Kind == WorldEventNoticeKind.Won && n.Event == Fire);
        Assert.Contains(notices, n => n.Kind == WorldEventNoticeKind.Rewarded && n.Event == Fire);
        Assert.Equal(flour + 4, w.Inventory.Count("item.farine_de_ble"));
        Assert.Equal(money + 250, w.Money);
        Assert.True(w.Narrative!.Knows("fact.event.incendie_champ.eteint"));
        SavedEvent entry = w.EventRegistry.Single(e => e.Id == "zone.vallons/incendie_champ");
        Assert.Equal((1L, 0L, EventOutcome.Won, o.Day), (entry.Won, entry.Lost, entry.Outcome, entry.Last));
        Assert.Equal(FireRefusal.NoFire, w.ActOnFire());   // fini : plus de geste
        Assert.DoesNotContain(w.ActiveShocks, s => s.Id == "champ_brule");   // réussi : la farine ne monte pas
    }

    /// <summary>
    /// Relecture indépendante de la PR #409 : la touche d'action ne sert au champ que si un geste est possible, ou pour dire « va au puits »
    /// près d'une case en feu sans seau ; ailleurs dans le champ, rien n'est pris (portes, coffres, PNJ répondent).
    /// </summary>
    [Fact]
    public void Touche_d_action_au_feu_seulement_pour_un_geste_ou_le_seau()
    {
        EventOccurrence o = FireOccurrences().First(x => x.Group.Id == "ble_est");
        WorldEventFire f = FireEvent.Fire!;
        int spark = f.CellAt(o.Group.Position!.Value);
        long tick = TickOf(o.StartAt / 1440, (int)(o.StartAt % 1440) - 1);
        // Sur la case en feu, sans seau, loin des puits : F dit d'aller au puits, rien ne change.
        WorldSession on = Open(Zone(), Hero10(), tick, Summer, exact: f.CenterOf(spark));
        for (int i = 0; i < 400 && on.FieldFireNow is null; i++) on.Step();
        Assert.NotNull(on.FieldFireNow);
        Assert.Null(on.FireActionHere);
        Assert.True(on.FireNeedsBucket);
        Assert.Equal(FireRefusal.NoBucket, on.ActOnFire());
        Assert.Equal((1, false), (on.FieldFireNow!.Count(FireCellState.Burning), on.FieldFireNow.Bucket));
        // Deux cases plus loin, du blé loin du feu et aucun puits : ni geste ni seau à demander : la touche sert au reste.
        WorldSession far = Open(Zone(), Hero10(), tick, Summer, exact: f.CenterOf(spark + 2 * f.Columns));
        for (int i = 0; i < 400 && far.FieldFireNow is null; i++) far.Step();
        Assert.NotNull(far.FieldFireNow);
        Assert.Null(far.FireActionHere);
        Assert.False(far.FireNeedsBucket);
        Assert.Equal(FireRefusal.TooFar, far.ActOnFire());
        Assert.Equal(0, far.FieldFireNow!.Count(FireCellState.Cut) + far.FieldFireNow.Count(FireCellState.Doused));
    }

    [Fact]
    public void Incendie_hors_saison_sans_date_ou_sous_le_niveau_n_a_pas_lieu()
    {
        EventOccurrence o = FireOccurrences().First();
        ZoneDefinition zone = AtTheSpark(o);
        long tick = TickOf(o.StartAt / 1440, (int)(o.StartAt % 1440) + 1);
        foreach ((long? utc, SavedCharacter hero) in new (long?, SavedCharacter)[] { (Winter, Hero10()), (null, Hero10()), (Summer, Hero()) })
        {
            WorldSession w = Open(zone, hero, tick, utc);
            for (int i = 0; i < 4; i++) w.Step();
            Assert.Null(w.FieldFireNow);
            Assert.False(w.FireNeedsBucket);
            Assert.Null(w.FireActionHere);
            Assert.Equal(FireRefusal.NoFire, w.ActOnFire());
        }
    }

    [Fact]
    public void Incendie_sans_le_joueur_les_fermiers_le_sauvent_ou_le_champ_brule()
    {
        // Deux occurrences finies, l'une sauvée par les fermiers (tirage fixe), l'autre non ; le registre la connaît d'avant.
        var occurrences = FireOccurrences().Take(40).ToList();
        EventOccurrence saved = occurrences.First(o => FieldFire.FarmersSave(Vallons, FireEvent, o));
        EventOccurrence burnt = occurrences.First(o => !FieldFire.FarmersSave(Vallons, FireEvent, o));
        foreach (EventOccurrence o in new[] { saved, burnt })
        {
            var before = new SavedEvent("zone.vallons/incendie_champ", 0, 0, o.Day - 1, EventOutcome.None);
            WorldSession w = Open(Zone(), Hero10(before), TickOf(o.EndAt / 1440, (int)(o.EndAt % 1440) + 5), Summer, market: new Market(ShippedMerchants));
            var notices = new List<WorldEventNotice>();
            for (int i = 0; i < 3; i++) notices.AddRange(w.Step().Events);
            SavedEvent entry = w.EventRegistry.Single(e => e.Id == before.Id);
            Assert.Equal(o.Day, entry.Last);
            if (ReferenceEquals(o, saved))
            {
                Assert.Contains(notices, n => n.Kind == WorldEventNoticeKind.Escaped && n.Event == Fire);
                Assert.Equal(EventOutcome.None, entry.Outcome);
                Assert.DoesNotContain(w.ActiveShocks, s => s.Id == "champ_brule");
                Assert.False(w.Aftermath(Fire));
            }
            else
            {
                Assert.Contains(notices, n => n.Kind == WorldEventNoticeKind.Missed && n.Event == Fire);
                Assert.Equal((EventOutcome.Lost, 1L, o.Day), (entry.Outcome, entry.Lost, entry.LostDay));
                Assert.Contains(w.ActiveShocks, s => s.Id == "champ_brule");   // la farine coûte plus cher quelques jours
                Assert.True(w.Aftermath(Fire));   // le champ noir se voit
                Assert.True(w.Narrative!.Knows("fact.event.incendie_champ.brule"));
                Assert.Equal(0, w.Inventory.Count("item.farine_de_ble"));   // rien du joueur n'est pris
            }
        }
    }

    /// <summary>Minute du monde où le feu de <paramref name="o"/>, laissé aux fermiers seuls, est perdu (null s'il ne l'est pas).</summary>
    private static long? LostMinute(EventOccurrence o)
    {
        var f = new FieldFire(Vallons, FireEvent, o);
        for (long m = o.StartAt; m <= o.EndAt; m++)
        {
            f.AdvanceTo(m);
            if (f.Outcome is EventOutcome r) return r == EventOutcome.Lost ? m : null;
        }
        return null;
    }

    [Fact]
    public void Incendie_perdu_avant_la_fin_champ_noir_des_le_reglement_pendant_trois_jours()
    {
        // Revue Codex de la PR #409 (P2, 8f3db41) : un feu perdu (cases perdues) avant la fin prévue de l'événement : le champ noir se voit dès
        // le règlement de l'échec, et jusqu'à trois jours du monde après la fin prévue ; recalculé du registre (rechargé : de même).
        (EventOccurrence o, long lostAt) = FireOccurrences().Take(40).Select(x => (x, LostMinute(x))).Where(t => t.Item2 is long m && m + 5 < t.x.EndAt)
            .Select(t => (t.x, t.Item2!.Value)).First();
        var before = new SavedEvent("zone.vallons/incendie_champ", 0, 0, o.Day - 1, EventOutcome.None);
        WorldSession w = Open(AtTheSpark(o), Hero10(before), TickOf(lostAt / 1440, (int)(lostAt % 1440) - 1), Summer);
        w.Step();
        Assert.NotNull(w.FieldFireNow);   // le joueur est là, le feu brûle encore
        Assert.False(w.Aftermath(Fire));
        for (int i = 0; i < 400 && w.FieldFireNow != null; i++) w.Step();
        Assert.Null(w.FieldFireNow);
        SavedEvent entry = w.EventRegistry.Single(e => e.Id == before.Id);
        Assert.Equal((o.Day, EventOutcome.Lost), (entry.Last, entry.Outcome));
        Assert.True(WorldEventSchedule.Absolute(w.Zone.Time) < o.EndAt);   // perdu avant la fin prévue
        Assert.True(w.Aftermath(Fire));   // le champ noir tout de suite
        // Recalculé du registre : rechargé avant la fin prévue, juste avant la borne, puis à la borne (fin prévue + 3 jours du monde).
        SavedCharacter saved = w.Save().Character!;
        long end = checked(o.EndAt + FireEvent.AftermathMinutes);
        foreach ((long minute, bool black) in new[] { (lostAt + 2, true), (o.EndAt + 1440, true), (end - 1, true), (end, false) })
        {
            WorldSession later = Open(Zone(), saved, TickOf(minute / 1440, (int)(minute % 1440)), Summer);
            later.Step();
            Assert.Equal(black, later.Aftermath(Fire));
        }
    }

    // --- Relecture indépendante de la PR #420 : ce que montre le champ, image par image ---------------------------------------------

    /// <summary>Suit le champ sans jamais lui faire poser ses questions (après la première image), jusqu'à la fin du feu, comprise.</summary>
    private static (FieldWatch Watch, FieldSight Last) WatchToTheEnd(WorldSession w, Action<WorldSession>? act = null)
    {
        var watch = new FieldWatch();
        Assert.NotNull(w.FieldFireNow);
        Assert.Equal(FieldSight.Burning, watch.See(w, true, true));
        act?.Invoke(w);
        for (int i = 0; i < 40_000 && w.FieldFireNow != null; i++)
        {
            Assert.Equal(FieldSight.Burning, watch.See(w, true, false));
            w.Step();
        }
        Assert.Null(w.FieldFireNow);
        return (watch, watch.See(w, true, false));   // l'image même où le feu finit, entre deux questions
    }

    private static WorldSession OpenBurning(EventOccurrence o, long minute, bool atSpark = false)
    {
        var before = new SavedEvent("zone.vallons/incendie_champ", 0, 0, o.Day - 1, EventOutcome.None);
        ZoneDefinition zone = AtTheSpark(o);
        WorldSession w = Open(zone, Hero10(before), TickOf(minute / 1440, (int)(minute % 1440)), Summer, market: new Market(ShippedMerchants),
            exact: atSpark ? zone.Events.Single(e => e.Id == Fire).Fire!.Wells[0] : null);
        for (int i = 0; i < 400 && w.FieldFireNow is null; i++) w.Step();
        return w;
    }

    [Fact]
    public void Champ_perdu_noir_a_l_image_meme_ou_le_feu_finit()
    {
        // Perdu avant la fin prévue (huit cases), puis « expiré » : encore en feu à la fin de l'événement.
        var lost = FireOccurrences().Take(400).Select(x => (O: x, At: LostMinute(x))).Where(t => t.At != null).ToList();
        EventOccurrence early = lost.First(t => t.At < t.O.EndAt).O;
        foreach ((EventOccurrence o, long at) in lost.Where(t => ReferenceEquals(t.O, early)).Concat(lost.Where(t => t.At == t.O.EndAt).Take(1)).Select(t => (t.O, t.At!.Value)))
        {
            WorldSession w = OpenBurning(o, at - 2);
            (FieldWatch watch, FieldSight last) = WatchToTheEnd(w);
            Assert.Equal(EventOutcome.Lost, watch.Run!.Outcome);
            Assert.Equal(FieldSight.Black, last);
            Assert.NotNull(watch.Field);
            Assert.Equal(FieldSight.Black, watch.See(w, true, true));
            Assert.Equal(FieldSight.None, watch.See(w, false, false));   // dans une maison : rien
            Assert.Null(watch.Field);
        }
    }

    [Fact]
    public void Champ_sauve_garde_ses_traces_jusqu_a_la_fin_du_jour()
    {
        EventOccurrence o = FireOccurrences().First(x => x.Group.Id == "ble_est");
        WorldSession w = OpenBurning(o, o.StartAt - 1, atSpark: true);
        (FieldWatch watch, FieldSight last) = WatchToTheEnd(w, s =>
        {
            Assert.Equal(FireRefusal.None, s.ActOnFire());   // puise
            Assert.Equal(FireRefusal.None, s.ActOnFire());   // jette : la seule case en feu
        });
        Assert.Equal((FieldSight.Saved, EventOutcome.Won), (last, watch.Run!.Outcome!.Value));
        Assert.Equal(1, watch.Run.Count(FireCellState.Doused));
        for (int i = 0; i < 400; i++) w.Step();
        Assert.Equal(FieldSight.Saved, watch.See(w, true, true));
        WorldSession tomorrow = Open(Zone(), w.Save().Character!, TickOf(o.StartAt / 1440 + 1, 60), Summer);
        tomorrow.Step();
        Assert.Equal(FieldSight.Sown, watch.See(tomorrow, true, true));   // le lendemain, le blé debout
        Assert.Null(watch.Run);
    }

    [Fact]
    public void La_gerbe_vise_la_case_touchee_par_le_seau_pas_la_plus_proche_deja_eteinte()
    {
        // Revue Codex de la PR #420 (P2) : le héros est entre la première case (à 2,9 m) et celle que le feu gagne (à 3,1 m), un puits à ses
        // pieds. Il éteint la première, puis la seconde : la première, déjà éteinte, reste la plus proche de lui.
        EventOccurrence o = FireOccurrences().First(x => x.Group.Id == "ble_est");
        WorldEventFire f = FireEvent.Fire!;
        var run = new FieldFire(Vallons, FireEvent, o);
        int first = Enumerable.Range(0, 16).Single(i => run.CellState(i) == FireCellState.Burning);
        run.AdvanceTo(o.StartAt + f.SpreadMinutes);
        int second = Enumerable.Range(0, 16).Single(i => i != first && run.CellState(i) == FireCellState.Burning);
        GroundVector a = f.CenterOf(first), b = f.CenterOf(second);
        Fixed part = Fixed.FromRatio(29, 60);
        var between = new GroundVector(a.X + (b.X - a.X) * part, a.Z + (b.Z - a.Z) * part);
        var before = new SavedEvent("zone.vallons/incendie_champ", 0, 0, o.Day - 1, EventOutcome.None);
        WorldSession w = Open(AtTheSpark(o, between), Hero10(before), TickOf(o.StartAt / 1440, (int)(o.StartAt % 1440) - 1), Summer, market: new Market(ShippedMerchants), exact: between);
        for (int i = 0; i < 2_000 && w.FieldFireNow?.CellState(second) != FireCellState.Burning; i++) w.Step();
        var watch = new FieldWatch();
        foreach ((int cell, bool last) in new[] { (first, false), (second, true) })
        {
            Assert.Equal(FireRefusal.None, w.ActOnFire());   // puise
            watch.See(w, true, false);
            Assert.Equal(-1, watch.Thrown);
            Assert.Equal(FireRefusal.None, w.ActOnFire());   // jette
            if (last) w.Step();   // le feu éteint : réglé au tick même, le feu n'est plus dans la partie
            Assert.Equal(last, w.FieldFireNow is null);
            watch.See(w, true, false);
            Assert.Equal(cell, watch.Thrown);
            Assert.Equal(FireCellState.Doused, watch.Run!.CellState(cell));
            watch.See(w, true, false);
            Assert.Equal(-1, watch.Thrown);   // une seule gerbe
        }
    }

    [Fact]
    public void La_case_d_un_fermier_n_est_jamais_celle_du_seau()
    {
        WorldEventFire f = FireEvent.Fire!;
        EventOccurrence o = FireOccurrences().First();
        var fire = new FieldFire(Vallons, FireEvent, o);
        fire.AdvanceTo(o.StartAt + f.FarmerMinutes - 1);
        Assert.True(fire.Fill());
        Assert.Equal(-1, fire.LastThrown);
        int hero = Enumerable.Range(0, 16).Last(i => fire.CellState(i) == FireCellState.Burning);
        Assert.False(fire.Douse(Enumerable.Range(0, 16).First(i => fire.CellState(i) == FireCellState.Green)));   // l'eau ne touche rien
        Assert.Equal((-1, true), (fire.LastThrown, fire.Bucket));
        Assert.True(fire.Douse(hero));
        fire.AdvanceTo(o.StartAt + f.FarmerMinutes);   // les fermiers en éteignent une autre à la même image
        int farmers = Enumerable.Range(0, 16).Single(i => i != hero && fire.CellState(i) == FireCellState.Doused);
        Assert.Equal((hero, false), (fire.LastThrown, farmers == hero));
    }

    [Fact]
    public void Un_seau_perdu_avec_son_feu_ne_fait_pas_de_gerbe()
    {
        EventOccurrence o = FireOccurrences().First(x => x.Group.Id == "ble_est");
        WorldSession w = OpenBurning(o, o.StartAt - 1, atSpark: true), other = OpenBurning(o, o.StartAt - 1, atSpark: true);
        var watch = new FieldWatch();
        Assert.Equal(FireRefusal.None, w.ActOnFire());
        watch.See(w, true, true);
        watch.See(other, true, true);   // le feu rejoué à l'arrivée : ni seau ni jet
        Assert.Equal(-1, watch.Thrown);
        watch.See(w, true, true);
        Assert.Equal(FireRefusal.None, w.ActOnFire());
        watch.See(w, false, false);     // dans une maison
        Assert.Equal(-1, watch.Thrown);
    }

    [Fact]
    public void Une_case_brule_depuis_qu_elle_a_pris_feu_meme_rejouee_a_l_arrivee()
    {
        EventOccurrence o = FireOccurrences().First();
        var watched = new FieldFire(Vallons, FireEvent, o);
        int start = Enumerable.Range(0, 16).Single(i => watched.CellState(i) == FireCellState.Burning);
        Assert.Equal(o.StartAt, watched.IgnitedAt(start));
        for (long m = o.StartAt + 1; m <= o.StartAt + 5; m++) watched.AdvanceTo(m);
        var back = new FieldFire(Vallons, FireEvent, o);   // revenu de la maison : le feu est rejoué d'un coup
        back.AdvanceTo(o.StartAt + 5);
        for (int i = 0; i < 16; i++) Assert.Equal((watched.CellState(i), watched.IgnitedAt(i)), (back.CellState(i), back.IgnitedAt(i)));
        Assert.Contains(Enumerable.Range(0, 16), i => i != start && back.IgnitedAt(i) > o.StartAt);
        Assert.Equal(2, MeteoLooks.BurnStage(back.Minute - back.IgnitedAt(start), back.Field.BurnMinutes));   // pas redressée au palier 0
    }

    [Fact]
    public void Incendie_exclu_sous_le_niveau_note_au_registre_jamais_manque_apres_coup()
    {
        // Revue Codex de la PR #409 (P2) : une occurrence que les fermiers ne sauveraient pas seuls, vécue sous le niveau 5 : elle n'a pas
        // lieu et est notée au registre sans issue ; le personnage monte au niveau 10 et la partie est rechargée après sa fin : rien n'est
        // jugé après coup (ni « manqué », ni fait d'échec, ni farine plus chère, ni champ noir).
        EventOccurrence o = FireOccurrences().Take(40).First(x => !FieldFire.FarmersSave(Vallons, FireEvent, x));
        var before = new SavedEvent("zone.vallons/incendie_champ", 0, 0, o.Day - 1, EventOutcome.None);
        WorldSession low = Open(AtTheSpark(o), Hero().WithEvents(new[] { before }), TickOf(o.StartAt / 1440, (int)(o.StartAt % 1440) + 1), Summer);
        for (int i = 0; i < 4; i++) low.Step();
        Assert.Null(low.FieldFireNow);
        SavedEvent noted = low.EventRegistry.Single(e => e.Id == before.Id);
        Assert.Equal((o.Day, EventOutcome.None, 0L, 0L), (noted.Last, noted.Outcome, noted.Won, noted.Lost));
        SavedCharacter grown = low.Save().Character!.WithXp(2350);
        Assert.Contains(grown.Events, e => e.Id == before.Id && e.Last == o.Day);   // durable : dans la sauvegarde
        WorldSession later = Open(Zone(), grown, TickOf(o.EndAt / 1440, (int)(o.EndAt % 1440) + 5), Summer, market: new Market(ShippedMerchants));
        var notices = new List<WorldEventNotice>();
        for (int i = 0; i < 3; i++) notices.AddRange(later.Step().Events);
        SavedEvent entry = later.EventRegistry.Single(e => e.Id == before.Id);
        Assert.Equal((o.Day, EventOutcome.None, 0L), (entry.Last, entry.Outcome, entry.Lost));
        Assert.DoesNotContain(notices, n => n.Event == Fire);
        Assert.DoesNotContain(later.ActiveShocks, s => s.Id == "champ_brule");
        Assert.False(later.Aftermath(Fire));
        Assert.False(later.Narrative!.Knows("fact.event.incendie_champ.brule"));
    }

    // --- Revue Codex de la PR #409 (P1) : toutes les entrées d'une session jugent les gués en crue ----------------------------------

    private static readonly Lazy<EssaiSaveResult> FloodEssai = new(() => EssaiSave.Build(DataDirectory, ScenariosDirectory, EssaiSave.FloodPlace));

    private static AdventureSession LoadFlood(long civilUtc, WorldSave? save = null)
    {
        string folder = Path.Combine(Path.GetTempPath(), "eds_v3245_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "essai.json");
        File.WriteAllText(path, save is null ? FloodEssai.Value.Text : SaveJsonReader.Write(save), new UTF8Encoding(false));
        return AdventureSession.LoadAt(DataDirectory, ScenariosDirectory, path, civilUtc);
    }

    private static bool FordClosed(AdventureSession a) =>
        a.World.Zone.Setup.Space!.Obstacles.Any(o => o.Id == Plain.Value.Passages.Single(p => p.Id == GueSud).Obstacle);

    private static GroundVector FordCenter
    {
        get
        {
            SpaceObstacle ford = Plain.Value.Setup.Space!.Obstacles.Single(o => o.Id == Plain.Value.Passages.Single(p => p.Id == GueSud).Obstacle);
            return GroundVector.FromRaw((long)ford.Points.Average(p => p.X.Raw), (long)ford.Points.Average(p => p.Z.Raw));
        }
    }

    [Fact]
    public void Session_ouverte_avant_les_saisons_renouvelee_a_la_premiere_crue_constatee()
    {
        // Une session construite sans saisons ni date (comme une halte avant ce correctif), au gué sud ouvert par la quête ; puis le contenu
        // saisonnier et une date de printemps, un jour de crue : la première crue constatée renouvelle la session, le gué est fermé.
        long day = FloodDay(false);
        string[] opened = { Plain.Value.PassageKey(GueSud), Plain.Value.PassageKey(GueNord) };
        WorldSession w = Open(Zone(342.5, 646), Hero10(), TickOf(day, 12 * 60), null, opened);
        w.Step();
        Assert.False(FordObstacle(w, GueSud));
        w.UseSeasons(Seasons.Value);
        w.SetCivilTime(Spring);
        for (int i = 0; i < 6; i++) w.Step();
        Assert.True(w.Flooded);
        Assert.True(FordObstacle(w, GueSud));
    }

    [Fact]
    public void Halte_et_voyage_rapide_pendant_la_crue_ouvrent_la_session_gues_fermes()
    {
        AdventureSession a = LoadFlood(Spring);
        a.Advance(0.1);
        Assert.Contains(Plain.Value.PassageKey(GueSud), a.World.Save().Consumed);   // le gué est ouvert par la quête : seule la crue le ferme
        Assert.True(a.World.Flooded);
        Assert.True(FordClosed(a));
        // Halte (même chemin que le réveil après la mort : sauvegarde, règle d'arrivée, session construite) : gué fermé dès l'ouverture.
        Assert.True(a.Rest());
        Assert.True(FordClosed(a));
        a.Advance(0.5);
        Assert.True(FordClosed(a));
        // Voyage rapide ailleurs, puis retour au gué : la session d'arrivée s'ouvre gué fermé.
        string elsewhere = Plain.Value.SafePoints.Select(sp => sp.Id).First(id => id != "gue_de_la_vallee" && a.CanTravel(AdventureSession.ZoneId, id) == TravelRefusal.None);
        Assert.Equal(TravelRefusal.None, a.Travel(AdventureSession.ZoneId, elsewhere));
        a.Advance(0.5);
        Assert.Equal(TravelRefusal.None, a.Travel(AdventureSession.ZoneId, "gue_de_la_vallee"));
        Assert.True(FordClosed(a));
        a.Advance(0.5);
        Assert.True(FordClosed(a));
        Assert.True(a.World.Flooded);
    }

    [Fact]
    public void Reprise_dans_le_gue_en_crue_au_point_sur_sans_exception()
    {
        WorldSave essai = FloodEssai.Value.Save;
        var facing = new GroundVector(Fixed.One, Fixed.Zero);
        WorldSave inFord = essai.WithResume(essai.Resume!.WithPosition(new SavedResumePosition(FordCenter, facing)));
        // Règle pure : la place dans le gué est libre sans la crue, pas avec les gués qu'elle ferme ce jour-là au printemps.
        IReadOnlyList<string> closed = WorldSession.FloodClosedKeys(Plain.Value, Seasons.Value, Spring, inFord.WorldTick, AdventureSession.ZoneId);
        Assert.Equal(new[] { Plain.Value.PassageKey(GueNord), Plain.Value.PassageKey(GueSud) }, closed.OrderBy(k => k, StringComparer.Ordinal));
        Assert.Empty(WorldSession.FloodClosedKeys(Plain.Value, Seasons.Value, Summer, inFord.WorldTick, AdventureSession.ZoneId));
        Assert.Empty(WorldSession.FloodClosedKeys(Plain.Value, Seasons.Value, null, inFord.WorldTick, AdventureSession.ZoneId));
        Assert.Empty(WorldSession.FloodClosedKeys(Plain.Value, null, Spring, inFord.WorldTick, AdventureSession.ZoneId));
        Assert.True(WorldSession.ResumePlaceFree(inFord, Plain.Value, Progression, FordCenter, AdventureSession.ZoneId));
        Assert.False(WorldSession.ResumePlaceFree(inFord, Plain.Value, Progression, FordCenter, AdventureSession.ZoneId, closed: closed));
        // Rechargée en été (pas de crue) : la place exacte dans le gué est reprise.
        AdventureSession summer = LoadFlood(Summer, inFord);
        Assert.Equal(facing, summer.ResumedAtPlace);
        Assert.Equal(FordCenter, summer.World.Zone.Engine.View(summer.World.CombatantId).Position);
        // Rechargée au printemps, le gué en crue : repli au point sûr (aucune exception), gué fermé.
        AdventureSession spring = LoadFlood(Spring, inFord);
        Assert.Null(spring.ResumedAtPlace);
        Assert.Equal("gue_de_la_vallee", spring.World.LastSafePoint);
        spring.Advance(0.1);
        Assert.True(FordClosed(spring));
        GroundVector me = spring.World.Zone.Engine.View(spring.World.CombatantId).Position!.Value;
        SpaceObstacle ford = Plain.Value.Setup.Space!.Obstacles.Single(o => o.Id == Plain.Value.Passages.Single(p => p.Id == GueSud).Obstacle);
        Assert.False(new ConvexPolygon(ford.Points).Contains(me.X.Raw, me.Z.Raw));
    }

    // --- Lieux d'essai ------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Lieux_d_essai_orage_crue_incendie()
    {
        foreach (string id in new[] { EssaiSave.StormPlace, EssaiSave.FloodPlace, EssaiSave.FirePlace, EssaiSave.RarePrefix + "fils_orage" })
        {
            Assert.Contains(EssaiSave.Places, p => p.Id == id);
            Assert.Contains(id, EssaiSave.Usage, StringComparison.Ordinal);
        }
        Assert.True(EssaiSave.IsDynamic(EssaiSave.StormPlace));
        Assert.False(EssaiSave.IsDynamic(EssaiSave.FloodPlace) || EssaiSave.IsDynamic(EssaiSave.FirePlace));
        // Le puits du lieu « incendie » est le premier puits du champ.
        GroundVector well = FireEvent.Fire!.Wells[0];
        Assert.Equal((EssaiSave.FarmWellX, EssaiSave.FarmWellZ), (well.X.ToDouble(), well.Z.ToDouble()));
        EssaiSaveResult fire = EssaiSave.Build(DataDirectory, ScenariosDirectory, EssaiSave.FirePlace);
        Assert.Contains(fire.Summary, l => l.StartsWith("Incendie : le blé brûle", StringComparison.Ordinal));
        EssaiSaveResult flood = EssaiSave.Build(DataDirectory, ScenariosDirectory, EssaiSave.FloodPlace);
        Assert.Contains(flood.Summary, l => l.StartsWith("Crue : gués de la vallée EN CRUE", StringComparison.Ordinal));
        Assert.Equal("gue_de_la_vallee", flood.Save.Resume!.SafePoint);
    }
}
