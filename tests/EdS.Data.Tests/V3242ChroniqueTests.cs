using System.Text.Json.Nodes;
using EdS.Data.Chronicle;
using EdS.Data.Json;
using EdS.Data.Rebuilds;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.Data.Validation;
using EdS.Data.Zones;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.24.2 (« Les Vallons se souviennent de toi », décision de Damien du 19 décembre 2026) : formats et règles pures. Catalogue de la
/// chronique (<c>chronicle.json</c>, versions 1 et 2, validateur unique au chemin précis), sauvegarde v43 (chaînée après la 42 des cloches ; <c>character.chronicle</c>,
/// <c>rebuilds.*.since</c>, ancienne sauvegarde lue), chantiers en version 3 (<c>opensWith</c>, <c>selfDays</c>), zones en schéma 20
/// (<c>facts</c>, <c>notFacts</c>, <c>stronger</c> d'un événement), règles d'écriture de la chronique et de l'avance seule d'un chantier.
/// </summary>
[Trait("Category", "World")]
public class V3242ChroniqueTests
{
    private static string ChroniclePath => ChronicleJsonReader.PathIn(DataDirectory);

    private static readonly Lazy<ZoneDefinition> Vallons = new(() => V3242TestData.Vallons());

    private static ChronicleLoadResult ReadChronicle(Action<JsonObject>? edit = null)
    {
        JsonObject root = JsonNode.Parse(File.ReadAllText(ChroniclePath))!.AsObject();
        edit?.Invoke(root);
        return ChronicleJsonReader.Read(root.ToJsonString(), new[] { Vallons.Value }, V3242TestData.Texts, V3242TestData.Story.Value);
    }

    private static void AssertError(ChronicleLoadResult r, string path, ValidationCode code)
    {
        Assert.Null(r.Book);
        Assert.Contains(r.Report.Errors, e => e.Path == path && e.Code == code);
    }

    [Fact]
    public void Versions_des_formats()
    {
        Assert.Equal((48, 43, 42), (SaveValidator.CurrentSchemaVersion, SaveValidator.ChronicleSince, SaveValidator.BellsSince));   // chaînée après la 42 des cloches (PR #401)
        Assert.Equal((3, 256, 64), (ChronicleValidator.CurrentSchemaVersion, ChronicleValidator.MaxEntries, ChronicleValidator.MaxMarks));
        Assert.Equal((3, 2, 1), (RebuildValidator.CurrentSchemaVersion, RebuildValidator.Schema2, RebuildValidator.Schema1));
        Assert.Equal((21, 19), (ZoneValidator.CurrentSchemaVersion, ZoneValidator.RaresSchemaVersion));
    }

    [Fact]
    public void Catalogue_livre_valide()
    {
        ChronicleLoadResult r = ReadChronicle();
        Assert.True(r.IsValid, r.Report.ToString());
        ChronicleBook book = r.Book!;
        Assert.Equal("zone.vallons", book.Board.Zone);
        Assert.True(book.Entries.Count >= 50, $"{book.Entries.Count} entrées");
        Assert.Equal(book.Entries.Count, book.Entries.Select(e => e.Id).Distinct().Count());
        // Les verdicts du procès, la revanche, la tour : chacun a son entrée.
        foreach (string f in new[] { "fact.v323.machefer.exil", "fact.v323.machefer.parjure", "fact.v323.machefer.carriere", "fact.rare.brisaille.vaincu",
                     "fact.rebuild.tour_du_hameau.done", "fact.event.revanche_de_la_bande.repoussee", "fact.event.faille_du_seuil.refermee" })
            Assert.Contains(book.Entries, e => e.Fact == f);
        Assert.Equal(new[] { "feux_de_la_bande", "cairn_de_la_crete", "peau_du_loup_blanc", "banc_des_noces", "fers_de_la_guilde" }, book.Marks.Select(m => m.Id));
        // Chaque texte est connu, chaque quête aussi (le validateur le vérifie : ici, la forme du texte d'une ligne).
        Assert.All(book.Entries, e => Assert.True(V3242TestData.Texts.Has(e.Text), e.Text));
    }

    [Fact]
    public void Catalogue_refuse_au_chemin_precis()
    {
        AssertError(ReadChronicle(r => r["schemaVersion"] = 4), "$.schemaVersion", ValidationCode.UnsupportedSchemaVersion);
        AssertError(ReadChronicle(r => r["data"]!["board"]!["zone"] = "zone.nulle_part"), "$.data.board.zone", ValidationCode.UnknownReference);
        AssertError(ReadChronicle(r => r["data"]!["board"]!["facing"] = new JsonArray(0, 0)), "$.data.board.facing", ValidationCode.OutOfRange);
        AssertError(ReadChronicle(r => r["data"]!["board"]!["at"] = new JsonArray(5000, 0)), "$.data.board.at", ValidationCode.OutOfRange);
        AssertError(ReadChronicle(r => r["data"]!["entries"]![1]!["id"] = (string)r["data"]!["entries"]![0]!["id"]!), "$.data.entries[1].id", ValidationCode.DuplicateId);
        AssertError(ReadChronicle(r => r["data"]!["entries"]![0]!["fact"] = "fact.x"), "$.data.entries[0]", ValidationCode.InvalidValue);   // quête et fait
        AssertError(ReadChronicle(r => r["data"]!["entries"]![0]!["quest"] = "quest.inconnue"), "$.data.entries[0].quest", ValidationCode.UnknownReference);
        AssertError(ReadChronicle(r => r["data"]!["entries"]![1]!["fact"] = "mauvais"), "$.data.entries[1].fact", ValidationCode.InvalidValue);
        AssertError(ReadChronicle(r => r["data"]!["entries"]![1]!["text"] = "text.v3242.absent"), "$.data.entries[1].text", ValidationCode.UnknownReference);
        AssertError(ReadChronicle(r => r["data"]!["entries"] = new JsonArray()), "$.data.entries", ValidationCode.OutOfRange);
        AssertError(ReadChronicle(r => r["data"]!["marks"]![0]!["look"] = "statue"), "$.data.marks[0].look", ValidationCode.InvalidValue);
        AssertError(ReadChronicle(r => r["data"]!["marks"]![0]!["zone"] = "zone.nulle_part"), "$.data.marks[0].zone", ValidationCode.UnknownReference);
        AssertError(ReadChronicle(r => { r["data"]!["marks"]![1]!.AsObject().Remove("facts"); }), "$.data.marks[1]", ValidationCode.InvalidValue);
        AssertError(ReadChronicle(r => r["data"]!["marks"]![0]!["notFacts"] = new JsonArray("fact.v323.machefer.verdict")), "$.data.marks[0].notFacts", ValidationCode.InvalidValue);
        AssertError(ReadChronicle(r => r["data"]!["marks"]![2]!["quests"] = new JsonArray("quest.inconnue")), "$.data.marks[2].quests[0]", ValidationCode.UnknownReference);
        AssertError(ReadChronicle(r => r["data"]!["bonus"] = 1), "$.data.bonus", ValidationCode.UnknownField);
    }

    // --- Règles pures ----------------------------------------------------------------------------------------------------------

    private static ChronicleBook Book => ReadChronicle().Book!;

    [Fact]
    public void Ecriture_rebatie_sans_jour_puis_datee_dans_l_ordre_du_catalogue()
    {
        ChronicleBook book = Book;
        var facts = new HashSet<string> { "fact.chef.vaincu", "fact.croc_gris.vaincu" };
        var quests = new HashSet<string> { "quest.traces_sous_le_moulin" };
        // Chronique jamais tenue (partie d'avant la V3.24.2) : ce qui est déjà fait est écrit sans jour.
        SavedChronicle first = ChronicleRules.Write(SavedChronicle.Empty, book, 12, facts.Contains, quests.Contains, out IReadOnlyList<ChronicleEntry> w1);
        Assert.Equal(12, first.Since);
        Assert.Equal(new[] { "ch1_moulin", "gardien_du_seuil", "croc_gris" }, first.Entries.Select(e => e.Id));
        Assert.All(first.Entries, e => Assert.Null(e.Day));
        Assert.Equal(3, w1.Count);
        // Rien de neuf : la même chronique (aucune écriture, aucune allocation de plus).
        Assert.Same(first, ChronicleRules.Write(first, book, 13, facts.Contains, quests.Contains, out IReadOnlyList<ChronicleEntry> none));
        Assert.Empty(none);
        // Deux exploits au même tick : datés, dans l'ordre du catalogue (pas celui où ils ont été appris).
        facts.Add("fact.v323.machefer.exil");
        facts.Add("fact.chef_des_bandits.vaincu");
        SavedChronicle second = ChronicleRules.Write(first, book, 41, facts.Contains, quests.Contains, out IReadOnlyList<ChronicleEntry> w2);
        Assert.Equal(new[] { "chef_des_bandits", "machefer_exil" }, w2.Select(e => e.Id));
        Assert.Equal(new long?[] { null, null, null, 41, 41 }, second.Entries.Select(e => e.Day));
        // Mêmes entrées, même résultat (déterminisme) ; une entrée n'est jamais écrite deux fois.
        SavedChronicle again = ChronicleRules.Write(first, book, 41, facts.Contains, quests.Contains, out _);
        Assert.Equal(second.Entries.Select(e => (e.Id, e.Day)), again.Entries.Select(e => (e.Id, e.Day)));
        Assert.Same(second, ChronicleRules.Write(second, book, 50, facts.Contains, quests.Contains, out _));
        // Un monde en retard (jour plus ancien que la dernière entrée) : le jour de la dernière, jamais un recul.
        facts.Add("fact.event.faille_du_seuil.refermee");
        SavedChronicle late = ChronicleRules.Write(second, book, 30, facts.Contains, quests.Contains, out _);
        Assert.Equal(41, late.Entries[^1].Day);
    }

    [Fact]
    public void Personnage_neuf_chronique_commencee_vide_puis_datee()
    {
        ChronicleBook book = Book;
        var facts = new HashSet<string>();
        SavedChronicle started = ChronicleRules.Write(SavedChronicle.Empty, book, 0, facts.Contains, _ => false, out _);
        Assert.Equal(0, started.Since);
        Assert.Empty(started.Entries);
        Assert.False(started.IsEmpty);
        facts.Add("fact.chef.vaincu");
        SavedChronicle next = ChronicleRules.Write(started, book, 3, facts.Contains, _ => false, out _);
        Assert.Equal(3, Assert.Single(next.Entries).Day);
    }

    [Fact]
    public void Chronique_bornee_et_formes_refusees()
    {
        // Pleine : les entrées suivantes attendent, sans exception.
        var full = new SavedChronicle(0, Enumerable.Range(0, SavedChronicle.MaxEntries).Select(i => new SavedChronicleEntry("vieux_" + i, i)));
        Assert.Same(full, ChronicleRules.Write(full, Book, 300, _ => true, _ => true, out IReadOnlyList<ChronicleEntry> w));
        Assert.Empty(w);
        Assert.Throws<ArgumentException>(() => new SavedChronicle(0, full.Entries.Append(new SavedChronicleEntry("de_trop", 300))));
        Assert.Throws<ArgumentException>(() => new SavedChronicle(0, new[] { new SavedChronicleEntry("a", 1), new SavedChronicleEntry("a", 2) }));
        Assert.Throws<ArgumentException>(() => new SavedChronicle(0, new[] { new SavedChronicleEntry("a", 1), new SavedChronicleEntry("b", null) }));
        Assert.Throws<ArgumentException>(() => new SavedChronicle(0, new[] { new SavedChronicleEntry("a", 5), new SavedChronicleEntry("b", 4) }));
        Assert.Throws<ArgumentException>(() => new SavedChronicle(10, new[] { new SavedChronicleEntry("a", 9) }));
        Assert.Throws<ArgumentException>(() => new SavedChronicle(null, new[] { new SavedChronicleEntry("a", 9) }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SavedChronicleEntry("a", SavedEvent.MaxDay + 1));
        Assert.Throws<ArgumentException>(() => new SavedChronicleEntry("A majuscule", 1));
    }

    [Fact]
    public void Traces_selon_les_faits_et_les_quetes()
    {
        ChronicleBook book = Book;
        IReadOnlyList<string> Shown(params string[] known) =>
            ChronicleRules.MarksShown(book, "zone.vallons", known.Contains, q => known.Contains(q)).Select(m => m.Id).ToList();
        Assert.Empty(Shown());
        Assert.Equal(new[] { "feux_de_la_bande" }, Shown("fact.v323.machefer.verdict", "fact.v323.machefer.carriere"));
        Assert.Empty(Shown("fact.v323.machefer.verdict", "fact.v323.machefer.exil"));   // exilé : pas de revanche
        Assert.Equal(new[] { "cairn_de_la_crete" }, Shown("fact.v323.machefer.verdict", "fact.rare.brisaille.vaincu"));
        Assert.Equal(new[] { "peau_du_loup_blanc" }, Shown("quest.bete_blanche", "fact.ch4.deserteur.livre"));
        Assert.Empty(ChronicleRules.MarksShown(book, "zone.boulangerie", _ => true, _ => true));   // aucune trace hors de sa zone
    }

    // --- Sauvegarde v43 --------------------------------------------------------------------------------------------------------

    private static string SaveText(SavedCharacter c) => SaveJsonReader.Write(new WorldSave("zone.vallons", 0, 0, new[] { PlayerCharacters.PlacesKey }, c));

    private static SavedCharacter Hero => V11TestData.Hero(0);

    [Fact]
    public void Sauvegarde_v43_aller_retour()
    {
        var chronicle = new SavedChronicle(3, new[] { new SavedChronicleEntry("ch1_moulin", null), new SavedChronicleEntry("machefer_exil", 41) });
        var rebuilds = new SavedRebuilds(new[] { new SavedRebuild("tour_du_hameau", 1, null, false, 42), new SavedRebuild("hameau", 0, new[] { new KeyValuePair<string, long>("or", 5) }) });
        SavedCharacter c = Hero.WithChronicle(chronicle).WithRebuilds(rebuilds);
        string text = SaveText(c);
        Assert.Contains("\"chronicle\": {\"since\": 3, \"entries\": [{\"id\": \"ch1_moulin\"}, {\"id\": \"machefer_exil\", \"day\": 41}]}", text);
        Assert.Contains("\"tour_du_hameau\": {\"stage\": 1, \"given\": {}, \"since\": 42}", text);
        SaveLoadResult back = SaveJsonReader.Read(text);
        Assert.True(back.IsValid, back.Report.ToString());
        SavedCharacter read = back.Save!.Character!;
        Assert.Equal(chronicle.Entries.Select(e => (e.Id, e.Day)), read.Chronicle.Entries.Select(e => (e.Id, e.Day)));
        Assert.Equal(3, read.Chronicle.Since);
        Assert.Equal(42, read.Rebuilds.Of("tour_du_hameau")!.Since);
        Assert.Equal(text, SaveJsonReader.Write(back.Save));   // écriture canonique, octet pour octet
        // Sans chronique, ou tenue mais encore sans entrée : le champ est absent (elle recommence au tick suivant).
        Assert.DoesNotContain("\"chronicle\"", SaveText(Hero));
        Assert.DoesNotContain("\"chronicle\"", SaveText(Hero.WithChronicle(new SavedChronicle(5, Array.Empty<SavedChronicleEntry>()))));
    }

    /// <summary>
    /// Relecture indépendante de la PR #403 : chaque « With… » du personnage garde sa chronique (WithArena l'oubliait : la chronique
    /// repartait vide à la première épreuve de l'arène). Par réflexion, pour attraper aussi les « With… » à venir : chaque paramètre reçoit la
    /// valeur actuelle de la propriété du même nom (ou sa valeur par défaut).
    /// </summary>
    [Fact]
    public void Chaque_With_du_personnage_garde_sa_chronique()
    {
        var chronicle = new SavedChronicle(3, new[] { new SavedChronicleEntry("ch1_moulin", null), new SavedChronicleEntry("machefer_exil", 41) });
        SavedCharacter c = Hero.WithChronicle(chronicle);
        var properties = typeof(SavedCharacter).GetProperties().ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);
        var aliases = new Dictionary<string, string>(StringComparer.Ordinal) { ["worn"] = nameof(SavedCharacter.EquipmentInstances) };
        var methods = typeof(SavedCharacter).GetMethods().Where(m => m.Name.StartsWith("With", StringComparison.Ordinal) && m.ReturnType == typeof(SavedCharacter)
            && m.Name != nameof(SavedCharacter.WithChronicle)).ToList();
        Assert.True(methods.Count >= 29, $"{methods.Count} méthodes With… trouvées");
        foreach (System.Reflection.MethodInfo m in methods)
        {
            object?[] args = m.GetParameters().Select(p =>
            {
                string name = aliases.TryGetValue(p.Name!, out string? alias) ? alias : p.Name!;
                if (properties.TryGetValue(name, out System.Reflection.PropertyInfo? prop) && p.ParameterType.IsAssignableFrom(prop.PropertyType)) return prop.GetValue(c);
                if (p.HasDefaultValue) return p.DefaultValue;
                return p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null;
            }).ToArray();
            var after = (SavedCharacter)m.Invoke(c, args)!;
            Assert.True(ReferenceEquals(chronicle, after.Chronicle), $"{m.Name}({string.Join(", ", m.GetParameters().Select(p => p.ParameterType.Name))}) perd la chronique");
        }
    }

    [Fact]
    public void Chronique_commencee_sans_entree_non_ecrite_et_relue_jamais_tenue()
    {
        // Écart voulu avec IsEmpty (documenté) : « since » seul n'est pas écrit ; relue, la chronique n'est pas tenue et se rebâtit au tick.
        SavedCharacter c = Hero.WithChronicle(new SavedChronicle(5, Array.Empty<SavedChronicleEntry>()));
        Assert.False(c.Chronicle.IsEmpty);
        SaveLoadResult back = SaveJsonReader.Read(SaveText(c));
        Assert.True(back.IsValid, back.Report.ToString());
        Assert.True(back.Save!.Character!.Chronicle.IsEmpty);
        // Un champ « since » seul, écrit à la main, est lu tel quel (forme valide).
        string text = SaveText(Hero.WithChronicle(new SavedChronicle(3, new[] { new SavedChronicleEntry("ch1_moulin", null) })))
            .Replace("\"chronicle\": {\"since\": 3, \"entries\": [{\"id\": \"ch1_moulin\"}]}", "\"chronicle\": {\"since\": 3}");
        SaveLoadResult since = SaveJsonReader.Read(text);
        Assert.True(since.IsValid, since.Report.ToString());
        Assert.Equal((3L, 0), (since.Save!.Character!.Chronicle.Since!.Value, since.Save.Character.Chronicle.Entries.Count));
    }

    [Fact]
    public void Ancienne_sauvegarde_lue_et_champs_nouveaux_refuses_avant_43()
    {
        string plain = SaveText(Hero);
        SaveLoadResult v42 = SaveJsonReader.Read(plain.Replace(SaveVersion.Current, "\"schemaVersion\": 42"));   // la 42 des cloches
        Assert.True(v42.IsValid, v42.Report.ToString());
        Assert.True(v42.Save!.Character!.Chronicle.IsEmpty);   // jamais tenue : elle sera rebâtie au premier tick
        string with = SaveText(Hero.WithChronicle(new SavedChronicle(3, new[] { new SavedChronicleEntry("ch1_moulin", null) }))
            .WithRebuilds(new SavedRebuilds(new[] { new SavedRebuild("tour_du_hameau", 0, null, false, 4) })));
        SaveLoadResult refused = SaveJsonReader.Read(with.Replace(SaveVersion.Current, "\"schemaVersion\": 42"));
        Assert.Contains(refused.Report.Errors, e => e.Path == "$.data.character.chronicle" && e.Code == ValidationCode.UnknownField);
        Assert.Contains(refused.Report.Errors, e => e.Path == "$.data.character.rebuilds.tour_du_hameau.since" && e.Code == ValidationCode.UnknownField);
        Assert.Null(refused.Save);
        // Version 41 et 33 (la plus ancienne des migrations suivies) : lues, mises à jour.
        Assert.True(SaveJsonReader.Read(plain.Replace(SaveVersion.Current, "\"schemaVersion\": 41")).IsValid);
        SaveLoadResult v33 = SaveJsonReader.Read(plain.Replace(SaveVersion.Current, "\"schemaVersion\": 33"));
        Assert.True(v33.IsValid, v33.Report.ToString());
    }

    [Theory]
    [InlineData("\"chronicle\": {}", "$.data.character.chronicle", ValidationCode.InvalidValue)]
    [InlineData("\"chronicle\": {\"since\": 3, \"entries\": [{\"day\": 4}]}", "$.data.character.chronicle.entries[0].id", ValidationCode.MissingField)]
    [InlineData("\"chronicle\": {\"since\": 3, \"entries\": [{\"id\": \"a\", \"day\": 2}]}", "$.data.character.chronicle", ValidationCode.InvalidValue)]
    [InlineData("\"chronicle\": {\"since\": 3, \"entries\": [{\"id\": \"a\", \"jour\": 2}]}", "$.data.character.chronicle.entries[0].jour", ValidationCode.UnknownField)]
    [InlineData("\"chronicle\": {\"since\": -1}", "$.data.character.chronicle", ValidationCode.InvalidValue)]
    public void Chronique_sauvee_refusee_au_chemin_precis(string chronicle, string path, ValidationCode code)
    {
        string text = SaveText(Hero.WithChronicle(new SavedChronicle(3, new[] { new SavedChronicleEntry("ch1_moulin", null) })))
            .Replace("\"chronicle\": {\"since\": 3, \"entries\": [{\"id\": \"ch1_moulin\"}]}", chronicle);
        SaveLoadResult r = SaveJsonReader.Read(text);
        Assert.Null(r.Save);
        Assert.Contains(r.Report.Errors, e => e.Path == path && e.Code == code);
    }

    [Fact]
    public void Chantier_qui_avance_seul_peut_etre_vide_mais_pas_reconstruit_avec_un_jour()
    {
        Assert.Throws<ArgumentException>(() => new SavedRebuild("tour", 0));   // ruine : absent
        Assert.Equal(7, new SavedRebuild("tour", 0, null, false, 7).Since);
        Assert.Throws<ArgumentException>(() => new SavedRebuild("tour", 3, null, true, 7));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SavedRebuild("tour", 0, null, false, -1));
    }

    // --- Chantiers en version 3 ------------------------------------------------------------------------------------------------

    private static RebuildLoadResult ReadRebuilds(Action<JsonObject>? edit = null)
    {
        JsonObject root = JsonNode.Parse(File.ReadAllText(RebuildJsonReader.PathIn(DataDirectory)))!.AsObject();
        edit?.Invoke(root);
        return RebuildJsonReader.Read(root.ToJsonString(), Vallons.Value, V11TestData.ItemsCatalog, V3242TestData.Story.Value);
    }

    private static JsonObject Tour(JsonObject root) => root["data"]!["sites"]!.AsArray().Single(s => (string)s!["id"]! == "tour_du_hameau")!.AsObject();

    [Fact]
    public void Chantiers_version_3_ouverts_par_un_fait()
    {
        RebuildLoadResult r = ReadRebuilds();
        Assert.True(r.IsValid, r.Report.ToString());
        RebuildSite tour = r.Book!.Of("tour_du_hameau")!;
        Assert.Equal(("fact.v323.machefer.exil", 1, 3), (tour.OpensWith, tour.SelfDays, tour.Stages.Count));
        Assert.Equal(new[] { "npc.v3242.guetteur_hameau" }, tour.RebuiltNpcs);
        Assert.All(r.Book.Sites.Where(s => s.Id != "tour_du_hameau"), s => Assert.Null(s.OpensWith));
        int index = r.Book.Sites.ToList().IndexOf(tour);
        string p = $"$.data.sites[{index}]";
        RebuildLoadResult v2 = ReadRebuilds(root => root["schemaVersion"] = 2);
        Assert.Contains(v2.Report.Errors, e => e.Path == p + ".opensWith" && e.Code == ValidationCode.UnknownField);
        Assert.Contains(v2.Report.Errors, e => e.Path == p + ".selfDays" && e.Code == ValidationCode.UnknownField);
        Assert.Contains(ReadRebuilds(root => Tour(root).Remove("opensWith")).Report.Errors, e => e.Path == p + ".selfDays" && e.Code == ValidationCode.InvalidValue);
        Assert.Contains(ReadRebuilds(root => Tour(root)["selfDays"] = 0).Report.Errors, e => e.Path == p + ".selfDays" && e.Code == ValidationCode.OutOfRange);
        Assert.Contains(ReadRebuilds(root => Tour(root)["opensWith"] = "exil").Report.Errors, e => e.Path == p + ".opensWith" && e.Code == ValidationCode.InvalidValue);
        Assert.Contains(ReadRebuilds(root => Tour(root)["opensWith"] = "fact.rebuild.tour_du_hameau.done").Report.Errors, e => e.Path == p + ".opensWith");
        // La version 2 sans eux reste lue.
        RebuildLoadResult old = ReadRebuilds(root =>
        {
            root["schemaVersion"] = 2;
            root["data"]!["sites"]!.AsArray().Remove(Tour(root));
        });
        Assert.True(old.IsValid, old.Report.ToString());
    }

    [Fact]
    public void Avance_seule_d_un_palier_par_jour_et_rattrapage()
    {
        RebuildSite tour = ReadRebuilds().Book!.Of("tour_du_hameau")!;
        bool exil = false;
        bool Knows(string f) => exil && f == "fact.v323.machefer.exil";
        // Fermé : rien.
        Assert.Null(RebuildRules.Advance(null, tour, 5, Knows, out bool opened, out var finished));
        Assert.False(opened);
        Assert.False(RebuildRules.IsOpen(tour, Knows));
        exil = true;
        // Ouvert : le chantier commence ce jour-là, à vide (échafaudages).
        SavedRebuild open = RebuildRules.Advance(null, tour, 5, Knows, out opened, out finished)!;
        Assert.True(opened);
        Assert.Empty(finished);
        Assert.Equal((0, 5L, false), (open.Stage, open.Since!.Value, open.Done));
        Assert.Same(open, RebuildRules.Advance(open, tour, 5, Knows, out _, out _));
        // Un jour plus tard : un palier ; trois jours d'absence : tout rattrapé, jamais plus que le dernier.
        SavedRebuild one = RebuildRules.Advance(open, tour, 6, Knows, out _, out finished)!;
        Assert.Equal((1, 6L), (one.Stage, one.Since!.Value));
        Assert.Equal(new[] { "fondations" }, finished.Select(s => s.Id));
        SavedRebuild done = RebuildRules.Advance(one, tour, 40, Knows, out _, out finished)!;
        Assert.True(done.Done);
        Assert.Null(done.Since);
        Assert.Equal(new[] { "charpente", "guet" }, finished.Select(s => s.Id));
        Assert.Same(done, RebuildRules.Advance(done, tour, 99, Knows, out _, out _));
        // Un apport qui finit un palier : le suivant compte du jour de l'apport ; sinon le jour reste.
        SavedRebuild given = RebuildRules.Give(open, tour, "pierre", 10, _ => false, out _);
        Assert.Equal(5L, RebuildRules.KeepDay(open, given, tour, 9).Since);
        SavedRebuild paid = RebuildRules.Give(given, tour, "or", 800, _ => false, out finished);
        Assert.Single(finished);
        Assert.Equal((1, 9L), (RebuildRules.KeepDay(given, paid, tour, 9).Stage, RebuildRules.KeepDay(given, paid, tour, 9).Since!.Value));
    }

    // --- Zones en schéma 20 ----------------------------------------------------------------------------------------------------

    [Fact]
    public void Evenement_conditionne_aux_faits_schema_20()
    {
        WorldEventDefinition revanche = Vallons.Value.Events.Single(e => e.Id == "revanche_de_la_bande");
        Assert.Equal(new[] { "fact.v323.machefer.verdict" }, revanche.Facts);
        Assert.Equal(new[] { "fact.v323.machefer.exil", "fact.rare.brisaille.vaincu" }, revanche.NotFacts);
        Assert.Equal(("fact.v323.machefer.parjure", 125), (revanche.StrongerFact, revanche.StrongerPercent));
        Assert.Empty(Vallons.Value.Events.Single(e => e.Id == "attaque_hameau").Facts);
        string path = "$.data.events[" + V3242TestData.EventIndex("revanche_de_la_bande") + "]";
        V3242TestData.AssertZoneError(r => r["schemaVersion"] = 19, path + ".facts", ValidationCode.UnknownField);
        V3242TestData.AssertZoneError(r => V3242TestData.Event(r, "revanche_de_la_bande")["stronger"]!["percent"] = 100, path + ".stronger.percent", ValidationCode.OutOfRange);
        V3242TestData.AssertZoneError(r => V3242TestData.Event(r, "revanche_de_la_bande")["notFacts"] = new JsonArray("fact.v323.machefer.verdict"), path + ".notFacts", ValidationCode.InvalidValue);
        V3242TestData.AssertZoneError(r => V3242TestData.Event(r, "revanche_de_la_bande")["facts"] = new JsonArray(), path + ".facts", ValidationCode.OutOfRange);
        V3242TestData.AssertZoneError(r => V3242TestData.Event(r, "revanche_de_la_bande")["facts"] = new JsonArray("verdict"), path + ".facts[0]", ValidationCode.InvalidValue);
    }
}
