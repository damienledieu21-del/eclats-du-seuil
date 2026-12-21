using System.Text.Json.Nodes;
using EdS.Data.Collections;
using EdS.Data.Dungeons;
using EdS.Data.Items;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Validation;
using EdS.Data.Zones;
using EdS.Domain.Combat;
using EdS.Domain.Time;
using EdS.Runtime;
using EdS.World;
using static EdS.Data.Tests.GrandeCarteLieux;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.24.4 (donjons héroïques ; décisions de Damien du 19 décembre 2026 : « Héroïque et Érance, deux modes séparés, non cumulables ; une règle
/// propre au donjon plus une règle de la semaine, un chrono et des apparences ; l'Érance ne change pas ») : le catalogue des donjons en
/// version 2 (la 1 encore lue), la sauvegarde v45 (<c>character.heroic</c>), les règles pures (règle de la semaine, paliers, force), la course
/// dans une session (pierre, chrono, règles, fin, défaite, abandon, refus atomiques) et dans l'aventure (touche d'action, session rouverte,
/// ligne du haut), les apparences et l'affichage.
/// </summary>
[Trait("Category", "World")]
public sealed class V3244HeroiqueTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v3244_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private static DungeonBook Book => V321DonjonsTests.Book;

    private static string Shipped => File.ReadAllText(DungeonJsonReader.PathIn(DataDirectory));

    private static DungeonLoadResult ReadRoot(Action<JsonObject> mutate)
    {
        JsonObject root = JsonNode.Parse(Shipped)!.AsObject();
        mutate(root);
        return DungeonJsonReader.Read(root.ToJsonString(), V321DonjonsTests.Linked, ItemsCatalog, Texts, ScenariosDirectory, ShippedData, V321DonjonsTests.Exploration);
    }

    private const string SacristainVaincu = "zone.crypte_chapelle/boss/sacristain";

    // --- Catalogue (version 2) --------------------------------------------------------------------------------------------------

    [Fact]
    public void Donnees_livrees_valides_sept_donjons_heroiques_cinq_regles()
    {
        Assert.Equal((2, 2, 2), (DungeonValidator.CurrentSchemaVersion, DungeonValidator.HeroicSince, Book.SchemaVersion));
        Assert.Equal("0.2.0-provisoire", Book.ContentVersion);
        HeroicRules rules = Book.Heroic!;
        Assert.Equal(160, rules.Percent);   // proposition du plan (« proposé 160 % »)
        Assert.Equal(new[] { "sans_soins", "enrages", "pieges_reveilles", "noir_complet", "un_seul_compagnon" }, rules.Rules.Select(r => r.Id));
        Assert.Equal(Enum.GetValues<HeroicRuleKind>(), rules.Rules.Select(r => r.Kind));
        Assert.Equal((125, 20, 50), (rules.RuleOf("enrages")!.DamagePercent, rules.RuleOf("pieges_reveilles")!.RearmSeconds, rules.RuleOf("noir_complet")!.NoticePercent));
        Assert.Equal(rules.Rules.Select(r => r.Id), rules.Week);
        Assert.All(Book.Dungeons, d =>
        {
            DungeonHeroic h = Assert.IsType<DungeonHeroic>(d.Heroic);
            Assert.NotNull(rules.RuleOf(h.Rule));
            Assert.True(h.TierSeconds[0] > h.TierSeconds[1] && h.TierSeconds[1] > h.TierSeconds[2], d.Id);
        });
        // Chaque règle est la règle propre d'au moins un donjon.
        Assert.All(rules.Rules, r => Assert.Contains(Book.Dungeons, d => d.Heroic!.Rule == r.Id));
        Assert.True(MiniJsonSchema.Load(Path.Combine(AppContext.BaseDirectory, "data", "schemas", "dungeons.schema.json")).IsValid(System.Text.Json.JsonDocument.Parse(Shipped).RootElement));
    }

    [Fact]
    public void Version_1_encore_lue_sans_heroique_et_heroique_refuse_en_version_1()
    {
        DungeonLoadResult v1 = ReadRoot(r =>
        {
            r["schemaVersion"] = 1;
            r["data"]!.AsObject().Remove("heroic");
            foreach (JsonNode? d in r["data"]!["dungeons"]!.AsArray()) d!.AsObject().Remove("heroic");
        });
        Assert.True(v1.IsValid, v1.Report.ToString());
        Assert.Equal((1, (HeroicRules?)null), (v1.Book!.SchemaVersion, v1.Book.Heroic));
        Assert.All(v1.Book.Dungeons, d => Assert.Null(d.Heroic));
        DungeonLoadResult mixed = ReadRoot(r => r["schemaVersion"] = 1);
        Assert.False(mixed.IsValid);
        Assert.Contains(mixed.Report.Errors, e => e.Path == "$.data.heroic" && e.Code == ValidationCode.UnknownField);
        Assert.Contains(mixed.Report.Errors, e => e.Path == "$.data.dungeons[0].heroic" && e.Code == ValidationCode.UnknownField);
        Assert.False(ReadRoot(r => r["schemaVersion"] = 3).IsValid);
    }

    [Fact]
    public void Refus_du_catalogue_au_chemin_precis()
    {
        void Refused(Action<JsonObject> mutate, string path, ValidationCode code)
        {
            DungeonLoadResult r = ReadRoot(root => mutate(root["data"]!.AsObject()));
            Assert.False(r.IsValid, path);
            Assert.Contains(r.Report.Errors, e => e.Path == path && e.Code == code);
        }
        Refused(d => d["heroic"]!["percent"] = 100, "$.data.heroic.percent", ValidationCode.OutOfRange);
        Refused(d => d["heroic"]!["rules"]![0]!["kind"] = "sansPotion", "$.data.heroic.rules[0].kind", ValidationCode.InvalidValue);
        Refused(d => d["heroic"]!["rules"]![0]!["damagePercent"] = 150, "$.data.heroic.rules[0].damagePercent", ValidationCode.InvalidValue);
        Refused(d => d["heroic"]!["rules"]![1]!.AsObject().Remove("damagePercent"), "$.data.heroic.rules[1].damagePercent", ValidationCode.MissingField);
        Refused(d => d["heroic"]!["rules"]![1]!["damagePercent"] = 400, "$.data.heroic.rules[1].damagePercent", ValidationCode.OutOfRange);
        Refused(d => d["heroic"]!["rules"]![2]!["rearmSeconds"] = 1, "$.data.heroic.rules[2].rearmSeconds", ValidationCode.OutOfRange);
        Refused(d => d["heroic"]!["rules"]![3]!["noticePercent"] = 100, "$.data.heroic.rules[3].noticePercent", ValidationCode.OutOfRange);
        Refused(d => d["heroic"]!["rules"]![4]!["id"] = "sans_soins", "$.data.heroic.rules[4].id", ValidationCode.DuplicateId);
        Refused(d => d["heroic"]!["rules"]![0]!["name"] = "text.v3244.absent", "$.data.heroic.rules[0].name", ValidationCode.UnknownReference);
        Refused(d => d["heroic"]!["week"] = new JsonArray("sans_soins"), "$.data.heroic.week", ValidationCode.OutOfRange);
        Refused(d => d["heroic"]!["week"]![1] = "sans_soins", "$.data.heroic.week[1]", ValidationCode.DuplicateId);
        Refused(d => d["heroic"]!["week"]![1] = "vent_glace", "$.data.heroic.week[1]", ValidationCode.UnknownReference);
        Refused(d => d["dungeons"]![3]!["heroic"]!["rule"] = "vent_glace", "$.data.dungeons[3].heroic.rule", ValidationCode.UnknownReference);
        Refused(d => d["dungeons"]![3]!["heroic"]!["tiers"]!["gold"] = 420, "$.data.dungeons[3].heroic.tiers.gold", ValidationCode.InvalidValue);
        Refused(d => d["dungeons"]![3]!["heroic"]!["tiers"]!["bronze"] = 10, "$.data.dungeons[3].heroic.tiers.bronze", ValidationCode.OutOfRange);
        Refused(d => d["dungeons"]![3]!["heroic"]!["tiers"]!.AsObject().Remove("silver"), "$.data.dungeons[3].heroic.tiers.silver", ValidationCode.MissingField);
        // La pierre : à 5 m au moins du sceau (3,5 ; 2,5), dégagée, hors du danger des pièges de sa zone.
        Refused(d => d["dungeons"]![3]!["heroic"]!["stone"] = new JsonArray(1.5, 3.5), "$.data.dungeons[3].heroic.stone", ValidationCode.InvalidValue);
        Refused(d => d["dungeons"]![3]!["heroic"]!["stone"] = new JsonArray(-40, 2), "$.data.dungeons[3].heroic.stone", ValidationCode.InvalidValue);
        DungeonTrap dalles = Book.TrapOf("dalles_des_humbles")!;
        Refused(d => d["dungeons"]![3]!["heroic"]!["stone"] = new JsonArray(P(dalles.Disarm.Position).X, P(dalles.Disarm.Position).Z),
            "$.data.dungeons[3].heroic.stone", ValidationCode.InvalidValue);
        // Un donjon héroïque sans les règles communes.
        Refused(d => d.Remove("heroic"), "$.data.dungeons[0].heroic", ValidationCode.InvalidValue);
    }

    [Fact]
    public void Apparences_une_piece_par_chef_les_paliers_pour_le_reste_l_or_un_titre()
    {
        CollectionsBook collections = V317CollectionsTests.Catalog;
        foreach (Dungeon d in Book.Dungeons)
        {
            List<string> chiefs = d.Zones.SelectMany(z => V321DonjonsTests.Linked.First(l => l.Id == z).Chiefs.Select(c => c.Id)).ToList();
            var looks = Heroic.Pieces.Select(p => Heroic.LookOf(d.Id, p)).ToList();
            Assert.All(looks, l => Assert.NotNull(collections.Look(l)));
            // Chaque pièce est la récompense d'un seul haut fait, dont le fait est celui d'un chef du donjon tombé en Héroïque, ou d'un palier.
            var given = new List<string>();
            foreach (string look in looks)
            {
                Exploit e = Assert.Single(collections.Exploits, x => x.Reward?.Look == look);
                string fact = Assert.Single(e.When.Facts);
                given.Add(fact);
                Assert.True(chiefs.Any(c => d.HeroicChiefFact(c) == fact) || fact == d.HeroicTierFact(HeroicTier.Bronze) || fact == d.HeroicTierFact(HeroicTier.Silver), fact);
            }
            // Une pièce par chef, dans l'ordre des chefs ; les paliers donnent le reste.
            Assert.Equal(chiefs.Take(3).Select(d.HeroicChiefFact), given.Take(Math.Min(3, chiefs.Count)));
            Exploit gold = Assert.Single(collections.Exploits, x => x.When.Facts.SequenceEqual(new[] { d.HeroicTierFact(HeroicTier.Gold) }));
            Assert.NotNull(collections.Title(gold.Reward!.Title!));
            Assert.Null(gold.Reward.Look);
        }
        Assert.Contains(collections.Exploits, e => e.When.Facts.Count == 7 && e.When.Facts.All(f => f.EndsWith(".vaincu", StringComparison.Ordinal) && f.StartsWith("fact.heroique.", StringComparison.Ordinal)));
    }

    // --- Règles pures ------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Regle_de_la_semaine_reelle_deterministe_jamais_la_regle_propre_et_chaque_regle_tiree()
    {
        // Décision de Damien du 20 décembre 2026 : la semaine réelle, du lundi au dimanche (heure de Paris).
        HeroicRules rules = Book.Heroic!;
        var drawn = new HashSet<string>(StringComparer.Ordinal);
        var monday = new CivilDate(2026, 1, 5);
        Assert.Equal(0, monday.DayOfWeek);
        for (int week = 0; week < 120; week++)
        {
            CivilDate start = monday.AddDays(7 * week);
            string key = Heroic.WeekKey(start, 0);
            Assert.Equal("heroic/week/" + start, key);
            for (int day = 1; day < 7; day++) Assert.Equal(key, Heroic.WeekKey(start.AddDays(day), 999));   // toute la semaine : la même clé
            Assert.NotEqual(key, Heroic.WeekKey(start.AddDays(7), 0));   // le lundi suivant : une autre
            foreach (Dungeon d in Book.Dungeons)
            {
                string rule = Heroic.WeekRule(rules, key, d.Heroic!.Rule);
                Assert.NotEqual(d.Heroic.Rule, rule);
                Assert.Equal(rule, Heroic.WeekRule(rules, Heroic.WeekKey(start.AddDays(6), 0), d.Heroic.Rule));   // même semaine, même règle
                drawn.Add(rule);
                Assert.Equal(new[] { d.Heroic.Rule, rule }, Heroic.RulesOf(rules, d.Heroic.Rule, rule).Select(r => r.Id));
            }
        }
        Assert.Equal(rules.Week.OrderBy(r => r, StringComparer.Ordinal), drawn.OrderBy(r => r, StringComparer.Ordinal));
        // Sans date fournie par l'hôte : la semaine du monde sert de repli, sous une autre clé (jamais confondue avec une semaine réelle).
        Assert.Equal(("heroic/world-week/3", "heroic/world-week/3"), (Heroic.WeekKey(null, 21), Heroic.WeekKey(null, 27)));
        Assert.True(Heroic.WeekStamp(null, 0) < 0 && Heroic.WeekStamp(monday, 0) == monday.DayNumber && Heroic.WeekStamp(monday.AddDays(6), 0) == monday.DayNumber);
        Assert.Equal((0L, 0L, 1L, 14L), (Heroic.WeekOf(0), Heroic.WeekOf(6), Heroic.WeekOf(7), Heroic.WeekOf(100)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Heroic.WeekOf(-1));
    }

    [Fact]
    public void Paliers_de_temps_et_force_de_la_course()
    {
        DungeonHeroic h = Book.DungeonOf("chapelle")!.Heroic!;
        Assert.Equal(new[] { 600, 420, 300 }, h.TierSeconds);
        Assert.Equal(HeroicTier.Gold, h.TierOf(300_000));
        Assert.Equal(HeroicTier.Silver, h.TierOf(300_001));
        Assert.Equal(HeroicTier.Silver, h.TierOf(420_000));
        Assert.Equal(HeroicTier.Bronze, h.TierOf(600_000));
        Assert.Equal(HeroicTier.None, h.TierOf(600_001));
        Assert.Throws<ArgumentOutOfRangeException>(() => h.TierOf(-1));
        HeroicRules rules = Book.Heroic!;
        Assert.Equal((160L, 160L), Heroic.Percents(rules, Heroic.RulesOf(rules, "sans_soins", "noir_complet")));
        Assert.Equal((160L, 200L), Heroic.Percents(rules, Heroic.RulesOf(rules, "un_seul_compagnon", "enrages")));   // 160 × 125 %
        // La force va à la zone comme l'Érance : PV à 160 %, dégâts à 200 % (« Ennemis enragés »), arrondis vers le bas.
        ZoneDefinition zone = V321DonjonsMondeTests.Load("zone.crypte_chapelle");
        ZoneDefinition strong = zone.Awakened(160, 200);
        AssailantSetup before = zone.Bosses.First(b => b.Id == "sacristain").Forms[0], after = strong.Bosses.First(b => b.Id == "sacristain").Forms[0];
        Assert.Equal(before.Health * 160 / 100, after.Health);
        Assert.Equal(before.Attacks[0].RawDamage * 200 / 100, after.Attacks[0].RawDamage);
        Assert.Same(zone, zone.Awakened(100, 100));
        Assert.Equal(zone.Awakened(175).Bosses[0].Forms[0].Health, zone.Awakened(175, 175).Bosses[0].Forms[0].Health);
    }

    // --- Sauvegarde v45 -----------------------------------------------------------------------------------------------------------

    private static string Save(SavedCharacter hero) => SaveJsonReader.Write(new WorldSave("zone.crypte_chapelle", 0, 0, new[] { PlayerCharacters.PlacesKey }, hero));

    [Fact]
    public void Sauvegarde_v45_ecrite_relue_et_v44_lue_sans_heroique()
    {
        Assert.Equal((48, 45), (SaveValidator.CurrentSchemaVersion, SaveValidator.HeroicSince));
        SavedCharacter hero = V321DonjonsMondeTests.HeroAt(7);
        string none = Save(hero);
        Assert.DoesNotContain("\"heroic\"", none, StringComparison.Ordinal);   // rien : le champ est absent
        var heroic = new SavedHeroic(new[] { new SavedHeroicRecord("mine", 18_000, 2), new SavedHeroicRecord("chapelle", 5_400, 1) },
            new SavedHeroicRun("egouts", "noir_complet", 1_234), new[] { "look.heroique.mine.cape", "look.heroique.chapelle.arme" });
        string text = Save(hero.WithHeroic(heroic));
        Assert.Contains("\"heroic\": {\"records\": {\"chapelle\": {\"best\": 5400, \"wins\": 1}, \"mine\": {\"best\": 18000, \"wins\": 2}}, "
            + "\"run\": {\"dungeon\": \"egouts\", \"rule\": \"noir_complet\", \"ticks\": 1234}, \"worn\": [\"look.heroique.chapelle.arme\", \"look.heroique.mine.cape\"]}",
            text, StringComparison.Ordinal);
        SaveLoadResult back = SaveJsonReader.Read(text);
        Assert.True(back.IsValid, back.Report.ToString());
        SavedHeroic read = back.Save!.Character!.Heroic;
        Assert.Equal((5_400L, 1, 1_234L, "noir_complet"), (read.RecordOf("chapelle")!.Best, read.RecordOf("chapelle")!.Wins, read.Run!.Ticks, read.Run.Rule));
        Assert.Equal(text, SaveJsonReader.Write(back.Save));   // relue, réécrite à l'identique
        Assert.True(MiniJsonSchema.Load(Path.Combine(AppContext.BaseDirectory, "data", "schemas", "save.schema.json")).IsValid(System.Text.Json.JsonDocument.Parse(text).RootElement));
        // Une v44 (sans Héroïque) est lue telle quelle ; avant 45, « heroic » est un champ inconnu.
        SaveLoadResult v44 = SaveJsonReader.Read(none.Replace(SaveVersion.Current, "\"schemaVersion\": 44"));
        Assert.True(v44.IsValid, v44.Report.ToString());
        Assert.True(v44.Save!.Character!.Heroic.IsEmpty);
        SaveLoadResult refused = SaveJsonReader.Read(text.Replace(SaveVersion.Current, "\"schemaVersion\": 44"));
        Assert.Contains(refused.Report.Errors, e => e.Path == "$.data.character.heroic" && e.Code == ValidationCode.UnknownField);
    }

    [Theory]
    [InlineData("{}", "$.data.character.heroic", ValidationCode.InvalidValue)]
    [InlineData("{\"records\": {\"mine\": {\"best\": 0, \"wins\": 1}}}", "$.data.character.heroic.records.mine", ValidationCode.InvalidValue)]
    [InlineData("{\"records\": {\"mine\": {\"best\": 10}}}", "$.data.character.heroic.records.mine.wins", ValidationCode.MissingField)]
    [InlineData("{\"records\": {\"Mine\": {\"best\": 10, \"wins\": 1}}}", "$.data.character.heroic.records.Mine", ValidationCode.InvalidValue)]
    [InlineData("{\"run\": {\"dungeon\": \"mine\", \"ticks\": 3}}", "$.data.character.heroic.run.rule", ValidationCode.MissingField)]
    [InlineData("{\"run\": {\"dungeon\": \"mine\", \"rule\": \"noir\", \"ticks\": -1}}", "$.data.character.heroic.run", ValidationCode.InvalidValue)]
    [InlineData("{\"run\": {\"dungeon\": \"mine\", \"rule\": \"noir\", \"ticks\": 1, \"chrono\": 2}}", "$.data.character.heroic.run.chrono", ValidationCode.UnknownField)]
    [InlineData("{\"worn\": [\"cape.rouge\"]}", "$.data.character.heroic", ValidationCode.InvalidValue)]
    [InlineData("{\"worn\": [\"look.a\", \"look.a\"]}", "$.data.character.heroic", ValidationCode.InvalidValue)]
    [InlineData("{\"worn\": [\"look.a\", \"look.b\", \"look.c\", \"look.d\"]}", "$.data.character.heroic.worn", ValidationCode.LimitExceeded)]
    public void Sauvegarde_v45_refusee_au_chemin_precis(string heroic, string path, ValidationCode code)
    {
        string text = Save(V321DonjonsMondeTests.HeroAt(7));
        string broken = text.Replace("      \"crafts\":", "      \"heroic\": " + heroic + ",\n      \"crafts\":");
        Assert.NotEqual(text, broken);
        SaveLoadResult r = SaveJsonReader.Read(broken);
        Assert.False(r.IsValid);
        Assert.Contains(r.Report.Errors, e => e.Path == path && e.Code == code);
    }

    [Fact]
    public void Etat_de_l_heroique_records_meilleur_temps_et_apparences_par_piece()
    {
        SavedHeroic h = SavedHeroic.Empty.WithRun(new SavedHeroicRun("mine", "enrages", 0));
        h = h.WithFinished("mine", 9_000);
        Assert.Null(h.Run);
        Assert.Equal((9_000L, 1), (h.RecordOf("mine")!.Best, h.RecordOf("mine")!.Wins));
        h = h.WithFinished("mine", 12_000);   // plus lent : le record reste
        Assert.Equal((9_000L, 2), (h.RecordOf("mine")!.Best, h.RecordOf("mine")!.Wins));
        h = h.WithFinished("mine", 7_000);
        Assert.Equal((7_000L, 3), (h.RecordOf("mine")!.Best, h.RecordOf("mine")!.Wins));
        Assert.Throws<ArgumentException>(() => new SavedHeroicRun("Mine", "enrages", 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SavedHeroicRun("mine", "enrages", SavedHeroic.MaxTicks + 1));
        Assert.Equal(SavedHeroic.MaxTicks, new SavedHeroicRun("mine", "enrages", 0).WithTicks(long.MaxValue).Ticks);
        Assert.Equal(("arme", "cape", (string?)null, (string?)null, "mine"),
            (Heroic.PieceOf("look.heroique.mine.arme"), Heroic.PieceOf("look.heroique.mine.cape"), Heroic.PieceOf("look.v317.cape_du_naturaliste"),
             Heroic.PieceOf("look.heroique.mine.casque"), Heroic.DungeonOfLook("look.heroique.mine.arme")));
    }

    // --- Dans une session du monde ------------------------------------------------------------------------------------------------

    /// <summary>La zone sans ses créatures (copie des scénarios), pour essayer la course sans combat ; sans ses chefs non plus si <paramref name="noChiefs"/>.</summary>
    private ZoneDefinition Bare(string id, bool noChiefs = false)
    {
        string dir = Path.Combine(_folder, "nu_" + id + (noChiefs ? "_sans_chef" : ""));
        Directory.CreateDirectory(Path.Combine(dir, "zones"));
        foreach (string f in Directory.GetFiles(Path.Combine(ScenariosDirectory, "zones"))) File.Copy(f, Path.Combine(dir, "zones", Path.GetFileName(f)), true);
        string path = Path.Combine(dir, "zones", id.Substring("zone.".Length) + ".json");
        JsonObject s = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        s["data"]!["combatants"] = new JsonArray();
        File.WriteAllText(path, s.ToJsonString());
        JsonObject root = JsonNode.Parse(File.ReadAllText(ZoneJsonReader.PathIn(DataDirectory, id)))!.AsObject();
        root["data"]!["populations"] = new JsonArray();
        if (noChiefs) root["data"]!.AsObject().Remove("chiefs");
        ZoneLoadResult r = ZoneJsonReader.Read(root.ToJsonString(), dir, ShippedData, ItemsCatalog);
        Assert.True(r.IsValid, id + " : " + r.Report);
        return r.Zone!;
    }

    private static Dungeon Chapelle => Book.DungeonOf("chapelle")!;

    /// <summary>
    /// Une session de <paramref name="zone"/>, renforcée comme l'aventure la donne d'après le personnage ; <paramref name="shared"/> : les
    /// pièges désarmés et leur tick, partagés comme par l'aventure.
    /// </summary>
    private static WorldSession Open(ZoneDefinition zone, SavedCharacter hero, IEnumerable<string>? consumed = null, long worldTick = 0,
        (ISet<string> Disarmed, IDictionary<string, long> At)? shared = null)
    {
        (long health, long damage) = AdventureSession.DungeonPercents(Book, zone.Id, hero);
        var w = new WorldSession(new WorldSave(zone.Id, worldTick, 0, new[] { PlayerCharacters.PlacesKey }.Concat(consumed ?? Array.Empty<string>()), hero),
            DungeonValidator.Trapped(health > 100 || damage > 100 ? zone.Awakened(health, damage) : zone, Book), ShippedData, Progression, ItemsCatalog);
        w.UseDungeons(Book, shared?.Disarmed, AdventureSession.ErancePercent(Book, zone.Id, hero), shared?.At);
        w.Step();
        return w;
    }

    private (WorldSession World, ZoneDefinition Zone) AtStone(SavedCharacter? hero = null, IEnumerable<string>? consumed = null, long worldTick = 0)
    {
        ZoneDefinition zone = Bare("zone.crypte_chapelle");
        WorldSession w = Open(zone, hero ?? V321DonjonsMondeTests.HeroAt(7), consumed, worldTick);
        V321DonjonsMondeTests.Walk(w, zone, P(Chapelle.Heroic!.Stone));
        return (w, zone);
    }

    private static SavedCharacter Running(string rule, SavedCharacter? hero = null) =>
        (hero ?? V321DonjonsMondeTests.HeroAt(7)).WithHeroic(SavedHeroic.Empty.WithRun(new SavedHeroicRun("chapelle", rule, 0)));

    [Fact]
    public void Pierre_dort_tant_que_le_dernier_chef_n_a_jamais_ete_vaincu_et_refus_sans_rien_changer()
    {
        WorldSession far = Open(Bare("zone.crypte_chapelle"), V321DonjonsMondeTests.HeroAt(7), new[] { SacristainVaincu });
        Assert.Equal(DungeonRefusal.OutOfReach, far.StartHeroic());
        Assert.Equal(DungeonRefusal.OutOfReach, far.AbandonHeroic());
        Assert.True(far.Character.Heroic.IsEmpty);
        (WorldSession w, _) = AtStone();
        Assert.Same(Chapelle, w.HeroicStoneInReach);
        Assert.Null(w.SealInReach);   // la pierre et le sceau : deux touches d'action à des places distinctes
        Assert.Equal(DungeonRefusal.ChiefStanding, w.StartHeroic());
        Assert.Equal(DungeonRefusal.AlreadyAwake, w.AbandonHeroic());   // rien à abandonner
        Assert.True(w.Character.Heroic.IsEmpty);
    }

    [Fact]
    public void Course_lancee_regle_de_la_semaine_chrono_en_ticks_sauvegarde_v45()
    {
        long day = 23;   // semaine 3
        long worldTick = new WorldClock(50).TicksPerDay * day;
        (WorldSession w, ZoneDefinition zone) = AtStone(null, new[] { SacristainVaincu }, worldTick);
        string week = Heroic.WeekRule(Book.Heroic!, "heroic/world-week/3", "un_seul_compagnon");   // sans date fournie : la semaine du monde
        Assert.Equal(week, w.HeroicWeekRule(Chapelle));
        Assert.Equal(DungeonRefusal.None, w.CanStartHeroic());
        Assert.Equal(DungeonRefusal.None, w.StartHeroic());
        Assert.Contains(V321DonjonsMondeTests.Tick(w), n => n.Kind == DungeonNoticeKind.HeroicStarted && n.Id == "chapelle");
        SavedHeroicRun run = w.HeroicRun!;
        Assert.Equal(("chapelle", week), (run.Dungeon, run.Rule));
        Assert.True(w.HeroicHere);
        Assert.Equal(new[] { "un_seul_compagnon", week }, w.HeroicRulesHere.Select(r => r.Id));
        Assert.Equal(DungeonRefusal.AlreadyAwake, w.StartHeroic());
        // Le chrono : un tick du monde par tick joué (le tick de l'annonce compte déjà).
        long t0 = w.HeroicTicks;
        Assert.Equal(1, t0);
        for (int i = 0; i < 40; i++) V321DonjonsMondeTests.Tick(w);
        Assert.Equal(t0 + 40, w.HeroicTicks);
        Assert.Equal((t0 + 40) * 50, w.HeroicMs);
        // Sauvegardé à chaque écriture (sans changer la session), relu, la force de la zone donnée par la course.
        WorldSave save = w.Save();
        Assert.Equal(t0 + 40, save.Character!.Heroic.Run!.Ticks);
        Assert.Equal(0, w.Character.Heroic.Run!.Ticks);   // la session garde son compte à part
        string text = SaveJsonReader.Write(save);
        Assert.Contains("\"run\": {\"dungeon\": \"chapelle\", \"rule\": \"" + week + "\", \"ticks\": " + (t0 + 40) + "}", text, StringComparison.Ordinal);
        Assert.True(SaveJsonReader.Read(text).IsValid);
        long damage = week == "enrages" ? 200 : 160;
        Assert.Equal((160L, damage), AdventureSession.DungeonPercents(Book, "zone.crypte_chapelle", save.Character));
        Assert.Equal((100L, 100L), AdventureSession.DungeonPercents(Book, "zone.crypte_abbaye", save.Character));   // un autre donjon : rien
        // Rouverte depuis la sauvegarde : le chrono repart de là.
        WorldSession again = Open(zone, save.Character, new[] { SacristainVaincu }, worldTick);
        Assert.Equal(t0 + 40 + 1, again.HeroicTicks);
        // Les deux modes ne se cumulent pas : l'Érance refuse au sceau pendant la course.
        V321DonjonsMondeTests.Walk(w, zone, P(Chapelle.Seal));
        Assert.Equal(DungeonRefusal.OtherMode, w.Awaken());
        Assert.True(w.Character.Erance.IsEmpty);
    }

    [Fact]
    public void Erance_eveillee_refuse_l_heroique_et_l_erance_ne_change_pas()
    {
        ZoneDefinition zone = Bare("zone.crypte_chapelle");
        WorldSession w = Open(zone, V321DonjonsMondeTests.HeroAt(7), new[] { SacristainVaincu });
        V321DonjonsMondeTests.Walk(w, zone, P(Chapelle.Seal));
        Assert.Equal(DungeonRefusal.None, w.Awaken());
        V321DonjonsMondeTests.Walk(w, zone, P(Chapelle.Heroic!.Stone));
        SavedCharacter before = w.Character;
        Assert.Equal(DungeonRefusal.OtherMode, w.StartHeroic());
        Assert.Same(before, w.Character);
        Assert.Equal((140L, 140L), AdventureSession.DungeonPercents(Book, zone.Id, w.Character));   // l'Érance, telle quelle
    }

    [Fact]
    public void Dernier_chef_vaincu_course_finie_record_paliers_et_pieces_sans_or_ni_experience()
    {
        (WorldSession w, ZoneDefinition zone) = AtStone(null, new[] { SacristainVaincu });
        Assert.Equal(DungeonRefusal.None, w.StartHeroic());
        for (int i = 0; i < 20; i++) V321DonjonsMondeTests.Tick(w);
        long money = w.Character.Money, xp = w.Character.Xp, ticks = w.HeroicTicks;
        w.ChiefDown("sacristain");
        var notices = V321DonjonsMondeTests.Tick(w).ToList();
        DungeonNotice won = Assert.Single(notices, n => n.Kind == DungeonNoticeKind.HeroicWon);
        Assert.Equal(("chapelle", (int)HeroicTier.Gold, ticks + 1, true), (won.Id, won.Rank, won.Ticks, won.Record));
        Assert.Contains(notices, n => n.Kind == DungeonNoticeKind.HeroicChief);
        Assert.Null(w.HeroicRun);
        Assert.Equal((ticks + 1, 1), (w.Character.Heroic.RecordOf("chapelle")!.Best, w.Character.Heroic.RecordOf("chapelle")!.Wins));
        Assert.Equal((money, xp), (w.Character.Money, w.Character.Xp));   // jamais de puissance : ni or, ni expérience
        IReadOnlyList<string> facts = w.Save().Character!.Story.Facts.ToList();
        Assert.All(new[] { Chapelle.HeroicFact, Chapelle.HeroicChiefFact("sacristain"), Chapelle.HeroicTierFact(HeroicTier.Bronze),
            Chapelle.HeroicTierFact(HeroicTier.Silver), Chapelle.HeroicTierFact(HeroicTier.Gold) }, f => Assert.Contains(f, facts));
        // Un chef de plus, sans course : rien.
        w.ChiefDown("sacristain");
        Assert.DoesNotContain(V321DonjonsMondeTests.Tick(w), n => n.Kind == DungeonNoticeKind.HeroicWon);
        // Une seconde course plus lente : le record reste, une course de plus.
        V321DonjonsMondeTests.Walk(w, zone, P(Chapelle.Heroic!.Stone));
        Assert.Equal(DungeonRefusal.None, w.StartHeroic());
        for (int i = 0; i < 60; i++) V321DonjonsMondeTests.Tick(w);
        w.ChiefDown("sacristain");
        won = Assert.Single(V321DonjonsMondeTests.Tick(w), n => n.Kind == DungeonNoticeKind.HeroicWon);
        Assert.False(won.Record);
        Assert.Equal((ticks + 1, 2), (w.Character.Heroic.RecordOf("chapelle")!.Best, w.Character.Heroic.RecordOf("chapelle")!.Wins));
    }

    [Fact]
    public void Course_trop_lente_hors_des_paliers_sans_fait_de_palier()
    {
        // 601 s courues (au-delà du bronze à 600 s) : course finie, record posé, aucun fait de palier.
        SavedCharacter hero = V321DonjonsMondeTests.HeroAt(7).WithHeroic(SavedHeroic.Empty.WithRun(new SavedHeroicRun("chapelle", "sans_soins", 601 * 20)));
        WorldSession w = Open(Bare("zone.crypte_chapelle"), hero, new[] { SacristainVaincu });
        w.ChiefDown("sacristain");
        DungeonNotice won = Assert.Single(V321DonjonsMondeTests.Tick(w), n => n.Kind == DungeonNoticeKind.HeroicWon);
        Assert.Equal((int)HeroicTier.None, won.Rank);
        IReadOnlyList<string> facts = w.Save().Character!.Story.Facts.ToList();
        Assert.Contains(Chapelle.HeroicFact, facts);
        Assert.DoesNotContain(Chapelle.HeroicTierFact(HeroicTier.Bronze), facts);
    }

    [Fact]
    public void Sans_place_aux_records_la_course_finit_sans_record()
    {
        // Relecture indépendante de la PR #407 : seize records d'autres donjons (le plein) : la course finit, aucun record n'est annoncé ni gardé.
        var full = new SavedHeroic(Enumerable.Range(0, SavedHeroic.MaxRecords).Select(i => new SavedHeroicRecord("ancien_" + i, 100, 1)),
            new SavedHeroicRun("chapelle", "sans_soins", 50), Array.Empty<string>());
        WorldSession w = Open(Bare("zone.crypte_chapelle"), V321DonjonsMondeTests.HeroAt(7).WithHeroic(full), new[] { SacristainVaincu });
        w.ChiefDown("sacristain");
        DungeonNotice won = Assert.Single(V321DonjonsMondeTests.Tick(w), n => n.Kind == DungeonNoticeKind.HeroicWon);
        Assert.False(won.Record);
        Assert.Null(w.HeroicRun);
        Assert.Null(w.Character.Heroic.RecordOf("chapelle"));
        Assert.Equal(SavedHeroic.MaxRecords, w.Character.Heroic.Records.Count);
    }

    [Fact]
    public void Defaite_arrete_la_course_et_abandon_a_la_pierre()
    {
        (WorldSession w, _) = AtStone(null, new[] { SacristainVaincu });
        Assert.Equal(DungeonRefusal.None, w.StartHeroic());
        for (int i = 0; i < 5; i++) V321DonjonsMondeTests.Tick(w);
        long ticks = w.HeroicTicks;
        w.StepHeroic(defeated: true);
        Assert.Null(w.HeroicRun);
        Assert.Equal(0, w.HeroicTicks);
        DungeonNotice lost = Assert.Single(V321DonjonsMondeTests.Tick(w), n => n.Kind == DungeonNoticeKind.HeroicLost);
        Assert.Equal(("chapelle", ticks), (lost.Id, lost.Ticks));
        Assert.Null(w.Character.Heroic.RecordOf("chapelle"));   // rien de gardé
        // Abandon à la pierre : rien de gardé non plus ; un second abandon n'a rien à faire.
        Assert.Equal(DungeonRefusal.None, w.StartHeroic());
        Assert.Equal(DungeonRefusal.None, w.AbandonHeroic());
        Assert.Null(w.HeroicRun);
        Assert.Contains(V321DonjonsMondeTests.Tick(w), n => n.Kind == DungeonNoticeKind.HeroicAbandoned);
        Assert.Equal(DungeonRefusal.AlreadyAwake, w.AbandonHeroic());
        Assert.True(w.Character.Heroic.IsEmpty);
    }

    [Fact]
    public void Regle_de_la_semaine_reelle_change_le_lundi_d_apres_la_date_fournie()
    {
        (WorldSession w, _) = AtStone(null, new[] { SacristainVaincu });
        HeroicRules rules = Book.Heroic!;
        // Dimanche 20 décembre 2026, 22 h à Paris (21 h UTC), puis lundi 21 décembre, 0 h 30 à Paris (23 h 30 UTC la veille).
        long sunday = new CivilDate(2026, 12, 20).DayNumber * 86_400 + 21 * 3600, monday = new CivilDate(2026, 12, 20).DayNumber * 86_400 + 23 * 3600 + 1800;
        w.SetCivilTime(sunday);
        Assert.Equal(Heroic.WeekRule(rules, "heroic/week/2026-12-14", "un_seul_compagnon"), w.HeroicWeekRule(Chapelle));
        w.SetCivilTime(monday);
        Assert.Equal(new CivilDate(2026, 12, 21), w.CivilDay);
        Assert.Equal(Heroic.WeekRule(rules, "heroic/week/2026-12-21", "un_seul_compagnon"), w.HeroicWeekRule(Chapelle));
        // La règle est tirée au départ et gardée toute la course, même si la semaine passe.
        Assert.Equal(DungeonRefusal.None, w.StartHeroic());
        string drawn = w.HeroicRun!.Rule;
        w.SetCivilTime(monday + 7 * 86_400);
        V321DonjonsMondeTests.Tick(w);
        Assert.Equal(drawn, w.HeroicRun!.Rule);
        Assert.Equal(drawn, w.HeroicRulesNow[1].Id);
    }

    [Fact]
    public void Regles_de_la_course_valent_partout_tant_qu_elle_dure()
    {
        // Décision de Damien du 20 décembre 2026 : sortir du donjon ne contourne pas les règles (ni potion, ni repos, ni lit, un seul compagnon).
        SavedCharacter bag = V321DonjonsMondeTests.HeroAt(7, new ItemStack("item.potion_de_soin", 3));
        WorldSession elsewhere = Open(Bare("zone.crypte_abbaye"), Running("sans_soins", bag));
        Assert.False(elsewhere.HeroicHere);   // pas dans le donjon de la course : sa force n'y vaut pas
        Assert.Empty(elsewhere.HeroicRulesHere);
        Assert.Equal(new[] { "un_seul_compagnon", "sans_soins" }, elsewhere.HeroicRulesNow.Select(r => r.Id));
        Assert.True(elsewhere.HealingForbidden);
        Assert.Empty(elsewhere.Drinkable());
        Assert.Throws<InvalidOperationException>(() => elsewhere.Drink("item.potion_de_soin"));
        Assert.Equal(3, elsewhere.Inventory.Count("item.potion_de_soin"));
        Assert.False(elsewhere.RestWanted);
        SavedCharacter before = elsewhere.Character;
        Assert.Equal(EdS.World.HomeRefusal.NoHeal, elsewhere.SleepInBed());   // la nuit au lit (halte, PV pleins) refusée, sans rien changer
        Assert.Same(before, elsewhere.Character);
        Assert.Equal((100L, 100L), AdventureSession.DungeonPercents(Book, "zone.crypte_abbaye", elsewhere.Character));
        // Sans course : rien de tout cela.
        WorldSession free = Open(Bare("zone.crypte_abbaye"), bag);
        Assert.False(free.HealingForbidden);
        Assert.NotEqual(EdS.World.HomeRefusal.NoHeal, free.SleepInBed());
    }

    [Fact]
    public void Course_lancee_ailleurs_abandonne_la_precedente()
    {
        SavedCharacter hero = V321DonjonsMondeTests.HeroAt(7).WithHeroic(SavedHeroic.Empty.WithRun(new SavedHeroicRun("mine", "enrages", 500)));
        (WorldSession w, _) = AtStone(hero, new[] { SacristainVaincu });
        Assert.False(w.HeroicHere);   // la course de la mine ne vaut pas ici
        Assert.Empty(w.HeroicRulesHere);
        Assert.Equal(DungeonRefusal.None, w.StartHeroic());
        Assert.Contains(V321DonjonsMondeTests.Tick(w), n => n.Kind == DungeonNoticeKind.HeroicAbandoned && n.Id == "mine");
        Assert.Equal("chapelle", w.HeroicRun!.Dungeon);
    }

    [Fact]
    public void Sans_soins_ni_potion_ni_plat_ni_repos_dans_le_donjon()
    {
        SavedCharacter bag = V321DonjonsMondeTests.HeroAt(7, new ItemStack("item.potion_de_soin", 3));
        WorldSession normal = Open(Bare("zone.crypte_chapelle"), bag);
        Assert.False(normal.HealingForbidden);
        WorldSession w = Open(Bare("zone.crypte_chapelle"), Running("sans_soins", bag));
        Assert.True(w.HealingForbidden);
        Assert.Empty(w.Drinkable());
        Assert.Throws<InvalidOperationException>(() => w.Drink("item.potion_de_soin"));
        Assert.Equal(3, w.Inventory.Count("item.potion_de_soin"));
        // Blessé (par la dalle), puis à l'écart : sans course, le repos vient après son délai ; « Sans soins », jamais (sans le sacristain, qui
        // viendrait sinon se battre).
        ZoneDefinition calm = Bare("zone.crypte_chapelle", noChiefs: true);
        foreach ((WorldSession s, bool rests) in new[] { (Open(calm, bag), true), (Open(calm, Running("sans_soins", bag)), false) })
        {
            Wound(s);
            long delay = s.RestDelayTicks;
            bool wanted = false;
            for (long i = 0; i < delay + 600 && !wanted; i++)   // le saignement de la dalle passe d'abord
            {
                V321DonjonsMondeTests.Tick(s);
                wanted = s.RestWanted;
            }
            Assert.Equal(rests, wanted);
        }
    }

    /// <summary>Blesse le héros sur la dalle des humbles, puis le met à l'écart (à la pierre de l'Héroïque, hors du danger de tout piège).</summary>
    private void Wound(WorldSession w)
    {
        ZoneDefinition zone = w.Definition as ZoneDefinition ?? throw new InvalidOperationException();
        DungeonTrap dalles = Book.TrapOf("dalles_des_humbles")!;
        (double X, double Z) center = P(dalles.Position);
        V321DonjonsMondeTests.Walk(w, zone, (center.X, center.Z - 1.2));
        long full = w.Zone.Engine.View(w.CombatantId).Health!.Value;
        for (int i = 0; i < 200 && w.Zone.Engine.View(w.CombatantId).Health >= full; i++) V321DonjonsMondeTests.Tick(w);
        Assert.True(w.Zone.Engine.View(w.CombatantId).Health < full, "la dalle a frappé");
        V321DonjonsMondeTests.Walk(w, zone, P(Chapelle.Heroic!.Stone));
    }

    [Fact]
    public void Pieges_reveilles_un_piege_desarme_se_rearme_apres_vingt_secondes()
    {
        ZoneDefinition zone = Bare("zone.crypte_chapelle");
        WorldSession w = Open(zone, Running("pieges_reveilles"));
        DungeonTrap dalles = Book.TrapOf("dalles_des_humbles")!;
        V321DonjonsMondeTests.Walk(w, zone, P(dalles.Disarm.Position));
        Assert.Equal(DungeonRefusal.None, w.Disarm(dalles.Id));
        var notices = new List<DungeonNotice>();
        for (int i = 0; i < 20 * 20 - 5; i++) notices.AddRange(V321DonjonsMondeTests.Tick(w));
        Assert.DoesNotContain(notices, n => n.Kind == DungeonNoticeKind.TrapRearmed);
        Assert.True(w.Traps.Single(t => t.Trap.Id == dalles.Id).Disarmed);
        for (int i = 0; i < 20; i++) notices.AddRange(V321DonjonsMondeTests.Tick(w));
        Assert.Contains(notices, n => n.Kind == DungeonNoticeKind.TrapRearmed && n.Id == dalles.Id);
        TrapState back = w.Traps.Single(t => t.Trap.Id == dalles.Id);
        Assert.True(back.Armed && !back.Disarmed);
        // Relecture indépendante de la PR #407 : le délai compte en ticks du monde et passe d'une session à l'autre (pièges désarmés et
        // tick de leur désarmement partagés par l'aventure) : désarmé, 10 s ici, une session nouvelle, et 10 s de plus suffisent.
        var disarmed = new HashSet<string>(StringComparer.Ordinal);
        var disarmedAt = new Dictionary<string, long>(StringComparer.Ordinal);
        WorldSession first = Open(zone, Running("pieges_reveilles"), shared: (disarmed, disarmedAt));
        V321DonjonsMondeTests.Walk(first, zone, P(dalles.Disarm.Position));
        Assert.Equal(DungeonRefusal.None, first.Disarm(dalles.Id));
        long at = disarmedAt[dalles.Id];
        for (int i = 0; i < 10 * 20; i++) V321DonjonsMondeTests.Tick(first);
        WorldSave save = first.Save();
        WorldSession second = Open(zone, save.Character!, worldTick: save.WorldTick, shared: (disarmed, disarmedAt));
        Assert.True(second.Traps.Single(t => t.Trap.Id == dalles.Id).Disarmed);
        var later = new List<DungeonNotice>();
        for (int i = 0; i < 10 * 20 + 5 && !later.Any(n => n.Kind == DungeonNoticeKind.TrapRearmed); i++) later.AddRange(V321DonjonsMondeTests.Tick(second));
        Assert.Contains(later, n => n.Kind == DungeonNoticeKind.TrapRearmed && n.Id == dalles.Id);
        Assert.True(second.SectorsTick - at <= 20 * 20 + 2, $"réarmé {second.SectorsTick - at} ticks après le désarmement");
        // Sans la règle, un piège désarmé le reste.
        WorldSession calm = Open(zone, V321DonjonsMondeTests.HeroAt(7));
        V321DonjonsMondeTests.Walk(calm, zone, P(dalles.Disarm.Position));
        Assert.Equal(DungeonRefusal.None, calm.Disarm(dalles.Id));
        for (int i = 0; i < 30 * 20; i++) Assert.DoesNotContain(V321DonjonsMondeTests.Tick(calm), n => n.Kind == DungeonNoticeKind.TrapRearmed);
    }

    [Fact]
    public void Noir_complet_attention_aux_pieges_reduite_de_moitie()
    {
        DungeonTrap dalles = Book.TrapOf("dalles_des_humbles")!;
        WorldSession dark = Open(Bare("zone.crypte_chapelle"), Running("noir_complet"));
        Assert.True(dark.HeroicDarkness);
        Assert.Equal(dalles.Notice.Raw * 50 / 100, dark.TrapNotice(dalles).Raw);
        WorldSession light = Open(Bare("zone.crypte_chapelle"), V321DonjonsMondeTests.HeroAt(7));
        Assert.False(light.HeroicDarkness);
        Assert.Equal(dalles.Notice, light.TrapNotice(dalles));
    }

    [Fact]
    public void Ennemis_enrages_pieges_plus_forts_en_course()
    {
        DungeonTrap dalles = Book.TrapOf("dalles_des_humbles")!;
        long Damage(WorldSession s) => s.Zone.Engine.View(s.Traps.Single(t => t.Trap.Id == dalles.Id).Combatant!).NextAttack!.RawDamage;
        long plain = Damage(Open(Bare("zone.crypte_chapelle"), V321DonjonsMondeTests.HeroAt(7)));
        Assert.Equal(plain * 160 / 100, Damage(Open(Bare("zone.crypte_chapelle"), Running("sans_soins"))));
        Assert.Equal(plain * 200 / 100, Damage(Open(Bare("zone.crypte_chapelle"), Running("enrages"))));
    }

    [Fact]
    public void Un_seul_compagnon_dans_la_crypte_de_la_chapelle()
    {
        EdS.Data.Allies.CompanionCatalog catalog = CompanionJsonReader.ReadFile(CompanionJsonReader.PathIn(DataDirectory)).Catalog!;
        SavedCompanions one = EdS.Data.Allies.CompanionRules.Recruit(catalog, SavedCompanions.Empty, "companion.aveline",
            new EdS.Data.Allies.RecruitContext(false, "g", 5000, _ => 0)).Roster;
        var two = new SavedCompanions(2, one.Recruited, one.Active, one.Former);
        two = EdS.Data.Allies.CompanionRules.Recruit(catalog, two, "companion.gaspard", new EdS.Data.Allies.RecruitContext(true, "g", 5000, _ => 0)).Roster;
        Assert.Equal(2, two.Active.Count);
        int Here(SavedCharacter hero, string zone = "zone.crypte_chapelle")
        {
            WorldSession w = Open(Bare(zone), hero);
            w.UseCompanions(catalog);
            for (int i = 0; i < 600; i++) V321DonjonsMondeTests.Tick(w);
            return w.CompanionsHere.Count;
        }
        Assert.Equal(2, Here(V321DonjonsMondeTests.HeroAt(9).WithCompanions(two)));
        Assert.Equal(1, Here(Running("un_seul_compagnon", V321DonjonsMondeTests.HeroAt(9).WithCompanions(two))));   // la règle propre de la chapelle
        // Relecture indépendante de la PR #407 : le premier de la troupe, pas le premier debout : s'il est tombé, aucun autre n'entre à sa place.
        SavedCompanions firstDown = EdS.Data.Allies.CompanionRules.AfterCombat(two, new[] { (two.Active[0], 0, true) });
        Assert.Equal(0, Here(Running("un_seul_compagnon", V321DonjonsMondeTests.HeroAt(9).WithCompanions(firstDown))));
        Assert.Equal(1, Here(V321DonjonsMondeTests.HeroAt(9).WithCompanions(firstDown)));   // sans la règle, le second vient
        // Partout tant que la course dure : hors de la chapelle aussi.
        Assert.Equal(1, Here(V321DonjonsMondeTests.HeroAt(9).WithCompanions(two).WithHeroic(SavedHeroic.Empty.WithRun(new SavedHeroicRun("mine", "un_seul_compagnon", 0))), "zone.crypte_abbaye"));
    }

    [Fact]
    public void Apparences_portees_une_par_piece_seulement_si_gagnees()
    {
        string arme = Heroic.LookOf("chapelle", "arme"), autre = Heroic.LookOf("mine", "arme"), cape = Heroic.LookOf("chapelle", "cape");
        WorldSession w = Open(Bare("zone.crypte_chapelle"), V321DonjonsMondeTests.HeroAt(7));
        w.UseCollections(V317CollectionsTests.Catalog);
        SavedCharacter before = w.Character;
        Assert.Equal(DungeonRefusal.NotEarned, w.WearHeroicLook(arme, true));
        Assert.Equal(DungeonRefusal.Unknown, w.WearHeroicLook("look.v317.cape_du_naturaliste", true));
        Assert.Same(before, w.Character);
        // Gagnées par les hauts faits (faits de l'Héroïque) : portées, une par pièce.
        SavedCharacter earned = V321DonjonsMondeTests.HeroAt(7).WithStory(new SavedStory(new[] { Chapelle.HeroicChiefFact("sacristain"),
            Book.DungeonOf("mine")!.HeroicChiefFact("chef_des_pilleurs"), Chapelle.HeroicTierFact(HeroicTier.Bronze), Chapelle.HeroicTierFact(HeroicTier.Silver) }));
        WorldSession g = Open(Bare("zone.crypte_chapelle"), earned);
        g.UseCollections(V317CollectionsTests.Catalog);
        V321DonjonsMondeTests.Tick(g);
        Assert.Contains(arme, g.CollectionLooks);
        Assert.Equal(DungeonRefusal.None, g.WearHeroicLook(arme, true));
        Assert.Equal(DungeonRefusal.None, g.WearHeroicLook(cape, true));
        Assert.Equal(DungeonRefusal.None, g.WearHeroicLook(autre, true));   // même pièce : remplace l'arme de la chapelle
        Assert.Equal(new[] { cape, autre }.OrderBy(x => x, StringComparer.Ordinal), g.HeroicWorn);
        Assert.Equal(DungeonRefusal.None, g.WearHeroicLook(cape, false));
        Assert.Equal(new[] { autre }, g.HeroicWorn);
        Assert.Contains("\"worn\": [\"look.heroique.mine.arme\"]", SaveJsonReader.Write(g.Save()), StringComparison.Ordinal);
        // Affichage : la couleur de la mine sur l'arme seulement.
        HeroicTints tints = HeroicLooks.Tints(g.HeroicWorn);
        Assert.Equal((HeroicLooks.ColorOf("mine"), (ValueTuple<double, double, double>?)null, (ValueTuple<double, double, double>?)null), (tints.Weapon!.Value, tints.Shield, tints.Cloak));
        Assert.Same(HeroicTints.None, HeroicLooks.Tints(Array.Empty<string>()));
    }

    // --- Affichage --------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Marque_de_la_pierre_selon_son_etat_et_couleurs_des_donjons()
    {
        var stone = new HeroicStoneView("chapelle", "Crypte", 1, 2, HeroicStoneState.Running, "Sans soins", null);
        DungeonMark m = Assert.Single(DungeonLooks.Marks(Array.Empty<TrapState>(), null, 0, 0, stone));
        Assert.Equal(("heroic/chapelle", DungeonMarkKind.HeroicStone, "running", true), (m.Key, m.Kind, m.Look, m.Armed));
        Assert.Empty(DungeonLooks.Marks(Array.Empty<TrapState>(), null, 500, 500, stone));   // trop loin
        Assert.Equal("sleeping", DungeonLooks.StoneLook(HeroicStoneState.Sleeping));
        Assert.Equal("other", DungeonLooks.StoneLook(HeroicStoneState.OtherMode));
        Assert.Equal(HeroicLooks.StoneSize.Height, DungeonLooks.Size(DungeonMarkKind.HeroicStone, "ready").Height);
        Assert.Equal(7, Book.Dungeons.Select(d => HeroicLooks.ColorOf(d.Id)).Distinct().Count());   // chaque donjon ses couleurs
        Assert.All(Book.Dungeons, d => Assert.NotEqual(HeroicLooks.ColorOf("inconnu"), HeroicLooks.ColorOf(d.Id)));
        Assert.Equal(HeroicLooks.ColorOf("galeries"), HeroicLooks.StoneGlow("ready", "galeries"));
        // VisibleGear tient compte des teintes héroïques (rien ne se refait tant qu'elles ne changent pas).
        var g1 = new VisibleGear(WeaponLook.Sword, ItemRarity.Common, ShieldLook.None, ItemRarity.Common, true, ItemRarity.Common);
        var g2 = new VisibleGear(WeaponLook.Sword, ItemRarity.Common, ShieldLook.None, ItemRarity.Common, true, ItemRarity.Common, HeroicLooks.Tints(new[] { Heroic.LookOf("mine", "cape") }));
        Assert.NotEqual(g1, g2);
        Assert.Equal(g2, new VisibleGear(WeaponLook.Sword, ItemRarity.Common, ShieldLook.None, ItemRarity.Common, true, ItemRarity.Common, HeroicLooks.Tints(new[] { Heroic.LookOf("mine", "cape") })));
    }
}
