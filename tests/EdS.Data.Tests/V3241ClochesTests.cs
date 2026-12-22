using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using EdS.Data.Collections;
using EdS.Data.Exploration;
using EdS.Data.Items;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Validation;
using EdS.Data.Zones;
using EdS.Domain.Combat;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.Simulation.Engine;
using EdS.World;
using Xunit;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.24.1 (plan « Les Vallons, encore plus loin », idée 6 ; décision 5 de Damien du 19 décembre 2026) : la chasse aux sept cloches des Sept
/// Couronnes. Catalogue de l'exploration en version 2 (cloches, salle cachée ; la version 1 encore lue) et son validateur à chemin précis ;
/// sauvegarde v42 (clés « bell.… », monture « mount.cerf_aube ») et ses refus avant 42 ; règles pures dans une session (sonner une fois,
/// resonner, muette, gardée, hors saison, hors de portée, refus atomiques), la septième qui réveille le Cerf d'Aube, la salle qui le donne
/// (sac plein : refusée sans rien changer), le choix de la monture ; déterminisme ; le son de chaque cloche ; l'aventure (touche d'action,
/// carnet, marques).
/// </summary>
[Trait("Category", "World")]
public sealed class V3241ClochesTests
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

    private static Bell Vents => Book.BellOf("cloche_des_vents")!;
    private static Bell Neiges => Book.BellOf("cloche_des_neiges")!;

    // --- Données et formats -----------------------------------------------------------------------------------------------

    [Fact]
    public void Sept_cloches_sept_notes_sept_lieux_et_la_salle_qui_les_requiert_toutes()
    {
        ExplorationLoadResult r = Read();
        Assert.True(r.IsValid, r.Report.ToString());
        Assert.Equal((2, 2, 48, 42), (ExplorationValidator.CurrentSchemaVersion, Book.SchemaVersion, SaveValidator.CurrentSchemaVersion, SaveValidator.BellsSince));
        Assert.Equal(7, Book.Bells.Count);
        Assert.Equal(Enumerable.Range(0, 7), Book.Bells.Select(b => b.Tone).OrderBy(t => t));   // chaque cloche a son son
        Assert.Equal(7, Book.Bells.Select(b => Texts.Get(b.Crown)).Distinct().Count());   // une par couronne
        // Les lieux du plan : sous l'eau (au-delà du siphon), l'Envers, au-dessus de la cascade, la chapelle, le fond de la mine, le col en
        // hiver, l'arbre millénaire.
        Assert.Equal(new[] { "zone.chapelle", "zone.envers_vallons", "zone.grottes_noyees_epaves", "zone.mine_cristaux", "zone.vallons" },
            Book.Bells.Select(b => b.Zone).Distinct().OrderBy(z => z, StringComparer.Ordinal));
        Assert.Equal(new[] { "winter" }, Neiges.Conditions.Seasons);
        Assert.Empty(Book.BellOf("cloche_du_soir")!.Conditions.Seasons);   // pas de saisons dans l'Envers (26 novembre 2026)
        // Deux énigmes nouvelles (l'ordre des coups) et celle des cloches renversées de l'Envers ; trois gardiens.
        Assert.Equal(new[] { "puzzle.cloches_renversees", "puzzle.clochettes_des_druides", "puzzle.cordes_du_clocher_muet" },
            Book.Bells.SelectMany(b => b.Conditions.Requires).OrderBy(k => k, StringComparer.Ordinal));
        Assert.All(new[] { "cordes_du_clocher_muet", "clochettes_des_druides" }, id => Assert.Equal(("cloches", PuzzleKind.Sequence), (Book.PuzzleOf(id)!.Look, Book.PuzzleOf(id)!.PuzzleKind)));
        Assert.Equal(3, Book.Bells.Count(b => b.Guardian != null));
        // La salle cachée : un trésor qui requiert les sept, et rien d'autre ; le Cerf d'Aube à côté, aux hautes pierres ; le sifflet dedans.
        CrownsHall crowns = Book.Crowns!;
        Assert.Equal(Book.Bells.Select(b => b.Key).OrderBy(k => k, StringComparer.Ordinal), crowns.Hall.Conditions.Requires.OrderBy(k => k, StringComparer.Ordinal));
        Assert.Contains(crowns.Hall.Rewards.Items, i => i.Item == "item.sifflet_du_cerf_d_aube");
        ZoneDefinition vallons = Linked[0];
        Place high = vallons.Places.Single(p => p.Id == "hautes_pierres");
        Assert.True(high.Contains(crowns.Hall.Position) && high.Contains(crowns.Stag), "salle et Cerf aux hautes pierres");
        // Toutes les découvertes comptent pour le dernier rang et le titre « Enfant des Vallons ».
        Assert.Equal(Book.All.Count, Book.Ranks[^1].At);
        Assert.Equal(99, Book.All.Count);   // V3.24.8 : treize Échos et la tombe sans nom ; V3.24.5 : la pierre de l'orage ;   // V3.23.27 : le coffret et la stèle des saules dormants (82 avant)
    }

    [Fact]
    public void Hauts_faits_titres_chanson_du_colporteur_et_sifflet()
    {
        CollectionsBook c = CollectionsJsonReader.ReadFile(CollectionsJsonReader.PathIn(DataDirectory), Texts, ItemsCatalog).Book!;
        Exploit seven = c.Exploits.Single(e => e.Id == "exploit.v3241_sept_cloches");
        Exploit stag = c.Exploits.Single(e => e.Id == "exploit.v3241_cerf_d_aube");
        Assert.Equal((WorldSession.BellsFact, "title.v3241.sonneur_des_couronnes"), (seven.When.Facts.Single(), seven.Reward!.Title));
        Assert.Equal((WorldSession.StagFact, "title.v3241.cavalier_de_l_aube"), (stag.When.Facts.Single(), stag.Reward!.Title));
        Assert.Equal("Sonneur des Couronnes", Texts.Get(c.Titles.Single(t => t.Id == "title.v3241.sonneur_des_couronnes").Name));
        Assert.Equal("Cavalier de l'Aube", Texts.Get(c.Titles.Single(t => t.Id == "title.v3241.cavalier_de_l_aube").Name));
        // La chanson : sept couplets, un par cloche, vendue par Renart ; le sifflet, légendaire, ne s'empile pas.
        ReadableBook song = c.Books.Single(b => b.Id == "book.chanson_du_colporteur");
        Assert.Equal(7, song.Pages.Count);
        Assert.Contains(ShippedMerchants.Merchants.Single(m => m.Id == "merchant.renart").Offers, o => o.Item == song.Item && o.Always);
        ItemDefinition whistle = ItemsCatalog.Item("item.sifflet_du_cerf_d_aube");
        Assert.Equal((1, "Sifflet du Cerf d'Aube"), (whistle.Stack, whistle.Name));
        Assert.Equal("0.84.0-provisoire", Texts.ContentVersion);
    }

    [Fact]
    public void Version_1_encore_lue_sans_cloche_et_cloches_refusees_en_version_1()
    {
        ExplorationLoadResult v1 = Read(root =>
        {
            root["schemaVersion"] = 1;
            JsonObject d = root["data"]!.AsObject();
            d.Remove("bells");
            d.Remove("crowns");
            d.Remove("echoes");   // V3.24.8 : les Échos-souvenirs, en version 2 aussi, et la tombe sans nom qui requiert le treizième
            JsonArray t = d["treasures"]!.AsArray();
            t.Remove(t.Single(x => (string)x!["id"]! == "salle_des_sept_couronnes"));
            t.Remove(t.Single(x => (string)x!["id"]! == "tombe_sans_nom"));
            JsonArray p = d["puzzles"]!.AsArray();   // les énigmes du V3.24.1 sont des énigmes ordinaires : elles restent
            Assert.NotEmpty(p);
            d["ranks"]!.AsArray()[^1]!["at"] = 72;
        });
        Assert.True(v1.IsValid, v1.Report.ToString());
        Assert.Equal((1, 0), (v1.Book!.SchemaVersion, v1.Book.Bells.Count));
        Assert.Null(v1.Book.Crowns);
        ExplorationLoadResult early = Read(root => root["schemaVersion"] = 1);
        Assert.False(early.IsValid);
        Assert.Contains(early.Report.Errors, e => e.Path == "$.data.bells" && e.Code == ValidationCode.UnknownField);
        Assert.Contains(early.Report.Errors, e => e.Path == "$.data.crowns" && e.Code == ValidationCode.UnknownField);
    }

    private static JsonObject BellNode(JsonObject root, string id) => root["data"]!["bells"]!.AsArray().Single(b => (string)b!["id"]! == id)!.AsObject();

    public static IEnumerable<object[]> Refus() => new[]
    {
        R("note_en_double", root => BellNode(root, "cloche_des_vents")["tone"] = 0, "$.data.bells[4].tone", ValidationCode.DuplicateId),   // la cloche de Fer (note 0) vient après
        R("note_hors_bornes", root => BellNode(root, "cloche_des_vents")["tone"] = 7, "$.data.bells[2].tone", ValidationCode.OutOfRange),
        R("perche_trop_haute", root => BellNode(root, "cloche_des_vents")["perch"] = 13, "$.data.bells[2].perch", ValidationCode.OutOfRange),
        R("gardien_inconnu", root => BellNode(root, "cloche_des_vents")["guardian"] = "dragon", "$.data.bells[2].guardian", ValidationCode.UnknownReference),
        R("gardien_trop_loin", root => BellNode(root, "cloche_des_vents")["guardian"] = "loup1", "$.data.bells[2].guardian", ValidationCode.OutOfRange),
        R("cloche_dans_la_falaise", root => BellNode(root, "cloche_des_vents")["position"] = new JsonArray(590, 1085), "$.data.bells[2].position", ValidationCode.InvalidValue),
        R("texte_absent", root => BellNode(root, "cloche_des_vents")["text"] = "text.v3241.absent", "$.data.bells[2].text", ValidationCode.UnknownReference),
        R("cloche_requise_inconnue", root => BellNode(root, "cloche_des_vents")["when"] = new JsonObject { ["requires"] = new JsonArray("bell.inconnue") },
            "$.data.bells[2].when.requires[0]", ValidationCode.UnknownReference),
        R("trop_de_cloches", root => root["data"]!["bells"]!.AsArray().Add(JsonNode.Parse(BellNode(root, "cloche_des_vents").ToJsonString())), "$.data.bells", ValidationCode.LimitExceeded),
        R("salle_absente", root => root["data"]!.AsObject().Remove("crowns"), "$.data.crowns", ValidationCode.MissingField),
        R("salle_inconnue", root => root["data"]!["crowns"]!["hall"] = "coffre_inconnu", "$.data.crowns.hall", ValidationCode.UnknownReference),
        R("salle_qui_ne_requiert_pas_tout", root => root["data"]!["crowns"]!["hall"] = "coffre_de_la_lavandiere", "$.data.crowns.hall", ValidationCode.InvalidValue),
        R("cerf_trop_loin", root => root["data"]!["crowns"]!["stag"] = new JsonArray(60, -40), "$.data.crowns.stag", ValidationCode.OutOfRange),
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

    // --- Sauvegarde v42 ----------------------------------------------------------------------------------------------------

    private static string SaveText(SavedCharacter hero) => SaveJsonReader.Write(new WorldSave("zone.vallons", 0, 0, new[] { PlayerCharacters.PlacesKey }, hero));

    [Fact]
    public void Sauvegarde_v42_aller_retour_et_refus_avant_42()
    {
        SavedCharacter hero = Hero().WithExploration(SavedExploration.Empty.WithDone(Vents.Key).WithDone("puzzle.cloches_renversees")).WithMount(SaveValidator.StagMount);
        string text = SaveText(hero);
        Assert.Contains("\"mount\": \"mount.cerf_aube\"", text, StringComparison.Ordinal);
        Assert.Contains("\"bell.cloche_des_vents\"", text, StringComparison.Ordinal);
        SaveLoadResult reread = SaveJsonReader.Read(text);
        Assert.True(reread.IsValid, reread.Report.ToString());
        Assert.Equal(text, SaveJsonReader.Write(reread.Save!));   // aller-retour à l'identique
        Assert.Equal((SaveValidator.StagMount, true), (reread.Save!.Character!.Mount, reread.Save.Character.Exploration.Has(Vents.Key)));
        Assert.True(MiniJsonSchema.Load(Path.Combine(AppContext.BaseDirectory, "data", "schemas", "save.schema.json")).IsValid(System.Text.Json.JsonDocument.Parse(text).RootElement));
        // Avant 42 : le Cerf et les cloches sont inconnus, au chemin précis ; une v41 sans eux est lue et réécrite en v42.
        string v41 = text.Replace(SaveVersion.Current, "\"schemaVersion\": 41");
        SaveLoadResult early = SaveJsonReader.Read(v41);
        Assert.False(early.IsValid);
        Assert.Contains(early.Report.Errors, e => e.Path == "$.data.character.mount" && e.Code == ValidationCode.UnknownReference);
        Assert.Contains(early.Report.Errors, e => e.Path == "$.data.character.exploration.done[0]" && e.Code == ValidationCode.InvalidValue);
        string plain = SaveText(Hero().WithExploration(SavedExploration.Empty.WithDone("puzzle.cloches_renversees")).WithMount(PlayerCharacters.Horse))
            .Replace(SaveVersion.Current, "\"schemaVersion\": 41");
        SaveLoadResult old = SaveJsonReader.Read(plain);
        Assert.True(old.IsValid, old.Report.ToString());
        Assert.Contains(SaveVersion.Current, SaveJsonReader.Write(old.Save!), StringComparison.Ordinal);
        // Une clé de cloche mal formée reste refusée.
        Assert.Throws<ArgumentException>(() => new SavedExploration(new[] { "cloche.vents" }, Array.Empty<KeyValuePair<string, int>>()));
    }

    // --- Dans une session du monde ------------------------------------------------------------------------------------------

    /// <summary>Jour du monde en hiver (28 jours par saison : printemps, été, automne, hiver).</summary>
    private const long WinterDay = 90, SummerDay = 30;

    private static WorldSession At(double x, double z, SavedCharacter hero, long day = SummerDay, bool calm = true, Action<JsonObject>? scenario = null)
    {
        ZoneDefinition zone = Zone(x, z, root =>
        {
            if (calm) Calm(root, x, z);
            scenario?.Invoke(root);
        });
        var w = new WorldSession(new WorldSave("zone.vallons", WorldEventSchedule.TickAt(Clock, day * 24 * 60 + 12 * 60), 0, new[] { PlayerCharacters.PlacesKey }, hero), zone,
            ShippedData, Progression, ItemsCatalog, safePoint: "place_du_village");
        w.UseExploration(Book);
        w.Step();
        return w;
    }

    /// <summary>Les créatures à moins de 45 m emmenées dans la plaine de l'est (comme les tests du V3.19).</summary>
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

    private static SavedCharacter SixRung(string missing = "cloche_des_vents")
    {
        SavedExploration done = SavedExploration.Empty;
        foreach (Bell b in Book.Bells) if (b.Id != missing) done = done.WithDone(b.Key);
        return Hero().WithExploration(done);
    }

    [Fact]
    public void Cloche_sonnee_une_fois_puis_resonnee_sans_rien_changer()
    {
        WorldSession w = At(X(Vents.Position) + 1.2, Z(Vents.Position), Hero());
        Assert.Same(Vents, w.BellInReach);
        Assert.True(w.BellShown(Vents));
        Assert.Equal(0, w.BellsRung);
        (long xp, long money) = (w.Character.Xp, w.Character.Money);
        Assert.Equal(DiscoveryRefusal.None, w.RingBell(Vents.Id, out DiscoveryNotice? n));
        Assert.Equal((DiscoveryNoticeKind.BellRung, Vents.Key, Vents.Text), (n!.Kind, n.Key, n.Text));
        Assert.Equal((xp + Vents.Rewards.Xp, money + Vents.Rewards.Money, 1, true), (w.Character.Xp, w.Character.Money, w.BellsRung, w.Discovered(Vents.Key)));
        Assert.Equal(1, w.ExplorationCount(DiscoveryKind.Bell));
        Assert.False(w.CrownsAwake);
        // Resonnée : rien ne change (même personnage, aucune récompense), l'annonce dit seulement qu'elle sonne.
        SavedCharacter after = w.Character;
        Assert.Equal(DiscoveryRefusal.None, w.RingBell(Vents.Id, out DiscoveryNotice? again));
        Assert.Equal(DiscoveryNoticeKind.BellRerung, again!.Kind);
        Assert.Same(after, w.Character);
        Assert.Null(w.BellClueNearby);   // sonnée : plus d'indice
        // Inconnue, ou d'une autre zone : refusée.
        Assert.Equal(DiscoveryRefusal.Unknown, w.RingBell("cloche_inconnue", out _));
        Assert.Equal(DiscoveryRefusal.Unknown, w.RingBell("cloche_de_fer", out _));
    }

    [Fact]
    public void Hors_de_portee_indice_puis_refus_atomique()
    {
        WorldSession w = At(X(Vents.Position) + 8, Z(Vents.Position), Hero());
        Assert.Null(w.BellInReach);
        Assert.Equal(Vents.Clue, w.BellClueNearby);   // à moins de 15 m : le tintement
        SavedCharacter before = w.Character;
        Assert.Equal(DiscoveryRefusal.OutOfReach, w.RingBell(Vents.Id, out DiscoveryNotice? n));
        Assert.Null(n);
        Assert.Same(before, w.Character);
    }

    [Fact]
    public void Cloche_du_col_seulement_l_hiver_et_gardee_par_le_loup_d_hiver()
    {
        Bell b = Neiges;
        // L'été : la cloche n'est pas là (sous la neige seulement l'hiver).
        WorldSession summer = At(X(b.Position) + 1.2, Z(b.Position), Hero(), SummerDay);
        Assert.False(summer.BellShown(b));
        Assert.Null(summer.BellInReach);
        Assert.Equal(DiscoveryRefusal.Hidden, summer.RingBell(b.Id, out _));
        // L'hiver, le loup d'hiver à 14 m de la cloche : elle ne sonne pas ; rien ne change.
        WorldSession guarded = At(X(b.Position) + 1.2, Z(b.Position), Hero(), WinterDay, calm: false);
        Assert.True(guarded.BellShown(b));
        Assert.NotNull(guarded.GuardianOf(b));
        SavedCharacter before = guarded.Character;
        Assert.Equal(DiscoveryRefusal.GuardianNear, guarded.RingBell(b.Id, out DiscoveryNotice? none));
        Assert.Null(none);
        Assert.Same(before, guarded.Character);
        // Le gardien parti (emmené plus loin) : elle sonne.
        WorldSession free = At(X(b.Position) + 1.2, Z(b.Position), Hero(), WinterDay);
        Assert.Null(free.GuardianOf(b));
        Assert.Equal(DiscoveryRefusal.None, free.RingBell(b.Id, out _));
        Assert.True(free.Discovered(b.Key));
    }

    /// <summary>Le loup d'hiver du col posé à <paramref name="meters"/> m au sud de la cloche des Neiges (les autres créatures emmenées).</summary>
    private static WorldSession GuardianAt(double meters)
    {
        Bell b = Neiges;
        return At(X(b.Position) + 1.2, Z(b.Position), Hero(), WinterDay, scenario: root =>
        {
            foreach (JsonNode? c in root["data"]!["combatants"]!.AsArray())
                if ((string?)c?["id"] == b.Guardian) c!["position"] = new JsonArray(X(b.Position), Z(b.Position) - meters);   // au sud : la cloche est à 6 m du bord de son secteur au nord
        });
    }

    [Fact]
    public void Gardien_seulement_a_moins_de_20_m_de_sa_cloche()
    {
        // Relecture indépendante de la PR #401 : la règle documentée (là, vivant, à moins de 20 m de la cloche), de part et d'autre de la borne.
        Bell b = Neiges;
        Assert.Equal(20, ExplorationValidator.GuardianRadius);
        WorldSession near = GuardianAt(18);
        Assert.Equal(b.Guardian, near.GuardianOf(b));
        SavedCharacter before = near.Character;
        Assert.Equal(DiscoveryRefusal.GuardianNear, near.RingBell(b.Id, out DiscoveryNotice? none));
        Assert.Null(none);
        Assert.Same(before, near.Character);
        // À 25 m (hors des 20 m), le gardien ne garde plus : la cloche sonne, le loup est pourtant là, vivant.
        WorldSession far = GuardianAt(25);
        CombatantView wolf = far.Zone.Engine.View(b.Guardian!);
        Assert.True(wolf.IsPresent && !wolf.IsDead);
        Assert.Null(far.GuardianOf(b));
        Assert.Equal(DiscoveryRefusal.None, far.RingBell(b.Id, out _));
        Assert.True(far.Discovered(b.Key));
        // Absent (une cloche sans gardien) : jamais gardée.
        Assert.Null(far.GuardianOf(Vents));
    }

    [Fact]
    public void Cloche_des_racines_muette_tant_que_les_clochettes_n_ont_pas_sonne()
    {
        Bell b = Book.BellOf("cloche_des_racines")!;
        Puzzle chime = Book.PuzzleOf("clochettes_des_druides")!;
        WorldSession w = At(X(b.Position) + 1.2, Z(b.Position), Hero());
        Assert.True(w.BellShown(b));   // visible, mais muette
        SavedCharacter before = w.Character;
        Assert.Equal(DiscoveryRefusal.Silent, w.RingBell(b.Id, out DiscoveryNotice? none));
        Assert.Null(none);
        Assert.Same(before, w.Character);
        // Les clochettes dans l'ordre (le jour naît, meurt, la nuit veille, le jour renaît), puis la grande cloche.
        // Le tronc (7 m) est un obstacle : on en fait le tour par des points de passage.
        var route = new Dictionary<string, (double X, double Z)[]>
        {
            ["est"] = new[] { (-842.8, 787.0), (-842.8, 780.0) },
            ["ouest"] = new[] { (-842.8, 772.0), (-857.2, 772.0), (-857.2, 780.0) },
            ["sud"] = new[] { (-857.2, 774.5), (-848.8, 774.5) },
        };
        string at = "depart";
        foreach (int index in chime.Solution)
        {
            PuzzleElement e = chime.Elements[index];
            if (e.Id == "est" && at == "sud") WalkTo(w, -842.8, 774.5);
            foreach ((double x, double z) in route[e.Id].Skip(e.Id == "est" && at == "sud" ? 1 : 0)) WalkTo(w, x, z);
            Assert.Equal(DiscoveryRefusal.None, w.UsePuzzle(chime.Id, e.Id, out _, out _));
            at = e.Id;
        }
        Assert.True(w.Discovered(chime.Key));
        WalkTo(w, -842.8, 787);
        WalkTo(w, X(b.Position) + 1.2, Z(b.Position));
        Assert.Equal(DiscoveryRefusal.None, w.RingBell(b.Id, out _));
    }

    private static void WalkTo(WorldSession w, double x, double z)
    {
        CombatEngine e = w.Zone.Engine;
        for (int i = 0; i < 1600; i++)
        {
            GroundVector me = e.View(w.CombatantId).Position!.Value;
            double dx = x - X(me), dz = z - Z(me), d = Math.Sqrt(dx * dx + dz * dz);
            long now = e.CurrentTick * 50;
            if (d < 0.5)
            {
                e.Submit(new CombatCommand(now, w.CombatantId, CombatAction.Stop));
                w.Step();
                return;
            }
            e.Submit(new CombatCommand(now, w.CombatantId, new GroundVector(Fixed.FromRaw((long)(dx / d * 1e4)), Fixed.FromRaw((long)(dz / d * 1e4)))));
            w.Step();
        }
        throw new Xunit.Sdk.XunitException($"pas arrivé en ({x}, {z})");
    }

    [Fact]
    public void Septieme_cloche_reveille_le_Cerf_d_Aube_et_la_salle_le_donne()
    {
        WorldSession w = At(X(Vents.Position) + 1.2, Z(Vents.Position), SixRung());
        Assert.Equal(6, w.BellsRung);
        Assert.False(w.CrownsAwake);
        Assert.Equal(DiscoveryRefusal.None, w.RingBell(Vents.Id, out _));
        Assert.True(w.CrownsAwake);
        w.Step();
        DiscoveryNotice awake = Assert.Single(w.DiscoveryNotices, x => x.Kind == DiscoveryNoticeKind.CrownsAwakened);
        Assert.Equal((Book.Crowns!.Hall.Key, Book.Crowns.Text), (awake.Key, awake.Text));
        Assert.Contains(WorldSession.BellsFact, w.Save().Character!.Story.Facts);

        // Aux hautes pierres : la salle se montre (elle requiert les sept) ; l'ouvrir donne le sifflet, le Cerf d'Aube et son fait.
        CrownsHall crowns = Book.Crowns!;
        WorldSession hall = At(X(crowns.Hall.Position) + 1.2, Z(crowns.Hall.Position), w.Character);
        Assert.True(hall.TreasureShown(crowns.Hall));
        Assert.False(hall.OwnsStag);
        Assert.Equal(MountChoice.NotOwned, hall.ChooseMount(SaveValidator.StagMount));
        Assert.Equal(DiscoveryRefusal.None, hall.OpenTreasure(crowns.Hall.Id, out _));
        Assert.Equal((SaveValidator.StagMount, true, true), (hall.MountId, hall.OwnsStag, hall.HallOpened));
        Assert.Equal(1, hall.Inventory.Count("item.sifflet_du_cerf_d_aube"));
        hall.Step();
        Assert.Contains(hall.DiscoveryNotices, x => x.Kind == DiscoveryNoticeKind.StagTamed);
        SavedCharacter saved = hall.Save().Character!;
        Assert.Contains(WorldSession.StagFact, saved.Story.Facts);
        Assert.Equal(SaveValidator.StagMount, saved.Mount);
        // Le Cerf d'Aube va au pas du cheval (décision de Damien) : même monture pour le moteur.
        Assert.Equal(PlayerCharacters.MountOf(saved.WithMount(PlayerCharacters.Horse))!.Speed, PlayerCharacters.MountOf(saved)!.Speed);
        // Sans le cheval (quête du cheval pas faite), on ne le choisit pas ; le Cerf est déjà là.
        Assert.Equal((MountChoice.NotOwned, MountChoice.Already), (hall.ChooseMount(PlayerCharacters.Horse), hall.ChooseMount(SaveValidator.StagMount)));
        Assert.Equal(MountChoice.Unknown, hall.ChooseMount("mount.dragon"));
    }

    [Fact]
    public void Avec_le_cheval_on_choisit_qui_repond_au_sifflet()
    {
        CrownsHall crowns = Book.Crowns!;
        SavedExploration all = Book.Bells.Aggregate(SavedExploration.Empty, (s, b) => s.WithDone(b.Key)).WithDone(crowns.Hall.Key);
        // Le cheval gagné (la monture gardée le dit à l'histoire : fait du cheval, posé à la sauvegarde) ; il reste au personnage.
        SavedCharacter rider = Hero().WithExploration(all).WithMount(PlayerCharacters.Horse);
        rider = PlayerCharacters.GiveHorse(rider, rider.Story);
        Assert.Contains(PlayerCharacters.MountFact, rider.Story.Facts);
        WorldSession w = At(X(crowns.Hall.Position) + 1.2, Z(crowns.Hall.Position), rider);
        Assert.True(w.OwnsHorse && w.OwnsStag);
        Assert.Equal(MountChoice.None, w.ChooseMount(SaveValidator.StagMount));
        Assert.Equal(SaveValidator.StagMount, w.MountId);
        Assert.Equal(MountChoice.None, w.ChooseMount(PlayerCharacters.Horse));
        Assert.Equal(PlayerCharacters.Horse, w.MountId);
        // Le Cerf seul ne pose pas le fait du cheval : Achille proposera toujours d'aller chercher Brume.
        SavedCharacter stagOnly = Hero().WithMount(SaveValidator.StagMount);
        Assert.DoesNotContain(PlayerCharacters.MountFact, PlayerCharacters.GiveHorse(stagOnly, stagOnly.Story).Story.Facts);
    }

    [Fact]
    public void Salle_refusee_sac_plein_sans_rien_changer()
    {
        ItemDefinition filler = ItemsCatalog.Items.First(i => i.Stack == 1 && i.Slot is null && i.Id != "item.sifflet_du_cerf_d_aube");
        SavedExploration seven = Book.Bells.Aggregate(SavedExploration.Empty, (s, b) => s.WithDone(b.Key));
        SavedCharacter hero = Hero(0, Enumerable.Range(0, ItemsCatalog.InventorySize).Select(_ => new ItemStack(filler.Id, 1)).ToArray()).WithExploration(seven);
        CrownsHall crowns = Book.Crowns!;
        WorldSession w = At(X(crowns.Hall.Position) + 1.2, Z(crowns.Hall.Position), hero);
        SavedCharacter before = w.Character;
        int stacks = w.Inventory.Stacks.Count;
        Assert.Equal(DiscoveryRefusal.BagFull, w.OpenTreasure(crowns.Hall.Id, out DiscoveryNotice? n));
        Assert.Null(n);
        Assert.Same(before, w.Character);
        Assert.Equal((stacks, (string?)null, false), (w.Inventory.Stacks.Count, w.MountId, w.OwnsStag));
    }

    [Fact]
    public void Meme_jeu_meme_sauvegarde_octet_pour_octet()
    {
        string Play()
        {
            WorldSession w = At(X(Vents.Position) + 1.2, Z(Vents.Position), SixRung());
            Assert.Equal(DiscoveryRefusal.None, w.RingBell(Vents.Id, out _));
            for (int i = 0; i < 20; i++) w.Step();
            return SaveJsonReader.Write(w.Save());
        }
        Assert.Equal(Play(), Play());
    }

    // --- Affichage et aventure ---------------------------------------------------------------------------------------------

    [Fact]
    public void Chaque_cloche_a_son_son_pur_et_deterministe()
    {
        Assert.Equal(Enumerable.Range(0, 7).Select(ExplorationLooks.BellHertz), Enumerable.Range(0, 7).Select(ExplorationLooks.BellHertz).OrderBy(f => f));
        float[] low = ExplorationLooks.BellStrike(0), high = ExplorationLooks.BellStrike(6);
        Assert.Equal(low, ExplorationLooks.BellStrike(0));   // même note, mêmes échantillons
        Assert.NotEqual(low, high);
        Assert.Equal((int)(ExplorationLooks.BellSeconds * 22050), low.Length);
        Assert.InRange(low.Max(v => Math.Abs(v)), 0.84f, 0.86f);
        Assert.Equal(0f, low[0]);   // attaque sans clic
        Assert.Throws<ArgumentOutOfRangeException>(() => ExplorationLooks.BellHertz(7));
        Assert.Equal(90.0, ExplorationLooks.FacingYaw(0, 0, 5, 0));
        Assert.Equal(0.0, ExplorationLooks.FacingYaw(0, 0, 0, 5));
    }

    [Fact]
    public void Aventure_touche_d_action_son_carnet_et_marques()
    {
        string folder = Path.Combine(Path.GetTempPath(), "eds_v3241_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            EdS.Tools.Saves.EssaiSaveResult six = EdS.Tools.Saves.EssaiSave.Build(DataDirectory, ScenariosDirectory, EdS.Tools.Saves.EssaiSave.BellsSixPlace);
            string path = Path.Combine(folder, "essai.json");
            File.WriteAllText(path, six.Text);
            AdventureSession a = AdventureSession.Load(DataDirectory, ScenariosDirectory, path);
            a.Advance(0.1);
            Assert.Equal(6, a.World.BellsRung);
            // Un pas vers la cloche des Vents : la touche d'action la sonne, le son part (sa note), le carnet compte 7 sur 7.
            GroundVector bell = Vents.Position;
            for (int i = 0; i < 200 && a.World.BellInReach is null; i++)
            {
                GroundVector me = a.World.Zone.Engine.View(a.World.CombatantId).Position!.Value;
                a.Combat.SetMove(X(bell) - X(me), Z(bell) - Z(me));
                a.Advance(0.05);
            }
            a.Combat.SetMove(0, 0);
            Assert.NotNull(a.World.BellInReach);
            Assert.True(a.DiscoveryInReach);
            Assert.Equal("F : sonner la cloche (Cloche des Vents)", a.ExplorationHint);
            a.DrainMessages();
            Assert.True(a.InteractDiscovery());
            Assert.Equal((1, Vents.Tone), (a.BellStrikes, a.LastBellTone));
            var said = a.DrainMessages().ToList();
            Assert.Contains(said, l => l.Contains("Cloche de la Couronne des Vents sonnée : 7 sur 7.", StringComparison.Ordinal));
            a.Advance(0.2);
            Assert.Contains(a.DrainMessages(), l => l.Contains("le Cerf d'Aube t'attend aux hautes pierres", StringComparison.Ordinal));
            ExplorerJournal j = a.ExplorerNotes()!;
            Assert.Contains(j.Kinds, k => k.Label == "Cloches des Couronnes" && k.Done == 7 && k.Total == 7);
            Assert.Contains(a.ExplorationMarks(X(bell), Z(bell)), m => m.Key == "bell/cloche_des_vents" && m.Kind == ExplorationMarkKind.BellRung && m.Value == Vents.Tone);
            // Resonnée : un coup de plus, rien d'autre.
            Assert.Equal("F : sonner encore (Cloche des Vents)", a.ExplorationHint);
            Assert.True(a.InteractDiscovery());
            Assert.Equal(2, a.BellStrikes);
            // Aux hautes pierres (dessin seulement) : la salle et le Cerf d'Aube qui la regarde.
            CrownsHall crowns = Book.Crowns!;
            IReadOnlyList<ExplorationMark> marks = a.ExplorationMarks(X(crowns.Hall.Position), Z(crowns.Hall.Position));
            Assert.Contains(marks, m => m.Kind == ExplorationMarkKind.Hall && m.Value == 0);
            ExplorationMark stag = Assert.Single(marks, m => m.Kind == ExplorationMarkKind.Stag);
            Assert.Equal(ExplorationLooks.FacingYaw(X(crowns.Stag), Z(crowns.Stag), X(crowns.Hall.Position), Z(crowns.Hall.Position)), stag.Yaw);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
