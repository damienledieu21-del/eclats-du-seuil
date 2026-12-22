using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Validation;
using EdS.Data.Zones;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23.11 (décision de Damien du 15 décembre 2026, « Oui ajoute la ») : sauvegarde en version 40 avec une place exacte de reprise
/// facultative (<c>resume.position</c> : place et regard). Lecture de la version 39 par migration (sans place : au point sûr, comme avant) ;
/// un seul validateur, refus atomiques aux chemins précis ; une place hors de la zone, dans un obstacle ou occupée ramène au point sûr.
/// Décision de Damien du 15 décembre 2026 (« Oui, place exacte », qui remplace la reprise au seul dernier point sûr du 13 novembre 2026) : le
/// jeu écrit la place et le regard à chaque sauvegarde quand reprendre là est sûr (pas en combat, ni tombé, ni dans une manche de l'arène, ni
/// près d'un piège armé) ; sinon le point sûr seul.
/// </summary>
[Trait("Category", "World")]
public class V32311PlaceDeRepriseTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v32311_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private static readonly string Fixtures = Path.Combine(AppContext.BaseDirectory, "Fixtures");

    private static GroundVector At(double x, double z) => new GroundVector(Fixed.Parse(x.ToString(System.Globalization.CultureInfo.InvariantCulture)),
        Fixed.Parse(z.ToString(System.Globalization.CultureInfo.InvariantCulture)));

    private static string Text(string resume, int version = SaveValidator.CurrentSchemaVersion) =>
        "{\n  \"schemaVersion\": " + version + ",\n  \"kind\": \"save\",\n  \"contentVersion\": \"0.1.0-provisoire\",\n  \"data\": {\n"
        + "    \"zone\": \"zone.vallons\",\n    \"worldTick\": 1200,\n    \"sessions\": 3,\n    \"character\": null,\n" + resume
        + "    \"consumed\": []\n  }\n}\n";

    private static string Resume(string position) => "    \"resume\": { \"safePoint\": \"place_du_village\", \"sector\": \"s07_06\", \"position\": " + position + " },\n";

    // --- Format (version 40) -------------------------------------------------------------------------------------------------

    [Fact]
    public void Version_40_place_exacte_ecrite_relue_canonique_et_schema()
    {
        Assert.Equal((48, 40, 19), (SaveValidator.CurrentSchemaVersion, SaveValidator.ResumePositionSince, SaveValidator.ResumeSince));   // V3.23.12 : 41
        var spot = new SavedResumePosition(At(-7.5, -11.25), At(1, -0.4142));
        var save = new WorldSave("zone.vallons", 1200, 3, Array.Empty<string>(), null, false, null, new SavedResume("place_du_village", "s07_06", spot));
        string written = SaveJsonReader.Write(save);
        Assert.Contains("    \"resume\": {\n      \"safePoint\": \"place_du_village\",\n      \"sector\": \"s07_06\",\n"
            + "      \"position\": { \"at\": [-7.5, -11.25], \"facing\": [1, -0.4142] }\n    },\n", written, StringComparison.Ordinal);
        SaveLoadResult read = SaveJsonReader.Read(written);
        Assert.True(read.IsValid, read.Report.ToString());
        Assert.False(read.Save!.Migrated);
        Assert.Equal(spot, read.Save.Resume!.Position);
        Assert.Equal(written, SaveJsonReader.Write(read.Save));
        MiniJsonSchema schema = MiniJsonSchema.Load(Path.Combine(AppContext.BaseDirectory, "data", "schemas", "save.schema.json"));
        Assert.True(schema.IsValid(System.Text.Json.JsonDocument.Parse(written).RootElement));
        Assert.False(schema.IsValid(System.Text.Json.JsonDocument.Parse(written.Replace("\"facing\": [1, -0.4142]", "\"facing\": [1.5, 0]", StringComparison.Ordinal)).RootElement));
        Assert.False(schema.IsValid(System.Text.Json.JsonDocument.Parse(written.Replace("\"at\": [-7.5, -11.25]", "\"at\": [-7.5]", StringComparison.Ordinal)).RootElement));
        // Sans place : rien n'est écrit (forme de la version 19), et WithPosition(null) la retire.
        string plain = SaveJsonReader.Write(save.WithResume(save.Resume!.WithPosition(null)));
        Assert.DoesNotContain("position", plain, StringComparison.Ordinal);
        Assert.Null(SaveJsonReader.Read(plain).Save!.Resume!.Position);
        // Bornes : ±4 096 m exactement, regard aux bornes [−1, 1].
        Assert.True(SaveJsonReader.Read(Text(Resume("{ \"at\": [4096, -4096], \"facing\": [-1, 1] }"))).IsValid);
        Assert.True(SaveJsonReader.Read(Text(Resume("{ \"at\": [0.0001, 0], \"facing\": [0, -0.0001] }"))).IsValid);
    }

    [Fact]
    public void Version_39_lue_par_migration_sans_place_et_place_inconnue_avant_40()
    {
        // Une sauvegarde de version 39 se lit telle quelle (reprise au point sûr) et se réécrit en 40.
        SaveLoadResult old = SaveJsonReader.Read(Text("    \"resume\": { \"safePoint\": \"place_du_village\", \"sector\": \"s07_06\" },\n", 39));
        Assert.True(old.IsValid, old.Report.ToString());
        Assert.True(old.Save!.Migrated);
        Assert.Null(old.Save.Resume!.Position);
        Assert.Contains(SaveVersion.Current, SaveJsonReader.Write(old.Save), StringComparison.Ordinal);
        // La place n'existe pas avant la version 40 : refusée, jamais ignorée en silence.
        SaveLoadResult refused = SaveJsonReader.Read(Text(Resume("{ \"at\": [1, 2], \"facing\": [0, 1] }"), 39));
        Assert.Null(refused.Save);
        ValidationError e = Assert.Single(refused.Report.Errors);
        Assert.Equal(("$.data.resume.position", ValidationCode.UnknownField), (e.Path, e.Code));
        // Les sauvegardes figées de la version 39 (V3.23.5) sont lues, mises à jour, réécrites sans place.
        foreach (string name in new[] { "apres-solitaire.json", "pendant-solitaire.json" })
        {
            SaveLoadResult frozen = SaveJsonReader.ReadFile(Path.Combine(Fixtures, "v3.23.5", name));
            Assert.True(frozen.IsValid, frozen.Report.ToString());
            Assert.True(frozen.Save!.Migrated);
            Assert.Null(frozen.Save.Resume?.Position);
            Assert.DoesNotContain("\"position\"", SaveJsonReader.Write(frozen.Save), StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("{ \"facing\": [0, 1] }", "$.data.resume.position.at", ValidationCode.MissingField)]
    [InlineData("{ \"at\": [1, 2] }", "$.data.resume.position.facing", ValidationCode.MissingField)]
    [InlineData("{ \"at\": [1, 2, 3], \"facing\": [0, 1] }", "$.data.resume.position.at", ValidationCode.OutOfRange)]
    [InlineData("{ \"at\": [1], \"facing\": [0, 1] }", "$.data.resume.position.at", ValidationCode.OutOfRange)]
    [InlineData("{ \"at\": [1, 2], \"facing\": [] }", "$.data.resume.position.facing", ValidationCode.OutOfRange)]
    [InlineData("{ \"at\": [4096.0001, 2], \"facing\": [0, 1] }", "$.data.resume.position.at[0]", ValidationCode.OutOfRange)]
    [InlineData("{ \"at\": [1, -5000], \"facing\": [0, 1] }", "$.data.resume.position.at[1]", ValidationCode.OutOfRange)]
    [InlineData("{ \"at\": [1, 2], \"facing\": [1.0001, 0] }", "$.data.resume.position.facing[0]", ValidationCode.OutOfRange)]
    [InlineData("{ \"at\": [1, 2], \"facing\": [0, -2] }", "$.data.resume.position.facing[1]", ValidationCode.OutOfRange)]
    [InlineData("{ \"at\": [1, 2], \"facing\": [0, 0] }", "$.data.resume.position.facing", ValidationCode.InvalidValue)]
    [InlineData("{ \"at\": [1.00001, 2], \"facing\": [0, 1] }", "$.data.resume.position.at[0]", ValidationCode.InvalidNumber)]
    [InlineData("{ \"at\": [\"1\", 2], \"facing\": [0, 1] }", "$.data.resume.position.at[0]", ValidationCode.WrongType)]
    [InlineData("{ \"at\": { \"x\": 1 }, \"facing\": [0, 1] }", "$.data.resume.position.at", ValidationCode.WrongType)]
    [InlineData("{ \"at\": [1, 2], \"facing\": [0, 1], \"cap\": 90 }", "$.data.resume.position.cap", ValidationCode.UnknownField)]
    [InlineData("null", "$.data.resume.position", ValidationCode.WrongType)]
    public void Place_refusee_au_chemin_precis_et_rien_n_est_lu(string position, string path, ValidationCode code)
    {
        SaveLoadResult read = SaveJsonReader.Read(Text(Resume(position)));
        Assert.False(read.IsValid);
        Assert.Null(read.Save);   // refus atomique : aucune sauvegarde rendue
        Assert.Contains(read.Report.Errors, e => e.Path == path && e.Code == code);
    }

    /// <summary>Sauvegarde lue en objets publics (sans validation), pour la retoucher comme le ferait un appelant de l'API.</summary>
    private static SaveDocument DocumentOf(string json)
    {
        var report = new ValidationReport();
        var document = new SaveDocument();
        JsonHeader header = JsonInput.Parse(JsonInput.Utf8(json, report)!, report, (input, element) => document.Data = SaveJsonReader.ReadData(input, element, "$.data"));
        (document.SchemaVersion, document.Kind, document.ContentVersion) = (header.SchemaVersion, header.Kind, header.ContentVersion);
        Assert.True(report.IsValid, report.ToString());
        return document;
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    [InlineData(false, 1)]
    public void Validateur_seul_element_manquant_de_la_place_refuse_au_chemin_precis_sans_exception(bool at, int index)
    {
        // Revue Codex de la PR #383 (9c3d092) : un appelant de SaveValidator.Validate (sans le lecteur JSON) qui laisse un élément nul dans
        // la place ou le regard reçoit un refus au chemin de l'élément, jamais une exception ; rien n'est rendu.
        SaveDocument document = DocumentOf(Text(Resume("{ \"at\": [1, 2], \"facing\": [0, 1] }")));
        ResumePositionData position = document.Data!.Resume!.Position!;
        (at ? position.At! : position.Facing!)[index] = null;
        SaveLoadResult read = SaveValidator.Validate(document);
        Assert.False(read.IsValid);
        Assert.Null(read.Save);
        string path = "$.data.resume.position." + (at ? "at" : "facing") + "[" + index + "]";
        ValidationError e = Assert.Single(read.Report.Errors);
        Assert.Equal((path, ValidationCode.MissingField), (e.Path, e.Code));
        // Paire ou objet absents, liste d'une autre longueur : refusés de même par le validateur seul.
        SaveDocument other = DocumentOf(Text(Resume("{ \"at\": [1, 2], \"facing\": [0, 1] }")));
        other.Data!.Resume!.Position!.At = null;
        other.Data.Resume.Position.Facing = new List<Fixed?> { Fixed.One };
        SaveLoadResult both = SaveValidator.Validate(other);
        Assert.Null(both.Save);
        Assert.Contains(both.Report.Errors, x => x.Path == "$.data.resume.position.at" && x.Code == ValidationCode.MissingField);
        Assert.Contains(both.Report.Errors, x => x.Path == "$.data.resume.position.facing" && x.Code == ValidationCode.OutOfRange);
        // Le lecteur JSON ne signale toujours qu'une erreur pour un élément illisible (pas de doublon du validateur).
        SaveLoadResult json = SaveJsonReader.Read(Text(Resume("{ \"at\": [\"1\", 2], \"facing\": [0, 1] }")));
        Assert.Single(json.Report.Errors);
    }

    [Fact]
    public void Modele_refuse_une_place_hors_de_l_espace_ou_un_regard_nul_et_le_regard_vers_une_cible_est_exact()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SavedResumePosition(At(4096.0001, 0), At(0, 1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SavedResumePosition(At(0, 0), At(0, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SavedResumePosition(At(0, 0), At(1.0001, 0)));
        Assert.Equal(At(1, 0.5), SavedResumePosition.Toward(At(0, 0), At(4, 2)));
        Assert.Equal(At(-0.4142, -1), SavedResumePosition.Toward(At(1, 1), At(1 - 0.4142, -0.0)));
        Assert.Null(SavedResumePosition.Toward(At(3, 3), At(3, 3)));
    }

    // --- Reprise à la place (WorldSession.ResumeArrivalAt) -------------------------------------------------------------------

    private static WorldSave Save(ZoneDefinition zone, string? safePoint, SavedResumePosition? position) =>
        new WorldSave(zone.Id, 0, 0, new[] { PlayerCharacters.PlacesKey }, Hero(), resume: safePoint is null ? null : new SavedResume(safePoint, "s07_06", position));

    private static void BoarAt(JsonObject scenario, double x, double z)
    {
        JsonObject boar = scenario["data"]!["combatants"]!.AsArray().Single(c => (string)c!["id"]! == "sanglier")!.AsObject();
        boar["position"] = new JsonArray(x, z);
        boar["arrivalMs"] = 0;
    }

    [Fact]
    public void Place_libre_prise_telle_quelle_sinon_le_point_sur_sans_erreur()
    {
        ZoneDefinition calm = V11TestData.Zone();
        GroundVector free = At(-12, -14), north = At(0, 1);
        // Libre : la place exacte, face au regard sauvegardé.
        Assert.Equal(("place_du_village", (GroundVector?)free, (GroundVector?)north),
            WorldSession.ResumeArrivalAt(Save(calm, "place_du_village", new SavedResumePosition(free, north)), calm, Progression));
        // Sans place : la règle d'avant (le point sûr même).
        Assert.Equal(("place_du_village", (GroundVector?)null, (GroundVector?)null), WorldSession.ResumeArrivalAt(Save(calm, "place_du_village", null), calm, Progression));
        // Hors de la zone (hors de la région des Vallons), dans un obstacle : le point sûr.
        SpaceObstacle wall = calm.Setup.Space!.Obstacles.First(o => o.Points.Count >= 3);
        long cx = (long)wall.Points.Average(p => p.X.Raw), cz = (long)wall.Points.Average(p => p.Z.Raw);
        foreach (GroundVector bad in new[] { At(-1920, 0), GroundVector.FromRaw(cx, cz), At(4000, 4000) })
        {
            Assert.False(WorldSession.ResumePlaceFree(Save(calm, "place_du_village", null), calm, Progression, bad));
            Assert.Equal(("place_du_village", (GroundVector?)null, (GroundVector?)null),
                WorldSession.ResumeArrivalAt(Save(calm, "place_du_village", new SavedResumePosition(bad, north)), calm, Progression));
        }
        // Occupée au début de la session (un sanglier qui y arrive au premier tick) : le point sûr ; la place n'est jamais déplacée.
        ZoneDefinition busy = V11TestData.Zone(scenario: s => BoarAt(s, -12, -14));
        Assert.Equal(("place_du_village", (GroundVector?)null, (GroundVector?)null),
            WorldSession.ResumeArrivalAt(Save(busy, "place_du_village", new SavedResumePosition(free, north)), busy, Progression));
        // Point sûr inconnu des données : l'entrée de la zone, la place ne vaut pas sans lui.
        Assert.Equal(((string?)null, (GroundVector?)null, (GroundVector?)null),
            WorldSession.ResumeArrivalAt(Save(calm, "nulle_part", new SavedResumePosition(free, north)), calm, Progression));
        // Sauvegarde d'une autre zone : pas de place non plus.
        var other = new WorldSave("zone.ailleurs", 0, 0, new[] { PlayerCharacters.PlacesKey }, Hero(), resume: new SavedResume("place_du_village", null, new SavedResumePosition(free, north)));
        Assert.Equal(((string?)null, (GroundVector?)null, (GroundVector?)null), WorldSession.ResumeArrivalAt(other, calm, Progression));
        Assert.Throws<ArgumentNullException>(() => WorldSession.ResumeArrivalAt(null!, calm, Progression));
    }

    [Fact]
    public void Session_a_la_place_exacte_loin_du_point_sur_face_au_regard()
    {
        ZoneDefinition calm = V11TestData.Zone();
        GroundVector far = At(-12, -14);   // à 6,3 m de la place du village : au-delà du rayon d'une place d'arrivée, permis pour une place exacte
        var session = new WorldSession(Save(calm, "place_du_village", null), calm, ShippedData, Progression, ItemsCatalog, safePoint: "place_du_village",
            place: far, facing: At(-1, 0), exactPlace: true);
        session.Step();
        session.Step();
        Assert.Equal(far, session.Zone.Engine.View("bastion").Position);
        GroundVector facing = session.Zone.Engine.View("bastion").Facing!.Value;
        Assert.True(facing.X.Raw < 0 && facing.Z.Raw == 0, facing.ToString());
        Assert.Equal("place_du_village", session.LastSafePoint);
        // La règle d'avant reste : sans place exacte, une place d'arrivée à plus de 8 m du point sûr est refusée ; une place exacte en demande une.
        Assert.Throws<ArgumentException>(() => new WorldSession(Save(calm, null, null), calm, ShippedData, Progression, ItemsCatalog, safePoint: "place_du_village", place: At(-30, -12)));
        Assert.Throws<ArgumentException>(() => new WorldSession(Save(calm, null, null), calm, ShippedData, Progression, ItemsCatalog, safePoint: "place_du_village", exactPlace: true));
    }

    [Fact]
    public void Jeu_charge_a_la_place_et_reecrit_la_place_ou_l_on_a_quitte()
    {
        string path = Path.Combine(_folder, "partie", "sauvegarde.json");
        AdventureSession.Load(DataDirectory, ScenariosDirectory, path).Save();
        WorldSave fresh = SaveStore.Read(path).Save!;
        GroundVector spot = At(-15.5, -9.25), look = At(0.6, -0.8);
        SaveStore.Write(path, fresh.WithResume(new SavedResume("place_du_village", "s07_06", new SavedResumePosition(spot, look))));
        AdventureSession a = AdventureSession.Load(DataDirectory, ScenariosDirectory, path);
        Assert.Equal(look, a.ResumedAtPlace);
        // Sauvegardée aussitôt (avant le premier tick) : la place où la partie a repris n'est pas perdue.
        a.Save();
        Assert.Equal(new SavedResumePosition(spot, look), SaveStore.Read(path).Save!.Resume!.Position);
        a.Advance(0.1);
        Assert.Equal(spot, a.World.Zone.Engine.View(a.World.CombatantId).Position);
        GroundVector facing = a.World.Zone.Engine.View(a.World.CombatantId).Facing!.Value;
        Assert.True(facing.X.Raw > 0 && facing.Z.Raw < 0 && Math.Abs(facing.X.Raw * 8 + facing.Z.Raw * 6) < 200, facing.ToString());   // même direction
        // Décision « Oui, place exacte » : on marche, la sauvegarde normale écrit la place et le regard du héros ; rechargée, la partie reprend là.
        a.Combat.SetMove(-1, 0);
        a.Advance(1);
        a.Combat.SetMove(0, 0);
        a.Advance(0.2);
        GroundVector here = a.World.Zone.Engine.View(a.World.CombatantId).Position!.Value;
        Assert.NotEqual(spot, here);
        a.Save();
        WorldSave again = SaveStore.Read(path).Save!;
        Assert.Equal("place_du_village", again.Resume!.SafePoint);
        Assert.Equal(here, again.Resume.Position!.At);
        Assert.True(again.Resume.Position.Facing.X.Raw < 0, again.Resume.Position.Facing.ToString());   // il regarde vers l'ouest, où il a marché
        Assert.Contains("\"position\": { \"at\": [", File.ReadAllText(path), StringComparison.Ordinal);
        AdventureSession b = AdventureSession.Load(DataDirectory, ScenariosDirectory, path);
        Assert.Equal(again.Resume.Position.Facing, b.ResumedAtPlace);
        b.Advance(0.1);
        Assert.Equal(here, b.World.Zone.Engine.View(b.World.CombatantId).Position);
        // Repli : une place devenue un mur (autres données, ou place abîmée) reprend au point sûr, sans erreur, et rien n'est réécrit.
        SafePoint village = V11TestData.Zone().SafePoints.Single(s => s.Id == "place_du_village");
        SpaceObstacle wall = V11TestData.Zone().Setup.Space!.Obstacles.First(o => o.Points.Count >= 3);
        var inside = GroundVector.FromRaw((long)wall.Points.Average(p => p.X.Raw), (long)wall.Points.Average(p => p.Z.Raw));
        SaveStore.Write(path, fresh.WithResume(new SavedResume("place_du_village", "s07_06", new SavedResumePosition(inside, look))));
        string before = File.ReadAllText(path);
        AdventureSession c = AdventureSession.Load(DataDirectory, ScenariosDirectory, path);
        Assert.Null(c.ResumedAtPlace);
        c.Advance(0.1);
        Assert.Equal(village.Position, c.World.Zone.Engine.View(c.World.CombatantId).Position);
        Assert.Equal(before, File.ReadAllText(path));
    }

    [Fact]
    public void Sauvegarde_automatique_apres_10_m_de_marche_depuis_la_place_reprise_sans_Save_explicite()
    {
        // Revue Codex de la PR #383 (901ee7b) : le repère de la sauvegarde automatique est la place reprise au chargement ; avant, il était
        // pris à la première vérification (5 s), après la marche, et rien ne s'écrivait. Le premier tick d'une session a d'ordinaire de quoi
        // sauvegarder (arrivées, annonces) : on l'efface ici pour la session où il n'y a rien d'autre (seule la marche compte).
        string path = Path.Combine(_folder, "machefer.json");
        Directory.CreateDirectory(_folder);
        GroundVector spot = At(-25, -1.5);   // sur la grand-rue, vers l'ouest (chemin de V2.28a vers le Bourg)
        WorldSave essai = SaveJsonReader.ReadFile(Path.Combine(Fixtures, "v3.23.11", "vallons-machefer.json")).Save!;
        SaveStore.Write(path, essai.WithResume(essai.Resume!.WithPosition(new SavedResumePosition(spot, At(-1, 0)))));
        AdventureSession a = AdventureSession.Load(DataDirectory, ScenariosDirectory, path);
        Assert.NotNull(a.ResumedAtPlace);
        FieldInfo dirty = typeof(AdventureSession).GetField("_dirty", BindingFlags.NonPublic | BindingFlags.Instance)!;
        a.Advance(0.05);
        dirty.SetValue(a, false);
        double walked = 0, seconds = 0.05;
        for (int i = 0; i < 90 && walked < 13; i++)   // vers l'ouest, 13 m avant la première vérification (5 s)
        {
            a.Combat.SetMove(-1, 0);
            a.Advance(0.05);
            seconds += 0.05;
            dirty.SetValue(a, false);
            GroundVector p = a.World.Zone.Engine.View(a.World.CombatantId).Position!.Value;
            walked = Math.Abs(p.X.Raw - spot.X.Raw) / 1e4;
        }
        a.Combat.SetMove(0, 0);
        Assert.True(walked >= 13 && seconds < 4.5, $"{walked} m en {seconds} s");
        string before = File.ReadAllText(path);
        for (; seconds < 6; seconds += 0.05) a.Advance(0.05);   // la première vérification passe, arrêté, sans appel à Save()
        Assert.NotEqual(before, File.ReadAllText(path));
        GroundVector here = a.World.Zone.Engine.View(a.World.CombatantId).Position!.Value;
        Assert.Equal(here, SaveStore.Read(path).Save!.Resume!.Position?.At);
    }

    [Fact]
    public void En_combat_la_sauvegarde_garde_le_point_sur_seul()
    {
        // Un sanglier à 3 m du héros au début de la session : en plein combat, la place n'est pas écrite (reprise au point sûr).
        ZoneDefinition busy = V11TestData.Zone(scenario: s => BoarAt(s, -15, -12)), calm = V11TestData.Zone();
        foreach ((ZoneDefinition zone, bool fighting) in new[] { (busy, true), (calm, false) })
        {
            var session = new WorldSession(Save(zone, "place_du_village", null), zone, ShippedData, Progression, ItemsCatalog, safePoint: "place_du_village");
            Assert.Null(session.ResumePlace);   // avant le premier tick, sans reprise à la place : rien
            session.Step();
            session.Step();
            Assert.Equal(fighting, session.InCombat);
            SavedResume resume = session.Save().Resume!;
            Assert.Equal("place_du_village", resume.SafePoint);
            if (fighting) Assert.Null(resume.Position);
            else Assert.Equal(session.Zone.Engine.View("bastion").Position, resume.Position!.At);
        }
    }

    [Fact]
    public void LoadAt_sans_contenu_saisonnier_ne_leve_pas()
    {
        // Relecture indépendante de la PR #383 : des données sans seasons.json (données d'essai réduites) se chargent par LoadAt comme par Load.
        string data = Path.Combine(_folder, "data");
        CopyDirectory(DataDirectory, data);
        File.Delete(Path.Combine(data, "world", "seasons.json"));
        string path = Path.Combine(_folder, "sans-saisons.json");
        AdventureSession a = AdventureSession.LoadAt(data, ScenariosDirectory, path, EdS.Tools.Saves.EssaiSave.WinterProbe);
        a.Advance(0.1);
        Assert.Null(a.World.Seasons);
        Assert.NotNull(AdventureSession.Load(data, ScenariosDirectory, Path.Combine(_folder, "sans-saisons-2.json")));
    }

    private static void CopyDirectory(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
        {
            string target = Path.Combine(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }

    // --- Sauvegardes figées de la version 40 (nouvelles ; celles des versions d'avant ne changent pas) ------------------------------

    [Theory]
    [InlineData("vallons-machefer.json", "place_du_village")]
    [InlineData("vallons-guilde.json", "salle_commune")]
    public void Sauvegardes_figees_v40_lues_reecrites_a_l_identique(string name, string safePoint)
    {
        string path = Path.Combine(Fixtures, "v3.23.11", name);
        string text = File.ReadAllText(path);
        SaveLoadResult read = SaveJsonReader.Read(text);
        Assert.True(read.IsValid, read.Report.ToString());
        // V3.23.12 : version 41 : une sauvegarde de version 40 est mise à jour (seul le numéro change à la réécriture).
        Assert.True(read.Save!.Migrated);
        Assert.Equal(safePoint, read.Save.Resume!.SafePoint);
        Assert.NotNull(read.Save.Resume.Position);
        string rewritten = SaveJsonReader.Write(read.Save);
        Assert.Equal(text.Replace("\"schemaVersion\": 40", SaveVersion.Current), rewritten);   // V3.24.3 : réécrite en version courante (44)
        MiniJsonSchema schema = MiniJsonSchema.Load(Path.Combine(AppContext.BaseDirectory, "data", "schemas", "save.schema.json"));
        Assert.True(schema.IsValid(System.Text.Json.JsonDocument.Parse(rewritten).RootElement));
        // Chargée par le vrai jeu : à la place sauvegardée.
        string copy = Path.Combine(_folder, name);
        Directory.CreateDirectory(_folder);
        File.WriteAllText(copy, text, new UTF8Encoding(false));
        AdventureSession a = AdventureSession.Load(DataDirectory, ScenariosDirectory, copy);
        Assert.Equal(read.Save.Resume.Position!.Facing, a.ResumedAtPlace);
    }
}
