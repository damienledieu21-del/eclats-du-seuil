using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using EdS.Data.Collections;
using EdS.Data.Chronicle;
using EdS.Data.Exploration;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.Data.Validation;
using EdS.Data.Zones;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.World;
using Xunit;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.24.8 (plan « Les Vallons, encore plus loin », idée 5 ; décision 6 de Damien du 19 décembre 2026 : la quête des Échos ajoute à
/// l'histoire sans changer la fin) : les Échos qui racontent. Catalogue de l'exploration (genre « echo » au schéma 2, version 1 sans eux),
/// refus au chemin précis ; sauvegarde v47 (clés « echo.… ») et ses refus avant 47 ; dans une session : un Écho à son moment (crépuscule,
/// nuit de lune fendue), regardé une fois puis revu sans rien changer, indice tout près, refus atomiques, le treizième qui attend les douze,
/// les faits, la tombe sans nom ; déterminisme ; règles d'affichage ; l'aventure (touche d'action, scène, carnet et livre des Échos, marques)
/// depuis les lieux d'essai. La quête « Le nom gratté » chez Ysarn : <see cref="V257QuetesTests"/> (fichier V3248EchosQueteTests).
/// </summary>
[Trait("Category", "World")]
public sealed class V3248EchosTests
{
    private static readonly WorldClock Clock = new(50);

    private static IReadOnlyList<ZoneDefinition> Linked { get; } = new[] { GrandeCarteLieux.Vallons.Value }.Concat(V16TestData.Interiors).ToList();

    private static string Shipped => File.ReadAllText(ExplorationJsonReader.PathIn(DataDirectory));

    private static ExplorationLoadResult Read(Action<JsonObject>? mutate = null)
    {
        JsonObject root = JsonNode.Parse(Shipped)!.AsObject();
        mutate?.Invoke(root);
        return ExplorationJsonReader.Read(root.ToJsonString(), Linked, ItemsCatalog, Texts);
    }

    private static ExplorationBook Book { get; } = Read().Book!;

    private static EchoMemory Douze => Book.EchoOf("les_douze")!;
    private static EchoMemory Porte => Book.EchoOf("la_porte")!;
    private static EchoMemory Derniere => Book.EchoOf("la_derniere_nuit")!;
    private static Treasure Tombe => Book.TreasureOf("tombe_sans_nom")!;

    private const string Sword = "item.epee_de_bois_du_prince";

    // --- Données et formats -----------------------------------------------------------------------------------------------

    [Fact]
    public void Treize_Echos_un_par_grand_lieu_dans_l_ordre_du_recit()
    {
        Assert.Equal((2, 48, 47), (ExplorationValidator.CurrentSchemaVersion, SaveValidator.CurrentSchemaVersion, SaveValidator.EchoesSince));
        Assert.Equal("0.6.0-provisoire", Book.ContentVersion);
        Assert.Equal(13, Book.Echoes.Count);
        Assert.Equal(Enumerable.Range(1, 13), Book.Echoes.Select(e => e.Order));   // le livre suit l'ordre du récit
        // Un seul secret (le treizième, le dernier du récit) ; deux nuits de lune fendue ; deux dans l'Envers ; un dans un donjon (la mine).
        Assert.Equal("la_derniere_nuit", Assert.Single(Book.Echoes, e => e.Secret).Id);
        Assert.Equal(Derniere, Book.Echoes[^1]);
        Assert.Equal(new[] { "la_porte", "la_lune_dans_le_lac" }, Book.Echoes.Where(e => e.Moon).Select(e => e.Id));
        Assert.All(Book.Echoes.Where(e => e.Moon), e => Assert.Equal(new[] { "night" }, e.Conditions.Phases));
        Assert.Equal(new[] { "le_premier_echo", "le_nom_qu_on_n_a_pas_crie" }, Book.Echoes.Where(e => e.Zone == "zone.envers_vallons").Select(e => e.Id));
        Assert.Equal("le_dernier_mineur", Assert.Single(Book.Echoes, e => e.Zone == "zone.mine_filons").Id);
        // Des conditions qui font explorer : la brume à l'aube, la pluie, la saison froide, chaque moment du jour.
        Assert.Contains(Book.Echoes, e => e.Conditions.Weather.Contains("mist") && e.Conditions.Phases.Contains("dawn"));
        Assert.Contains(Book.Echoes, e => e.Conditions.Weather.Contains("rain"));
        Assert.Contains(Book.Echoes, e => e.Conditions.Seasons.SequenceEqual(new[] { "autumn", "winter" }));
        foreach (string phase in new[] { "night", "dawn", "day", "dusk" }) Assert.Contains(Book.Echoes, e => e.Conditions.Phases.Contains(phase));
        // Textes présents ; de cinq à six pages ; un indice pour chacun ; récompenses d'expérience seulement (aucune puissance).
        foreach (EchoMemory e in Book.Echoes)
        {
            Assert.All(e.Lines.Append(e.Name).Append(e.Witness).Append(e.Clue!), k => Assert.True(Texts.Has(k), k));
            Assert.InRange(e.Lines.Count, 5, 6);
            Assert.All(e.Lines, k => Assert.InRange(Texts.Get(k).Length, 80, 420));
            Assert.Equal((0L, 0), (e.Rewards.Money, e.Rewards.Items.Count));
            Assert.InRange(e.Rewards.Xp, 400, 800);
        }
        // La tombe sans nom requiert le treizième et donne l'épée de bois ; les rangs comptent tout le catalogue.
        Assert.Equal(new[] { Derniere.Key }, Tombe.Conditions.Requires);
        Assert.Equal((Sword, 1), Assert.Single(Tombe.Rewards.Items));
        Assert.Equal((99, 99), (Book.All.Count, Book.Ranks[^1].At));   // V3.24.5 : la pierre de l'orage
        Assert.True(MiniJsonSchema.Load(Path.Combine(AppContext.BaseDirectory, "data", "schemas", "exploration.schema.json")).IsValid(System.Text.Json.JsonDocument.Parse(Shipped).RootElement));
    }

    [Fact]
    public void Le_nom_de_l_enfant_n_est_jamais_ecrit_et_la_fin_ne_change_pas()
    {
        // Décision 6 de Damien : la quête ajoute, elle ne change pas la fin ; le nom de l'enfant reste gratté (jamais écrit dans les textes).
        string all = string.Join("\n", Book.Echoes.SelectMany(e => e.Lines).Select(Texts.Get));
        Assert.Contains("Tu l'entends, et tu sais que tu ne l'oublieras pas.", all, StringComparison.Ordinal);
        Assert.DoesNotContain("Celui-qui-Attend", all, StringComparison.Ordinal);   // il reste un mystère (décision du 27 novembre 2026)
        Assert.DoesNotContain("Sans-Repos", all, StringComparison.Ordinal);
        // Les quatre lignes des pierres et le souvenir du chapitre 1 ne changent pas.
        Assert.Equal("Quatre pierres, quatre lignes, gravées par les Seuillards avant la Paix d'Ambre. « Nous avons ouvert pour la reine. » « Nous n'avons pas su refermer. » « Quelqu'un attend de l'autre côté. » « Toi qui viens après, ne réponds pas. »",
            Texts.Get("text.ch5.discovery.lecture"));
        StoryBook story = V257QuetesTests.ShippedStory;
        Quest q = story.Quest("quest.v3248.le_nom_gratte");
        Assert.Equal("side", q.Category.ToString().ToLowerInvariant());
        Assert.Equal(new[] { "tombe", "choix" }, q.Steps.Select(s => s.Id));
        Assert.DoesNotContain(story.Quests.Where(x => x.Id != q.Id).SelectMany(x => x.Steps).SelectMany(s => s.Effects), e => e.Id?.Contains("v3248") == true);
    }

    [Fact]
    public void Version_1_sans_Echo_et_Echos_refuses_en_version_1()
    {
        ExplorationLoadResult early = Read(root => root["schemaVersion"] = 1);
        Assert.Contains(early.Report.Errors, e => e.Path == "$.data.echoes" && e.Code == ValidationCode.UnknownField);
    }

    private static JsonObject EchoNode(JsonObject root, string id) => root["data"]!["echoes"]!.AsArray().Single(b => (string)b!["id"]! == id)!.AsObject();

    public static IEnumerable<object[]> Refus() => new[]
    {
        R("place_en_double", r => EchoNode(r, "la_porte")["order"] = 1, "$.data.echoes[4].order", ValidationCode.DuplicateId),
        R("place_hors_bornes", r => EchoNode(r, "la_porte")["order"] = 17, "$.data.echoes[4].order", ValidationCode.OutOfRange),
        R("une_seule_page", r => EchoNode(r, "la_porte")["lines"] = new JsonArray("text.v3248.echo.la_porte.p1"), "$.data.echoes[4].lines", ValidationCode.OutOfRange),
        R("page_absente", r => EchoNode(r, "la_porte")["lines"]!.AsArray()[0] = "text.v3248.echo.la_porte.p9", "$.data.echoes[4].lines[0]", ValidationCode.UnknownReference),
        R("silhouette", r => EchoNode(r, "la_porte")["look"] = "dragon", "$.data.echoes[4].look", ValidationCode.InvalidValue),
        R("lune_de_jour", r => EchoNode(r, "la_porte")["when"] = new JsonObject { ["phases"] = new JsonArray("day") }, "$.data.echoes[4].when.phases", ValidationCode.InvalidValue),
        R("secret_requiert", r => EchoNode(r, "la_derniere_nuit")["when"] = new JsonObject { ["requires"] = new JsonArray("echo.la_porte") }, "$.data.echoes[12].when.requires", ValidationCode.InvalidValue),
        R("deux_secrets", r => EchoNode(r, "la_porte")["secret"] = true, "$.data.echoes[12].secret", ValidationCode.InvalidValue),
        R("dans_un_mur", r => EchoNode(r, "la_porte")["position"] = new JsonArray(2, 9), "$.data.echoes[4].position", ValidationCode.InvalidValue),
        R("requiert_inconnu", r => EchoNode(r, "le_crieur")["when"]!["requires"] = new JsonArray("echo.inconnu"), "$.data.echoes[8].when.requires[0]", ValidationCode.UnknownReference),
        // Revue Codex de la PR #414 : le secret requiert implicitement tous les autres Échos ; un Écho qui le requiert ferme une boucle,
        // directement ou par une autre découverte (ici un trésor) ; l'erreur tombe sur la découverte requise qui nomme le secret.
        R("boucle_par_le_secret", r => EchoNode(r, "le_crieur")["when"]!["requires"] = new JsonArray("echo.la_derniere_nuit"), "$.data.echoes[8].when.requires[0]", ValidationCode.InvalidValue),
        R("boucle_par_un_tresor", r =>
        {
            r["data"]!["treasures"]![0]!["hidden"] = new JsonObject { ["requires"] = new JsonArray("echo.la_derniere_nuit") };
            EchoNode(r, "le_crieur")["when"]!["requires"] = new JsonArray("treasure.coffre_de_la_lavandiere");
        }, "$.data.treasures[0].hidden.requires[0]", ValidationCode.InvalidValue),
    };

    private static object[] R(string name, Action<JsonObject> mutate, string path, ValidationCode code) => new object[] { name, mutate, path, code };

    [Theory]
    [MemberData(nameof(Refus))]
    public void Refus_avec_chemin_precis(string name, Action<JsonObject> mutate, string path, ValidationCode code)
    {
        ExplorationLoadResult r = Read(mutate);
        Assert.Null(r.Book);
        Assert.True(r.Report.Errors.Any(e => e.Path == path && e.Code == code), $"{name} : {r.Report}");
    }

    [Fact]
    public void Le_secret_requis_hors_des_Echos_sans_boucle_est_accepte_et_la_boucle_est_nommee()
    {
        // Un trésor qui requiert le secret, sans retour vers les Échos : pas de boucle.
        ExplorationLoadResult ok = Read(r => r["data"]!["treasures"]![0]!["hidden"] = new JsonObject { ["requires"] = new JsonArray("echo.la_derniere_nuit") });
        Assert.True(ok.Book != null, ok.Report.ToString());
        // La boucle directe est nommée, avec la dépendance implicite du secret.
        ExplorationLoadResult loop = Read(r => EchoNode(r, "le_crieur")["when"]!["requires"] = new JsonArray("echo.la_derniere_nuit"));
        ValidationError e = Assert.Single(loop.Report.Errors);
        Assert.Contains("« echo.le_crieur » → « echo.la_derniere_nuit »", e.Message, StringComparison.Ordinal);
        Assert.Contains("requiert implicitement tous les autres Échos", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Collections_chronique_et_objet()
    {
        CollectionsBook collections = CollectionsJsonReader.ReadFile(CollectionsJsonReader.PathIn(DataDirectory), Texts, ItemsCatalog).Book!;
        Assert.Equal("0.15.0-provisoire", collections.ContentVersion);
        Exploit treize = collections.Exploits.Single(e => e.Id == "exploit.v3248.echos_qui_racontent");
        Assert.Equal((WorldSession.EchoesAllFact, "title.v3248.temoin_de_la_rupture", true), (treize.When.Facts.Single(), treize.Reward!.Title, treize.Hidden));
        Exploit nom = collections.Exploits.Single(e => e.Id == "exploit.v3248.le_nom_gratte");
        Assert.Equal(("quest.v3248.le_nom_gratte", "look.v3248.voile_de_la_veuve"), (nom.When.Quests.Single(), nom.Reward!.Look));
        Assert.Equal(WorldSession.EchoesTwelveFact, collections.Exploits.Single(e => e.Id == "exploit.v3248.douze_temoins").When.Facts.Single());
        Assert.Equal((long)Book.All.Count, collections.Exploits.Single(e => e.Id == "exploit.enfant_des_vallons").When.AtLeast);
        Assert.Equal("Témoin de la Rupture", Texts.Get(collections.Title("title.v3248.temoin_de_la_rupture")!.Name));
        ChronicleBook chronicle = ChronicleJsonReader.ReadFile(ChronicleJsonReader.PathIn(DataDirectory), new[] { Zone() }, Texts, V257QuetesTests.ShippedStory).Book!;
        Assert.Equal("0.3.0-provisoire", chronicle.ContentVersion);
        Assert.Equal(new[] { WorldSession.EchoesAllFact, "fact.v3248.nom.rendu", "fact.v3248.nom.garde" },
            new[] { "echos_qui_racontent", "nom_rendu", "nom_garde" }.Select(id => chronicle.Entry(id)!.Fact));
        Assert.True(ItemsCatalog.TryGetItem(Sword, out var sword));
        Assert.Equal(("Épée de bois du prince", 1), (sword.Name, sword.Stack));
        Assert.Equal("woodensword", ItemIcons.Keywords(Sword)[0]);
    }

    // --- Sauvegarde v47 ----------------------------------------------------------------------------------------------------

    private static string SaveText(SavedCharacter hero) => SaveJsonReader.Write(new WorldSave("zone.vallons", 0, 0, new[] { PlayerCharacters.PlacesKey }, hero));

    [Fact]
    public void Sauvegarde_v47_aller_retour_et_refus_avant_47()
    {
        string text = SaveText(Hero().WithExploration(SavedExploration.Empty.WithDone(Douze.Key).WithDone("stone.pierre_de_la_reine")));
        Assert.Contains("\"echo.les_douze\"", text, StringComparison.Ordinal);
        SaveLoadResult reread = SaveJsonReader.Read(text);
        Assert.True(reread.IsValid, reread.Report.ToString());
        Assert.Equal(text, SaveJsonReader.Write(reread.Save!));
        Assert.True(MiniJsonSchema.Load(Path.Combine(AppContext.BaseDirectory, "data", "schemas", "save.schema.json")).IsValid(System.Text.Json.JsonDocument.Parse(text).RootElement));
        SaveLoadResult early = SaveJsonReader.Read(text.Replace(SaveVersion.Current, "\"schemaVersion\": 46"));
        Assert.Contains(early.Report.Errors, e => e.Path == "$.data.character.exploration.done[0]" && e.Code == ValidationCode.InvalidValue);
        string plain = SaveText(Hero().WithExploration(SavedExploration.Empty.WithDone("stone.pierre_de_la_reine"))).Replace(SaveVersion.Current, "\"schemaVersion\": 46");
        SaveLoadResult old = SaveJsonReader.Read(plain);
        Assert.True(old.IsValid, old.Report.ToString());
        Assert.Contains(SaveVersion.Current, SaveJsonReader.Write(old.Save!), StringComparison.Ordinal);   // relue, réécrite en v47
    }

    // --- Dans une session du monde ------------------------------------------------------------------------------------------

    private const long Day = 30;

    private static WorldSession At(double x, double z, SavedCharacter hero, int minute)
    {
        ZoneDefinition zone = Zone(x, z, root => Calm(root, x, z));
        var w = new WorldSession(new WorldSave("zone.vallons", WorldEventSchedule.TickAt(Clock, Day * 24 * 60 + minute), 0, new[] { PlayerCharacters.PlacesKey }, hero), zone,
            ShippedData, Progression, ItemsCatalog, safePoint: "place_du_village");
        w.UseExploration(Book);
        w.Step();
        return w;
    }

    /// <summary>Les créatures à moins de 45 m emmenées dans la plaine de l'est (comme les tests du V3.19 et des cloches).</summary>
    private static void Calm(JsonObject root, double x, double z)
    {
        int moved = 0;
        foreach (JsonNode? c in root["data"]!["combatants"]!.AsArray())
        {
            if (c?["type"]?.GetValue<string>() != "assailant" || !(c["position"] is JsonArray p)) continue;
            double dx = p[0]!.GetValue<double>() - x, dz = p[1]!.GetValue<double>() - z;
            if (dx * dx + dz * dz > 45 * 45) continue;
            c["position"] = new JsonArray(600 + 3 * (moved % 20), -220 + 3 * (moved / 20));
            moved++;
        }
    }

    private static double X(GroundVector p) => p.X.Raw / 1e4;
    private static double Z(GroundVector p) => p.Z.Raw / 1e4;

    private const int Noon = 12 * 60, Dusk = 20 * 60, Night = 23 * 60;

    /// <summary>Le personnage qui a regardé tous les Échos sauf <paramref name="missing"/> et le secret.</summary>
    private static SavedCharacter Seen(params string[] missing)
    {
        SavedExploration done = SavedExploration.Empty;
        foreach (EchoMemory e in Book.Echoes) if (!e.Secret && !missing.Contains(e.Id)) done = done.WithDone(e.Key);
        return Hero().WithExploration(done);
    }

    [Fact]
    public void Echo_regarde_une_fois_puis_revu_sans_rien_changer()
    {
        WorldSession w = At(X(Douze.Position) + 1.5, Z(Douze.Position), Hero(), Dusk);
        Assert.True(w.EchoShown(Douze));
        Assert.Same(Douze, w.EchoInReach);
        Assert.Equal(Douze.Clue, w.EchoClueNearby);
        (long xp, long money) = (w.Character.Xp, w.Character.Money);
        Assert.Equal(DiscoveryRefusal.None, w.WatchEcho(Douze.Id, out DiscoveryNotice? n));
        Assert.Equal((DiscoveryNoticeKind.EchoWatched, Douze.Key), (n!.Kind, n.Key));
        Assert.Equal((xp + Douze.Rewards.Xp, money, 1, 13), (w.Character.Xp, w.Character.Money, w.EchoesSeen, w.EchoesTotal));
        Assert.Equal(1, w.ExplorationCount(DiscoveryKind.Echo));
        Assert.Null(w.EchoClueNearby);   // regardé : plus d'indice
        SavedCharacter after = w.Character;
        Assert.Equal(DiscoveryRefusal.None, w.WatchEcho(Douze.Id, out DiscoveryNotice? again));
        Assert.Equal(DiscoveryNoticeKind.EchoReplayed, again!.Kind);
        Assert.Same(after, w.Character);
        Assert.Equal(DiscoveryRefusal.Unknown, w.WatchEcho("echo_inconnu", out _));
        Assert.Equal(DiscoveryRefusal.Unknown, w.WatchEcho("le_dernier_mineur", out _));   // dans la mine, pas ici
        // Aucun fait tant que les douze ne sont pas regardés.
        w.Step();
        Assert.DoesNotContain(w.DiscoveryNotices, x => x.Kind == DiscoveryNoticeKind.EchoesGathered);
        Assert.DoesNotContain(WorldSession.EchoesTwelveFact, w.Save().Character!.Story.Facts);
    }

    [Fact]
    public void Hors_de_son_moment_ou_de_portee_refus_atomique_et_indice()
    {
        // À midi, l'Écho du crépuscule n'est pas là : refusé sans rien changer, mais son indice dit qu'il y a quelque chose.
        WorldSession noon = At(X(Douze.Position) + 1.5, Z(Douze.Position), Hero(), Noon);
        Assert.False(noon.EchoShown(Douze));
        Assert.Null(noon.EchoInReach);
        Assert.Equal(Douze.Clue, noon.EchoClueNearby);
        SavedCharacter before = noon.Character;
        Assert.Equal(DiscoveryRefusal.Hidden, noon.WatchEcho(Douze.Id, out DiscoveryNotice? n));
        Assert.Null(n);
        Assert.Same(before, noon.Character);
        // Au crépuscule, à 8 m : hors de portée.
        WorldSession far = At(X(Douze.Position) + 8, Z(Douze.Position), Hero(), Dusk);
        Assert.Null(far.EchoInReach);
        Assert.Equal(DiscoveryRefusal.OutOfReach, far.WatchEcho(Douze.Id, out _));
        Assert.Equal(0, far.EchoesSeen);
    }

    /// <summary>
    /// Fusion avec la V3.24.7 (PR #416) : un Écho de lune fendue suit la vraie lune de la session (<see cref="WorldSession.MoonEchoNight"/> :
    /// catalogue de la lune en jeu et date fournie par l'hôte) : la nuit de Nuit Rouge et celle de sa veille (décision de Damien du
    /// 21 décembre 2026, vers 17 h). Sans lune, la nuit est ordinaire : caché (la réponse du même jour, « toutes les nuits », valait en
    /// attendant la V3.24.7). Les cas en jeu complet sont dans <c>V3247LuneTests</c>.
    /// </summary>
    [Fact]
    public void Nuit_de_lune_fendue_d_apres_l_hote()
    {
        WorldSession w = At(X(Porte.Position) + 1.5, Z(Porte.Position), Hero(), Night);
        Assert.False(w.SplitMoonNight);   // ni catalogue de la lune ni date : lune ordinaire
        Assert.False(w.EchoShown(Porte));
        SavedCharacter before = w.Character;
        Assert.Equal(DiscoveryRefusal.Hidden, w.WatchEcho(Porte.Id, out DiscoveryNotice? none));
        Assert.Null(none);
        Assert.Same(before, w.Character);
        w.UseMoon(Moon.Value);
        Assert.False(w.SplitMoonNight);   // catalogue sans date : toujours ordinaire
        w.SetCivilTime(OrdinaryNight);
        Assert.False(w.EchoShown(Porte));
        Assert.False(w.MoonEchoNight);
        WorldSession red = At(X(Porte.Position) + 1.5, Z(Porte.Position), Hero(), Night);
        red.UseMoon(Moon.Value);
        red.SetCivilTime(RedNight);
        Assert.True(red.SplitMoonNight);
        Assert.True(red.EchoShown(Porte));
        Assert.Equal(DiscoveryRefusal.None, red.WatchEcho(Porte.Id, out DiscoveryNotice? seen));
        Assert.Equal(DiscoveryNoticeKind.EchoWatched, seen!.Kind);
        WorldSession eve = At(X(Porte.Position) + 1.5, Z(Porte.Position), Hero(), Night);
        eve.UseMoon(Moon.Value);
        eve.SetCivilTime(EveNight);
        Assert.Equal((false, true, true), (eve.SplitMoonNight, eve.EveNightNow, eve.MoonEchoNight));
        Assert.True(eve.EchoShown(Porte));   // la veille aussi
        WorldSession noon = At(X(Porte.Position) + 1.5, Z(Porte.Position), Hero(), Noon);
        noon.UseMoon(Moon.Value);
        noon.SetCivilTime(RedNight);
        Assert.False(noon.SplitMoonNight);
        Assert.False(noon.EchoShown(Porte));   // la lune fendue se voit la nuit seulement
    }

    /// <summary>Le catalogue de la lune livré (V3.24.7).</summary>
    private static readonly Lazy<EdS.Data.Moon.MoonBook> Moon = new(() =>
    {
        EdS.Data.Moon.MoonLoadResult r = MoonJsonReader.ReadFile(MoonJsonReader.PathIn(DataDirectory), GrandeCarteLieux.Vallons.Value, ItemsCatalog,
            ShippedMerchants, Texts);
        Assert.True(r.IsValid, r.Report.ToString());
        return r.Book!;
    });

    /// <summary>Dix minutes après le début de la Nuit Rouge de janvier 2027 ; trois heures avant (sa veille) ; trois jours après sa fin.</summary>
    private static readonly long RedNight = EdS.Domain.Time.LunarCalendar.RedNightOf(2027, 1).StartUtc + 600,
        EveNight = EdS.Domain.Time.LunarCalendar.RedNightOf(2027, 1).StartUtc - 3 * 3600,
        OrdinaryNight = EdS.Domain.Time.LunarCalendar.RedNightOf(2027, 1).EndUtc + 3 * 86400;

    [Fact]
    public void Le_douzieme_montre_le_treizieme()
    {
        WorldSession w = At(X(Douze.Position) + 1.5, Z(Douze.Position), Seen("les_douze"), Dusk);
        Assert.False(w.OtherEchoesSeen(Derniere));
        Assert.Equal(DiscoveryRefusal.None, w.WatchEcho(Douze.Id, out _));
        Assert.True(w.OtherEchoesSeen(Derniere));
        w.Step();
        DiscoveryNotice gathered = Assert.Single(w.DiscoveryNotices, x => x.Kind == DiscoveryNoticeKind.EchoesGathered);
        Assert.Equal(Derniere.Key, gathered.Key);
        Assert.Contains(WorldSession.EchoesTwelveFact, w.Save().Character!.Story.Facts);
        Assert.DoesNotContain(WorldSession.EchoesAllFact, w.Save().Character!.Story.Facts);
    }

    [Fact]
    public void Le_treizieme_attend_les_douze_puis_ouvre_la_tombe()
    {
        // Onze regardés : rien à la pierre de la reine, même la nuit ; pas d'indice non plus (il ne se trahit pas).
        WorldSession eleven = At(X(Derniere.Position) + 1.5, Z(Derniere.Position), Seen("le_crieur"), Night);
        Assert.False(eleven.EchoShown(Derniere));
        Assert.Null(eleven.EchoClueNearby);
        Assert.Equal(DiscoveryRefusal.Hidden, eleven.WatchEcho(Derniere.Id, out _));
        Assert.False(eleven.TreasureShown(Tombe));
        // Les douze : il se montre la nuit (pas à midi) ; le regarder apprend les deux faits, la tombe se montre.
        Assert.False(At(X(Derniere.Position) + 1.5, Z(Derniere.Position), Seen(), Noon).EchoShown(Derniere));
        WorldSession w = At(X(Derniere.Position) + 1.5, Z(Derniere.Position), Seen(), Night);
        Assert.True(w.EchoShown(Derniere));
        Assert.Equal(Derniere.Clue, w.EchoClueNearby);
        Assert.Equal(DiscoveryRefusal.None, w.WatchEcho(Derniere.Id, out DiscoveryNotice? n));
        Assert.Equal(DiscoveryNoticeKind.EchoWatched, n!.Kind);
        Assert.Equal((13, 13), (w.EchoesSeen, w.EchoesTotal));
        w.Step();
        Assert.Contains(w.DiscoveryNotices, x => x.Kind == DiscoveryNoticeKind.EchoesComplete && x.Key == Derniere.Key);
        SavedCharacter saved = w.Save().Character!;
        Assert.Contains(WorldSession.EchoesTwelveFact, saved.Story.Facts);   // une partie qui avait les douze sans le fait le reçoit aussi
        Assert.Contains(WorldSession.EchoesAllFact, saved.Story.Facts);
        Assert.True(w.TreasureShown(Tombe));
        // La tombe sans nom, au bout d'un rang des coteaux : l'épée de bois.
        WorldSession tomb = At(X(Tombe.Position) + 1.2, Z(Tombe.Position), w.Character, Noon);
        Assert.Equal(DiscoveryRefusal.None, tomb.OpenTreasure(Tombe.Id, out _));
        Assert.Equal(1, tomb.Inventory.Count(Sword));
    }

    [Fact]
    public void Meme_jeu_meme_sauvegarde_octet_pour_octet()
    {
        string Play()
        {
            WorldSession w = At(X(Derniere.Position) + 1.5, Z(Derniere.Position), Seen(), Night);
            Assert.Equal(DiscoveryRefusal.None, w.WatchEcho(Derniere.Id, out _));
            for (int i = 0; i < 20; i++) w.Step();
            return SaveJsonReader.Write(w.Save());
        }
        Assert.Equal(Play(), Play());
    }

    // --- Affichage et aventure ---------------------------------------------------------------------------------------------

    [Fact]
    public void Regles_d_affichage_pures()
    {
        Assert.All(ExplorationValidator.EchoLooks, look =>
        {
            var (l, w, h) = MemoryEchoLooks.Size(look);
            Assert.InRange(h, 1.0, 2.0);
            Assert.InRange(l, 0.5, 1.0);
            Assert.InRange(w, 0.4, 1.0);
            var unseen = MemoryEchoLooks.Tint(look, false);
            var seen = MemoryEchoLooks.Tint(look, true);
            Assert.True(seen.R + seen.G + seen.B < unseen.R + unseen.G + unseen.B, look);   // regardé : plus pâle
        });
        Assert.True(MemoryEchoLooks.Alpha(true) < MemoryEchoLooks.Alpha(false));
        Assert.Equal(2.3, MemoryEchoLooks.Prop("garde"));
        for (double t = 0; t < 20; t += 0.37) Assert.InRange(MemoryEchoLooks.Breath(t, 5), 0.7, 1.0);
        Assert.Equal((0.0, 0.5, 1.0, 1.0), (MemoryEchoLooks.PageAlpha(0), MemoryEchoLooks.PageAlpha(MemoryEchoLooks.PageFade / 2), MemoryEchoLooks.PageAlpha(MemoryEchoLooks.PageFade), MemoryEchoLooks.PageAlpha(5)));
        Assert.Equal(ExplorationLooks.Size(ExplorationMarkKind.Echo, "garde"), MemoryEchoLooks.Size("garde"));
        Assert.Equal(ExplorationLooks.Color(ExplorationMarkKind.EchoSeen, "passeur", 0, false), MemoryEchoLooks.Tint("passeur", true));
    }

    private static AdventureSession Essai(string place, string folder)
    {
        EdS.Tools.Saves.EssaiSaveResult built = EdS.Tools.Saves.EssaiSave.Build(DataDirectory, ScenariosDirectory, place);
        string path = Path.Combine(folder, place + ".json");
        File.WriteAllText(path, built.Text);
        AdventureSession a = AdventureSession.Load(DataDirectory, ScenariosDirectory, path);
        a.Advance(0.1);
        return a;
    }

    [Fact]
    public void Aventure_lieux_d_essai_scene_carnet_livre_et_marques()
    {
        string folder = Path.Combine(Path.GetTempPath(), "eds_v3248_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            // « echos-souvenirs » : au crépuscule, devant « Les douze », aucun Écho regardé.
            AdventureSession a = Essai(EdS.Tools.Saves.EssaiSave.MemoriesPlace, folder);
            Assert.Equal((EdS.Tools.Saves.EssaiSave.MemoryX, EdS.Tools.Saves.EssaiSave.MemoryZ), (X(Douze.Position), Z(Douze.Position)));
            Assert.Equal(0, a.World.EchoesSeen);
            Assert.Equal(Douze.Id, a.World.EchoInReach?.Id);
            Assert.True(a.DiscoveryInReach);
            Assert.Equal("F : regarder l'Écho (Les douze)", a.ExplorationHint);
            Assert.Contains(a.ExplorationMarks(X(Douze.Position), Z(Douze.Position)), m => m.Key == "echo/les_douze" && m.Kind == ExplorationMarkKind.Echo && m.Look == "seuillard" && m.Value == 2);
            a.DrainMessages();
            Assert.True(a.InteractDiscovery());
            EchoScene scene = a.EchoScene!;
            Assert.Equal(("Les douze", "Frère Aldric, Seuillard", 5, true), (scene.Name, scene.Witness, scene.Pages.Count, scene.First));
            Assert.Contains(a.DrainMessages(), l => l.Contains("Écho retrouvé : Les douze. Échos retrouvés : 1 sur 13.", StringComparison.Ordinal));
            a.CloseEchoScene();
            Assert.Null(a.EchoScene);
            Assert.Equal("F : revoir l'Écho (Les douze)", a.ExplorationHint);
            Assert.True(a.InteractDiscovery());
            Assert.False(a.EchoScene!.First);   // revu : la scène encore, rien d'autre
            a.CloseEchoScene();
            ExplorerJournal j = a.ExplorerNotes()!;
            Assert.Contains(j.Kinds, k => k.Label == "Échos retrouvés" && k.Done == 1 && k.Total == 13);
            Assert.Equal((1, 13, 5), (j.EchoesSeen, j.EchoesTotal, j.Echoes.Count));
            Assert.Equal("Les douze · 1/5", j.Echoes[0].Name);
            Assert.StartsWith("Souvenir de : Frère Aldric, Seuillard\n", j.Echoes[0].Text, StringComparison.Ordinal);
            Assert.Contains(a.ExplorationMarks(X(Douze.Position), Z(Douze.Position)), m => m.Key == "echo/les_douze" && m.Kind == ExplorationMarkKind.EchoSeen);

            // « echos-douze » : la nuit, devant la pierre de la reine, les douze autres regardés : le treizième.
            AdventureSession b = Essai(EdS.Tools.Saves.EssaiSave.MemoriesTwelvePlace, folder);
            Assert.Equal((EdS.Tools.Saves.EssaiSave.SecretX, EdS.Tools.Saves.EssaiSave.SecretZ), (X(Derniere.Position), Z(Derniere.Position)));
            Assert.Equal(12, b.World.EchoesSeen);
            Assert.Equal(Derniere.Id, b.World.EchoInReach?.Id);
            b.DrainMessages();
            Assert.True(b.InteractDiscovery());
            Assert.Equal(("La dernière nuit de la reine", 6), (b.EchoScene!.Name, b.EchoScene.Pages.Count));
            Assert.Contains(b.DrainMessages(), l => l.Contains("Échos retrouvés : 13 sur 13.", StringComparison.Ordinal));
            b.CloseEchoScene();
            b.Advance(0.2);
            Assert.Contains(b.DrainMessages(), l => l.Contains("Ysarn, aux hautes pierres, voudra t'entendre.", StringComparison.Ordinal));
            Assert.True(b.World.Narrative!.Knows(WorldSession.EchoesAllFact));
            Assert.Equal(Book.Echoes.Sum(e => e.Lines.Count), b.ExplorerNotes()!.Echoes.Count);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
