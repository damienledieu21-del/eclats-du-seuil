using System.Text.Json.Nodes;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Story;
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
/// Sous-lot V2.28, première partie (PLAN_GRANDE_CARTE.md § 3, « reprise d'une partie ») : sauvegarde en version 19 avec le point de reprise
/// (<c>resume</c> : dernier point sûr approché et son secteur) ; une partie relancée reprend à ce point sûr, plus à l'entrée de la zone ;
/// une sauvegarde de version 18 est lue (reprise à l'entrée) et mise à jour.
/// </summary>
[Trait("Category", "World")]
public class V228RepriseTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v228_reprise_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private string SavePath => Path.Combine(_folder, "partie", "sauvegarde.json");

    // Le combattant du joueur dans la session du moment : après un passage de secteur, son identifiant prend « _pN » (V2.26), et l'ancien
    // « bastion » peut rester figé dans un secteur rouvert (relecture du V2.30.1 : le retour vers l'est semblait bloqué vers x = −892).
    private static GroundVector Position(AdventureSession a) => a.World.Zone.Engine.View(a.World.CombatantId).Position!.Value;

    private static GroundVector At(double x, double z) => new GroundVector(Fixed.Parse(x.ToString(System.Globalization.CultureInfo.InvariantCulture)),
        Fixed.Parse(z.ToString(System.Globalization.CultureInfo.InvariantCulture)));

    /// <summary>Marche vers (x, z) jusqu'à <paramref name="within"/> mètres, tick par tick ; rend vrai une fois arrivé.</summary>
    private static bool WalkTo(AdventureSession a, double x, double z, double within = 1)
    {
        for (int i = 0; i < 4000; i++)
        {
            GroundVector p = Position(a);
            double dx = x - p.X.Raw / 1e4, dz = z - p.Z.Raw / 1e4;
            if (Math.Sqrt(dx * dx + dz * dz) <= within)
            {
                a.Combat.SetMove(0, 0);
                a.Advance(0.05);
                return true;
            }
            a.Combat.SetMove(dx, dz);
            a.Advance(0.05);
        }
        return false;
    }

    /// <summary>
    /// Du village au bourg : la grand-rue, la route d'Ambre jusqu'à la porte de l'Est de la ville fortifiée, la place du marché, puis la
    /// rue du marché jusqu'à la place du bourg (sous-lot V2.30.1 : le bourg a déménagé, à 1 km à l'ouest ; aucune créature à portée).
    /// </summary>
    private static void WalkToBourg(AdventureSession a)
    {
        Assert.True(WalkTo(a, -20, -2));
        foreach ((double x, double z) in RoadToBourg) Assert.True(WalkTo(a, x, z), $"bloqué avant ({x}, {z})");
    }

    /// <summary>La sauvegarde écrite, retouchée (objet <c>data</c>) et réécrite telle quelle.</summary>
    private void EditSave(Action<JsonObject> edit, int? version = null)
    {
        JsonObject root = JsonNode.Parse(File.ReadAllText(SavePath))!.AsObject();
        if (version is int v) root["schemaVersion"] = v;
        edit(root["data"]!.AsObject());
        File.WriteAllText(SavePath, root.ToJsonString());
    }

    private static string Text(string resume, int version = SaveValidator.CurrentSchemaVersion) =>
        "{\n  \"schemaVersion\": " + version + ",\n  \"kind\": \"save\",\n  \"contentVersion\": \"0.1.0-provisoire\",\n  \"data\": {\n"
        + "    \"zone\": \"zone.vallons\",\n    \"worldTick\": 1200,\n    \"sessions\": 3,\n    \"character\": null,\n" + resume
        + "    \"consumed\": []\n  }\n}\n";

    // --- Format (sauvegarde v19) ------------------------------------------------------------------------------------------

    [Fact]
    public void Version_19_point_de_reprise_ecrit_relu_canonique()
    {
        Assert.Equal((41, 19), (SaveValidator.CurrentSchemaVersion, SaveValidator.ResumeSince));   // V3.22 : rares nommées et arène du camp
        var save = new WorldSave("zone.vallons", 1200, 3, new[] { "zone.vallons/safe/place_du_bourg" }, null, false, null, new SavedResume("place_du_bourg", "s07_06"));
        string written = SaveJsonReader.Write(save);
        Assert.Contains(SaveVersion.Current, written, StringComparison.Ordinal);
        Assert.Contains("    \"resume\": {\n      \"safePoint\": \"place_du_bourg\",\n      \"sector\": \"s07_06\"\n    },\n", written, StringComparison.Ordinal);
        SaveLoadResult read = SaveJsonReader.Read(written);
        Assert.True(read.IsValid, read.Report.ToString());
        Assert.False(read.Save!.Migrated);
        Assert.Equal(("place_du_bourg", "s07_06"), (read.Save.Resume!.SafePoint, read.Save.Resume.Sector));
        Assert.Equal(written, SaveJsonReader.Write(read.Save));
        MiniJsonSchema schema = MiniJsonSchema.Load(Path.Combine(AppContext.BaseDirectory, "data", "schemas", "save.schema.json"));
        Assert.True(schema.IsValid(System.Text.Json.JsonDocument.Parse(written).RootElement));
        Assert.False(schema.IsValid(System.Text.Json.JsonDocument.Parse(written.Replace("\"safePoint\": \"place_du_bourg\"", "\"safePoint\": \"Place\"", StringComparison.Ordinal)).RootElement));
        // Sans secteur (zone sans région : un intérieur), et sans point de reprise (rien n'est écrit).
        string indoor = SaveJsonReader.Write(save.WithResume(new SavedResume("coin_du_feu")));
        Assert.Contains("    \"resume\": {\n      \"safePoint\": \"coin_du_feu\"\n    },\n", indoor, StringComparison.Ordinal);
        Assert.Null(SaveJsonReader.Read(indoor).Save!.Resume!.Sector);
        Assert.Equal(indoor, SaveJsonReader.Write(SaveJsonReader.Read(indoor).Save!));
        string none = SaveJsonReader.Write(save.WithResume(null));
        Assert.DoesNotContain("resume", none, StringComparison.Ordinal);
        Assert.Null(SaveJsonReader.Read(none).Save!.Resume);
        // WithResume ne change rien d'autre.
        WorldSave moved = save.WithResume(new SavedResume("place_du_village", "s07_06"));
        Assert.Equal((save.Zone, save.WorldTick, save.Sessions, save.Migrated), (moved.Zone, moved.WorldTick, moved.Sessions, moved.Migrated));
        Assert.Equal(save.Consumed, moved.Consumed);
    }

    [Fact]
    public void Version_18_lue_sans_reprise_puis_mise_a_jour()
    {
        SaveLoadResult old = SaveJsonReader.Read(Text(string.Empty, 18));
        Assert.True(old.IsValid, old.Report.ToString());
        Assert.True(old.Save!.Migrated);
        Assert.Null(old.Save.Resume);
        Assert.Contains(SaveVersion.Current, SaveJsonReader.Write(old.Save), StringComparison.Ordinal);
        // Le champ n'existe pas avant la version 19 : refusé, jamais ignoré en silence.
        SaveLoadResult refused = SaveJsonReader.Read(Text("    \"resume\": { \"safePoint\": \"place_du_bourg\" },\n", 18));
        ValidationError e = Assert.Single(refused.Report.Errors);
        Assert.Equal(("$.data.resume", ValidationCode.UnknownField), (e.Path, e.Code));
        // Une version future n'est pas lue.
        Assert.False(SaveJsonReader.Read(Text(string.Empty, SaveValidator.CurrentSchemaVersion + 1)).IsValid);
    }

    [Theory]
    [InlineData("{ }", "$.data.resume.safePoint", ValidationCode.MissingField)]
    [InlineData("{ \"sector\": \"s07_06\" }", "$.data.resume.safePoint", ValidationCode.MissingField)]
    [InlineData("{ \"safePoint\": \"\" }", "$.data.resume.safePoint", ValidationCode.InvalidValue)]
    [InlineData("{ \"safePoint\": \"Place\" }", "$.data.resume.safePoint", ValidationCode.InvalidValue)]
    [InlineData("{ \"safePoint\": \"1place\" }", "$.data.resume.safePoint", ValidationCode.InvalidValue)]
    [InlineData("{ \"safePoint\": \"place du bourg\" }", "$.data.resume.safePoint", ValidationCode.InvalidValue)]
    [InlineData("{ \"safePoint\": \"zone.vallons/safe/place\" }", "$.data.resume.safePoint", ValidationCode.InvalidValue)]
    [InlineData("{ \"safePoint\": \"place\\n\" }", "$.data.resume.safePoint", ValidationCode.InvalidValue)]
    [InlineData("{ \"safePoint\": \"place\", \"sector\": \"s7_6\" }", "$.data.resume.sector", ValidationCode.InvalidValue)]
    [InlineData("{ \"safePoint\": \"place\", \"sector\": \"\" }", "$.data.resume.sector", ValidationCode.InvalidValue)]
    [InlineData("{ \"safePoint\": \"place\", \"sector\": \"c14_r12\" }", "$.data.resume.sector", ValidationCode.InvalidValue)]
    [InlineData("{ \"safePoint\": \"place\", \"position\": [1, 2] }", "$.data.resume.position", ValidationCode.WrongType)]   // V3.23.11 : un objet depuis la version 40
    [InlineData("{ \"safePoint\": \"place\", \"cap\": 90 }", "$.data.resume.cap", ValidationCode.UnknownField)]
    public void Point_de_reprise_refuse(string resume, string path, ValidationCode code)
    {
        SaveLoadResult read = SaveJsonReader.Read(Text("    \"resume\": " + resume + ",\n"));
        Assert.False(read.IsValid);
        Assert.Null(read.Save);
        Assert.Contains(read.Report.Errors, e => e.Path == path && e.Code == code);
    }

    [Theory]
    [InlineData("\"place_du_bourg\"")]
    [InlineData("[\"place_du_bourg\"]")]
    [InlineData("7")]
    [InlineData("{ \"safePoint\": 7 }")]
    [InlineData("{ \"safePoint\": \"place\", \"sector\": 706 }")]
    [InlineData("{ \"safePoint\": \"place\", \"safePoint\": \"autre\" }")]
    public void Point_de_reprise_mal_forme_refuse(string resume)
    {
        SaveLoadResult read = SaveJsonReader.Read(Text("    \"resume\": " + resume + ",\n"));
        Assert.False(read.IsValid);
        Assert.Null(read.Save);
        Assert.Contains(read.Report.Errors, e => e.Path.StartsWith("$.data.resume", StringComparison.Ordinal));
    }

    [Fact]
    public void Bornes_de_l_identifiant_et_du_secteur()
    {
        string id64 = "p" + new string('a', 63), id65 = id64 + "a";
        Assert.True(SaveValidator.IsSafePointId(id64));
        Assert.False(SaveValidator.IsSafePointId(id65));
        Assert.False(SaveValidator.IsSafePointId(null));
        Assert.True(SaveJsonReader.Read(Text("    \"resume\": { \"safePoint\": \"" + id64 + "\", \"sector\": \"s99_99\" },\n")).IsValid);
        Assert.False(SaveJsonReader.Read(Text("    \"resume\": { \"safePoint\": \"" + id65 + "\" },\n")).IsValid);
        // Objets publics : mêmes bornes à la construction (une sauvegarde construite s'écrit et se relit toujours).
        Assert.Throws<ArgumentException>(() => new SavedResume(id65));
        Assert.Throws<ArgumentException>(() => new SavedResume("Place"));
        Assert.Throws<ArgumentException>(() => new SavedResume(null!));
        Assert.Throws<ArgumentException>(() => new SavedResume("place", "s7_6"));
        Assert.Throws<ArgumentException>(() => new SavedResume("place", "secteur"));
        // Propriété : tout identifiant accepté par les zones et tout secteur de la plus grande grille s'écrivent et se relisent à l'identique.
        var save = new WorldSave("zone.vallons", 0, 0, Array.Empty<string>());
        foreach (string id in new[] { "a", "a1", "place_du_bourg", "x_", id64 })
            for (int column = 0; column < 32; column += 31)
                for (int row = 0; row < 32; row += 31)
                {
                    var resume = new SavedResume(id, SectorMap.NameOf(column, row));
                    SavedResume back = SaveJsonReader.Read(SaveJsonReader.Write(save.WithResume(resume))).Save!.Resume!;
                    Assert.Equal((resume.SafePoint, resume.Sector), (back.SafePoint, back.Sector));
                }
    }

    // --- Règle (session du monde) -----------------------------------------------------------------------------------------

    [Fact]
    public void La_session_tient_le_point_de_reprise_et_son_secteur()
    {
        ZoneDefinition zone = V11TestData.Zone();
        var start = new WorldSave(zone.Id, 0, 0, Array.Empty<string>(), Hero());
        var session = new WorldSession(start, zone, ShippedData, Progression, ItemsCatalog);
        Assert.Equal("place_du_village", session.LastSafePoint);
        Assert.Equal(("place_du_village", "s07_06"), (session.Resume!.SafePoint, session.Resume.Sector));
        for (int i = 0; i < 5; i++) session.Step();
        Assert.False(session.TrackSafePoint());   // rien n'a bougé : rien ne change
        WorldSave saved = SaveJsonReader.Read(SaveJsonReader.Write(session.Save())).Save!;
        Assert.Equal(("place_du_village", "s07_06"), (saved.Resume!.SafePoint, saved.Resume.Sector));
        // Session ouverte à un autre point sûr (halte, voyage, reprise) : c'est lui.
        var there = new WorldSession(saved, zone, ShippedData, Progression, ItemsCatalog, safePoint: "place_du_bourg");
        Assert.Equal("place_du_bourg", there.LastSafePoint);
        Assert.Equal("place_du_bourg", there.Save().Resume!.SafePoint);
        // Le secteur écrit est celui qui simule la place du point sûr.
        SectorMap map = SectorMap.For(zone);
        foreach (SafePoint point in zone.SafePoints)
            Assert.Equal(map.OwnerOf(point.Position), new WorldSession(start, zone, ShippedData, Progression, ItemsCatalog, safePoint: point.Id).Resume!.Sector);
    }

    [Fact]
    public void Regle_de_reprise_fonction_pure_des_donnees()
    {
        ZoneDefinition zone = V11TestData.Zone();
        StoryBook story = Book(zone);
        WorldSave Save(SavedResume? resume, string? zoneId = null, params string[] facts)
        {
            SavedCharacter hero = Hero();
            if (facts.Length > 0)
                hero = hero.WithStory(new SavedStory(facts, hero.Story.Quests, hero.Story.Trust, hero.Story.Discoveries, hero.Story.Tracked, hero.Story.Guild,
                    hero.Story.Hunted, hero.Story.Reputation, hero.Story.Festivals));
            return new WorldSave(zoneId ?? zone.Id, 0, 0, Array.Empty<string>(), hero, resume: resume);
        }
        (string hidden, string fact) = Assert.Single(story.Reputation.Hidden);
        // Propriété : chaque point sûr de la zone est rendu tel quel, sauf le point secret tant que son fait n'est pas appris.
        foreach (SafePoint point in zone.SafePoints)
        {
            string? expected = point.Id == hidden ? null : point.Id;
            Assert.Equal(expected, WorldSession.ResumeSafePoint(Save(new SavedResume(point.Id, "s07_06")), zone, story, zone.Id));
            Assert.Equal(point.Id, WorldSession.ResumeSafePoint(Save(new SavedResume(point.Id), null, fact), zone, story, zone.Id));
            // Le secteur sauvegardé ne décide de rien (le point sûr fait foi), l'histoire absente non plus.
            Assert.Equal(expected, WorldSession.ResumeSafePoint(Save(new SavedResume(point.Id, "s00_00")), zone, story, zone.Id));
            Assert.Equal(point.Id, WorldSession.ResumeSafePoint(Save(new SavedResume(point.Id)), zone));
            // Le point de reprise d'une autre zone ne vaut pas ici.
            Assert.Null(WorldSession.ResumeSafePoint(Save(new SavedResume(point.Id), "zone.auberge"), zone, story, zone.Id));
        }
        // Rien à reprendre, ou un point sûr que les données n'ont plus : l'entrée (null), sans erreur.
        Assert.Null(WorldSession.ResumeSafePoint(Save(null), zone, story, zone.Id));
        Assert.Null(WorldSession.ResumeSafePoint(Save(new SavedResume("nulle_part", "s07_06")), zone, story, zone.Id));
        Assert.Null(WorldSession.ResumeSafePoint(Save(new SavedResume("coin_du_feu")), zone, story, zone.Id));
        // Sauvegarde sans personnage : le point secret reste fermé.
        Assert.Null(WorldSession.ResumeSafePoint(new WorldSave(zone.Id, 0, 0, Array.Empty<string>(), resume: new SavedResume(hidden)), zone, story, zone.Id));
        Assert.Throws<ArgumentNullException>(() => WorldSession.ResumeSafePoint(null!, zone));
        Assert.Throws<ArgumentNullException>(() => WorldSession.ResumeSafePoint(Save(null), null!));
    }

    [Fact]
    public void Session_sans_zone_du_monde_garde_le_point_de_reprise()
    {
        ZoneDefinition zone = V11TestData.Zone();
        var resume = new SavedResume("place_du_bourg", "s07_06");
        var save = new WorldSave(zone.Id, 0, 0, Array.Empty<string>(), Hero(), resume: resume);
        var session = new WorldSession(save, ReadVallonsBlock().Setup!, ShippedData,   // V2.31 : aire d'un bloc, sans les lieux
            Progression, ItemsCatalog, new CombatantPlacement(At(-18, -12), Fixed.Parse("0.5")));
        session.Step();
        Assert.Null(session.LastSafePoint);
        Assert.False(session.TrackSafePoint());
        Assert.Same(resume, session.Save().Resume);
    }

    // --- Partie (aventure) ------------------------------------------------------------------------------------------------

    [Fact]
    public void Partie_relancee_reprend_au_dernier_point_sur()
    {
        AdventureSession a = Adventure(SavePath);
        Assert.Equal("Place du village", a.LastSafePoint);
        a.Save();
        WorldSave first = SaveStore.Read(SavePath).Save!;
        Assert.Equal(("place_du_village", "s07_06"), (first.Resume!.SafePoint, first.Resume.Sector));
        WalkToBourg(a);
        Assert.Equal("Place du Bourg", a.LastSafePoint);
        // S'éloigner ne change rien : le dernier point sûr approché reste celui de la reprise.
        Assert.True(WalkTo(a, -1070, -35));   // V2.30.1 : vers la rue du marché, loin d'un autre point sûr
        Assert.Equal("Place du Bourg", a.LastSafePoint);
        a.Save();
        WorldSave saved = SaveStore.Read(SavePath).Save!;
        Assert.Equal(("zone.vallons", "place_du_bourg", "s03_06"), (saved.Zone, saved.Resume!.SafePoint, saved.Resume.Sector));
        long sessions = saved.Sessions;
        // Le jeu est relancé : nouvelle session (PV pleins), plus à l'entrée de la zone. V3.23.11 (décision de Damien du 15 décembre 2026,
        // « Oui, place exacte », qui remplace la reprise au seul point sûr) : exactement là où l'on a quitté, vers la rue du marché ; le point
        // sûr du Bourg reste celui de la reprise (repli, halte, défaite).
        Assert.Equal(Position(a), saved.Resume.Position!.At);
        AdventureSession again = Adventure(SavePath);
        Assert.Equal(saved.Resume.Position.At, Position(again));
        Assert.Equal("Place du Bourg", again.LastSafePoint);
        Assert.Equal(sessions + 1, again.World.Zone.Session);
        Assert.Equal(again.World.Zone.Engine.View(AdventureSession.PlayerId).MaxHealth, again.World.Zone.Engine.View(AdventureSession.PlayerId).Health);
        Assert.Contains(again.Text("text.ui.loaded"), again.DrainMessages());
        // Relancé sans rien faire : même sauvegarde, même reprise.
        again.Save();
        Assert.Equal("place_du_bourg", SaveStore.Read(SavePath).Save!.Resume!.SafePoint);
        AdventureSession third = Adventure(SavePath);
        Assert.Equal(saved.Resume.Position.At, Position(third));
        // Sans place (sauvegarde d'avant la version 40, ou place retirée), au point sûr, comme au V2.28a.
        SaveStore.Write(SavePath, saved.WithResume(saved.Resume.WithPosition(null)));
        Assert.Equal(At(-1090, -40), Position(Adventure(SavePath)));
    }

    [Fact]
    public void Point_sur_approche_sauvegarde_tout_seul()
    {
        AdventureSession a = Adventure(SavePath);
        WalkToBourg(a);
        // La découverte puis l'approche marquent la partie à sauvegarder : la sauvegarde automatique écrit le point de reprise.
        a.Advance(AdventureSession.AutosaveSeconds);
        Assert.Equal("place_du_bourg", SaveStore.Read(SavePath).Save!.Resume!.SafePoint);
        // Retour au village à pied (point sûr déjà découvert) : le point de reprise change, et se sauvegarde sans autre événement. Sous-lot
        // V2.30.1 : par la ville fortifiée et la route d'Ambre.
        foreach ((double x, double z) in Enumerable.Reverse(RoadToBourg).Skip(1)) Assert.True(WalkTo(a, x, z), $"bloqué avant ({x}, {z}) en {Position(a)}");
        Assert.True(WalkTo(a, -20, -2));
        Assert.True(WalkTo(a, -18, -11));
        Assert.Equal("Place du village", a.LastSafePoint);
        a.Advance(AdventureSession.AutosaveSeconds);
        Assert.Equal("place_du_village", SaveStore.Read(SavePath).Save!.Resume!.SafePoint);
    }

    [Fact]
    public void Sauvegarde_de_version_18_reprise_a_l_entree_puis_mise_a_jour()
    {
        AdventureSession a = Adventure(SavePath);
        WalkToBourg(a);
        a.Save();
        // La même partie telle qu'une version 18 l'aurait écrite : sans point de reprise.
        EditSave(data =>
        {
            data.Remove("resume");
            data["character"]!.AsObject().Remove("explored");   // V2.29 (2) : cases explorées en version 23
            data["character"]!.AsObject().Remove("collections");   // V3.17 : collections en version 34 (hauts faits déjà obtenus en marchant)
        }, version: 18);
        Assert.True(SaveStore.Read(SavePath).Save!.Migrated);
        AdventureSession again = Adventure(SavePath);
        Assert.Null(again.SaveProblem);
        Assert.Equal(At(-18, -12), Position(again));   // comme avant le V2.28 : l'entrée de la zone
        Assert.Equal("Place du village", again.LastSafePoint);
        again.Save();
        string written = File.ReadAllText(SavePath);
        Assert.Contains(SaveVersion.Current, written, StringComparison.Ordinal);
        Assert.Equal("place_du_village", SaveStore.Read(SavePath).Save!.Resume!.SafePoint);
        Assert.Contains("zone.vallons/safe/place_du_bourg", SaveStore.Read(SavePath).Save!.Consumed);   // rien d'autre n'est perdu
    }

    [Fact]
    public void Point_de_reprise_inconnu_secret_ou_au_secteur_perime()
    {
        AdventureSession a = Adventure(SavePath);
        a.Save();
        // Un point sûr que les données n'ont plus : l'entrée de la zone, sans refuser la sauvegarde.
        EditSave(data => data["resume"] = new JsonObject { ["safePoint"] = "nulle_part", ["sector"] = "s07_06" });
        AdventureSession unknown = Adventure(SavePath);
        Assert.Null(unknown.SaveProblem);
        Assert.Equal(At(-18, -12), Position(unknown));
        // Le point secret des contrebandiers, sans le fait qui le révèle : l'entrée (jamais la planque).
        EditSave(data => data["resume"] = new JsonObject { ["safePoint"] = "planque_des_contrebandiers", ["sector"] = "s07_06" });
        AdventureSession secret = Adventure(SavePath);
        Assert.Null(secret.SaveProblem);
        Assert.Equal(At(-18, -12), Position(secret));
        Assert.Equal("Place du village", secret.LastSafePoint);
        // Un secteur périmé (le point sûr a été déplacé par les données) : le point sûr fait foi, le secteur est réécrit.
        EditSave(data => data["resume"] = new JsonObject { ["safePoint"] = "place_du_bourg", ["sector"] = "s00_00" });
        AdventureSession stale = Adventure(SavePath);
        Assert.Equal(At(-1090, -40), Position(stale));
        stale.Save();
        WorldSave rewritten = SaveStore.Read(SavePath).Save!;
        Assert.Equal(("place_du_bourg", "s03_06"), (rewritten.Resume!.SafePoint, rewritten.Resume.Sector));
        // Un point de reprise mal formé : la sauvegarde est refusée comme toute sauvegarde invalide (copie de secours, sinon nouvelle partie).
        EditSave(data => data["resume"] = new JsonObject { ["safePoint"] = "Place Du Bourg" });
        Assert.False(SaveJsonReader.Read(File.ReadAllText(SavePath)).IsValid);
    }

    [Fact]
    public void Porte_voyage_et_interieur()
    {
        AdventureSession a = Adventure(SavePath);
        WalkToBourg(a);
        // Voyage rapide : la partie sauvegardée reprend au point sûr d'arrivée.
        Assert.Equal(TravelRefusal.None, a.Travel("zone.vallons", "place_du_village"));
        Assert.Equal("place_du_village", SaveStore.Read(SavePath).Save!.Resume!.SafePoint);
        a.Advance(0.05);
        Assert.Equal(TravelRefusal.None, a.Travel("zone.vallons", "place_du_bourg"));
        WorldSave traveled = SaveStore.Read(SavePath).Save!;
        Assert.Equal(("place_du_bourg", "s03_06"), (traveled.Resume!.SafePoint, traveled.Resume.Sector));
        // Porte de l'auberge : la partie est sauvegardée dans l'intérieur, à son point sûr (zone sans région : pas de secteur).
        a.Advance(0.05);
        Assert.True(WalkTo(a, -1098, -34));
        Assert.True(WalkTo(a, -1101, -31.5, 0.5));
        Assert.True(a.UseDoor());
        WorldSave inside = SaveStore.Read(SavePath).Save!;
        Assert.Equal(("zone.auberge", "coin_du_feu", null), (inside.Zone, inside.Resume!.SafePoint, inside.Resume.Sector));
        Assert.Equal("Coin du feu", a.LastSafePoint);
        AdventureSession again = Adventure(SavePath);
        Assert.True(again.Indoors);
        Assert.Equal("Coin du feu", again.LastSafePoint);
        // En ressortant : le point sûr le plus proche de la porte (la place du Bourg), écrit dans la sauvegarde ; la partie relancée y reprend.
        Assert.True(WalkTo(again, 0, -3.3, 0.5));
        Assert.True(again.UseDoor());
        Assert.False(again.Indoors);
        Assert.Equal("Place du Bourg", again.LastSafePoint);
        WorldSave outside = SaveStore.Read(SavePath).Save!;
        Assert.Equal(("zone.vallons", "place_du_bourg", "s03_06"), (outside.Zone, outside.Resume!.SafePoint, outside.Resume.Sector));
        AdventureSession back = Adventure(SavePath);
        Assert.Equal(At(-1090, -40), Position(back));
    }

    // --- Point sûr de reprise occupé (relecture indépendante de la PR #155) ---------------------------------------------------

    /// <summary>Le sanglier arrive au premier tick sur la place du Bourg (il passe avant le personnage, que le validateur ne protège pas d'une arrivée).</summary>
    private static void BoarOnTheBourg(JsonObject scenario)
    {
        JsonObject boar = scenario["data"]!["combatants"]!.AsArray().Single(c => (string)c!["id"]! == "sanglier")!.AsObject();
        boar["position"] = new JsonArray(-1090, -40);
        boar["arrivalMs"] = 0;
    }

    private (string Data, string Scenarios) CopyWithBoarOnTheBourg(bool deadly = false) => CopyWith(root =>
    {
        BoarOnTheBourg(root);
        if (deadly)
            foreach (JsonNode? attack in root["data"]!["combatants"]!.AsArray().Single(c => (string)c!["id"]! == "sanglier")!["attacks"]!.AsArray()) attack!["rawDamage"] = 100_000;
    });

    /// <summary>Données et scénarios copiés dans le dossier du test, le scénario des Vallons retouché.</summary>
    private (string Data, string Scenarios) CopyWith(Action<JsonObject> scenario)
    {
        string data = Path.Combine(_folder, "data", "v0"), scenarios = Path.Combine(_folder, "scenarios");
        foreach ((string from, string to) in new[] { (DataDirectory, data), (ScenariosDirectory, scenarios) })
            foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            {
                string target = Path.Combine(to, Path.GetRelativePath(from, file));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target, true);
            }
        string path = Path.Combine(scenarios, "zones", "vallons.json");
        JsonObject root = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        scenario(root);
        File.WriteAllText(path, root.ToJsonString());
        return (data, scenarios);
    }

    private static double Distance(GroundVector a, GroundVector b) => Math.Sqrt(Math.Pow((a.X.Raw - b.X.Raw) / 1e4, 2) + Math.Pow((a.Z.Raw - b.Z.Raw) / 1e4, 2));

    [Fact]
    public void Point_de_reprise_occupe_place_libre_la_plus_proche()
    {
        (string data, string scenarios) = CopyWithBoarOnTheBourg();
        AdventureSession a = Adventure(SavePath, data, scenarios);
        Assert.False(a.Stranded);   // nouvelle partie : l'entrée (le village) est libre
        a.Save();
        EditSave(d => d["resume"] = new JsonObject { ["safePoint"] = "place_du_bourg", ["sector"] = "s07_06" });
        WorldSave saved = SaveStore.Read(SavePath).Save!;
        // Le cas est réel : une session ouverte sur le point sûr même n'y arrive pas (le sanglier y est déjà).
        var exact = new WorldSession(saved, a.World.Definition!, ShippedData, Progression, ItemsCatalog, safePoint: "place_du_bourg");
        exact.Step();
        exact.Step();
        Assert.False(exact.Zone.Engine.View(AdventureSession.PlayerId).IsPresent);
        // Le jeu relancé : le personnage arrive à la place libre la plus proche du point sûr, sans erreur ni attente.
        AdventureSession again = Adventure(SavePath, data, scenarios);
        Assert.Null(again.SaveProblem);
        Assert.False(again.Stranded);
        Assert.False(again.MustContinue);
        Assert.True(again.World.Zone.Engine.View("sanglier").IsPresent);
        Assert.InRange(Distance(again.World.Zone.Engine.View("sanglier").Position!.Value, At(-1090, -40)), 0, 1.0);   // arrivé sur le point sûr (il a fait un pas depuis)
        GroundVector here = Position(again);
        Assert.NotEqual(At(-1090, -40), here);
        Assert.InRange(Distance(here, At(-1090, -40)), 0.5, 8.0);
        Assert.Equal("Place du Bourg", again.LastSafePoint);
        // C'est la place de la règle (fonction pure des données et de la sauvegarde), la même à chaque relance.
        (string? point, GroundVector? place) = WorldSession.ResumeArrival(saved, again.World.Definition!, Progression, again.World.Narrative!.Book, AdventureSession.ZoneId);
        Assert.Equal(("place_du_bourg", (GroundVector?)here), (point, place));
        Assert.Equal(here, Position(Adventure(SavePath, data, scenarios)));
    }

    [Fact]
    public void Voyage_et_reprise_apres_une_defaite_sur_un_point_sur_occupe()
    {
        // Sous-lot V2.28b : la règle d'arrivée du jeu relancé vaut pour toute session ouverte à un point sûr. Avant : le voyage et la reprise
        // après une défaite arrivaient sur le point sûr même, occupé (arrivée refusée, à réessayer sans fin).
        (string data, string scenarios) = CopyWithBoarOnTheBourg(deadly: true);
        AdventureSession a = Adventure(SavePath, data, scenarios);
        a.Save();
        // La place du Bourg est déjà découverte (clé au registre, dans l'ordre ordinal).
        EditSave(d =>
        {
            var keys = d["consumed"]!.AsArray().Select(k => (string)k!).Append("zone.vallons/safe/place_du_bourg").Distinct().OrderBy(k => k, StringComparer.Ordinal).ToArray();
            d["consumed"] = new JsonArray(keys.Select(k => (JsonNode?)JsonValue.Create(k)).ToArray());
        });
        a = Adventure(SavePath, data, scenarios);
        Assert.Equal(At(-18, -12), Position(a));
        // Voyage rapide vers le point sûr occupé : arrivée à la place libre la plus proche, à destination.
        Assert.Equal(TravelRefusal.None, a.Travel("zone.vallons", "place_du_bourg"));
        a.Advance(0.05);
        Assert.False(a.Stranded);
        GroundVector arrived = Position(a);
        Assert.InRange(Distance(arrived, At(-1090, -40)), 0.5, 8.0);
        Assert.Equal("Place du Bourg", a.LastSafePoint);
        Assert.Equal("place_du_bourg", SaveStore.Read(SavePath).Save!.Resume!.SafePoint);
        // Le sanglier, mortel ici, fait tomber le personnage ; la reprise rouvre une session au même point sûr, à la même place libre.
        for (int i = 0; i < 1200 && !a.World.IsDefeated; i++) a.Advance(0.05);
        Assert.True(a.World.IsDefeated);
        int opened = a.Opened;
        Assert.True(a.Continue());
        Assert.Equal(opened + 1, a.Opened);
        a.Advance(0.05);
        Assert.False(a.Stranded);
        Assert.False(a.World.IsDefeated);
        Assert.Equal(arrived, Position(a));
        Assert.Equal("Place du Bourg", a.LastSafePoint);
    }

    /// <summary>La sauvegarde écrite, avec la place du Bourg déjà découverte (clé au registre, dans l'ordre ordinal).</summary>
    private void DiscoverTheBourg() => EditSave(d =>
    {
        var keys = d["consumed"]!.AsArray().Select(k => (string)k!).Append("zone.vallons/safe/place_du_bourg").Distinct().OrderBy(k => k, StringComparer.Ordinal).ToArray();
        d["consumed"] = new JsonArray(keys.Select(k => (JsonNode?)JsonValue.Create(k)).ToArray());
    });

    [Fact]
    public void Voyage_vers_un_point_sur_sans_place_libre_refuse_rien_ne_change()
    {
        // Décision de Damien du 13 novembre 2026, 19 h 51 (« Non 2 pardon ») : aucune place libre autour de la destination (règle réduite à
        // deux anneaux pour l'essai, tous sous le sanglier) : le voyage est refusé, le personnage ne bouge pas. Refus atomique : ni position,
        // ni temps, ni session, ni sauvegarde, ni voyage compté ; un message le dit.
        (string data, string scenarios) = CopyWithBoarOnTheBourg();
        AdventureSession.Load(data, scenarios, SavePath, 2).Save();
        DiscoverTheBourg();
        AdventureSession a = AdventureSession.Load(data, scenarios, SavePath, 2);
        a.Advance(0.05);
        a.DrainMessages();
        string saved = File.ReadAllText(SavePath);
        (GroundVector where, long tick, int opened, string last) = (Position(a), a.Combat.Tick, a.Opened, a.LastSafePoint);
        WorldSession world = a.World;
        string state = SaveJsonReader.Write(a.World.Save());   // faits, quêtes, registre, inventaire, temps : tout l'état de la partie
        // Relecture indépendante de la PR #157 : l'écran du voyage le sait d'avance (bouton grisé avec la raison), sans rien changer.
        Assert.Equal(TravelRefusal.Blocked, a.CanTravel("zone.vallons", "place_du_bourg"));
        Assert.Equal(TravelRefusal.None, a.CanTravel("zone.vallons", "place_du_village") == TravelRefusal.AlreadyHere ? TravelRefusal.None : a.CanTravel("zone.vallons", "place_du_village"));
        Assert.Empty(a.DrainMessages());
        Assert.Equal(TravelRefusal.Blocked, a.Travel("zone.vallons", "place_du_bourg"));
        Assert.Equal(new[] { a.Text("text.ui.travel.blocked") }, a.DrainMessages());
        Assert.Same(world, a.World);
        Assert.Equal((where, tick, opened, last, 0), (Position(a), a.Combat.Tick, a.Opened, a.LastSafePoint, a.Travels));
        Assert.Equal(saved, File.ReadAllText(SavePath));
        Assert.Equal(state, SaveJsonReader.Write(a.World.Save()));
        a.Advance(0.05);
        Assert.Equal((where, false), (Position(a), a.Stranded));
        // Avec la règle du jeu (8 m), la même destination a une place libre : on y arrive.
        AdventureSession full = AdventureSession.Load(data, scenarios, SavePath);
        full.Advance(0.05);
        Assert.Equal(TravelRefusal.None, full.CanTravel("zone.vallons", "place_du_bourg"));
        Assert.Equal(TravelRefusal.None, full.Travel("zone.vallons", "place_du_bourg"));
        full.Advance(0.05);
        Assert.False(full.Stranded);
        Assert.Equal("Place du Bourg", full.LastSafePoint);
        Assert.InRange(Distance(Position(full), At(-1090, -40)), 0.5, 8.0);
    }

    [Fact]
    public void Couvre_feu_vers_un_point_sur_occupe()
    {
        // Relecture indépendante de la PR #156 : le couvre-feu suit la règle d'arrivée entière. Le sanglier arrive sur la place du village
        // (point sûr du couvre-feu, et entrée de la zone).
        (string data, string scenarios) = CopyWith(root =>
        {
            JsonObject boar = root["data"]!["combatants"]!.AsArray().Single(c => (string)c!["id"]! == "sanglier")!.AsObject();
            boar["position"] = new JsonArray(-18, -12);
            boar["arrivalMs"] = 0;
        });
        AdventureSession.Load(data, scenarios, SavePath).Save();
        // La nuit, au Bourg, haï de la garde.
        WorldSave fresh = SaveStore.Read(SavePath).Save!;
        SavedStory story = fresh.Character!.Story;
        SavedCharacter hated = fresh.Character.WithStory(new SavedStory(story.Facts, story.Quests, story.Trust, story.Discoveries, story.Tracked, story.Guild, story.Hunted,
            new Dictionary<string, int> { ["guard"] = -700 }, story.Festivals));
        var night = new WorldSave(fresh.Zone, 130_000, fresh.Sessions, fresh.Consumed.Append("zone.vallons/safe/place_du_bourg"), hated, resume: new SavedResume("place_du_bourg", "s07_06"));
        SaveStore.Write(SavePath, night);
        // Règle du jeu : reconduit à la place libre la plus proche de la place du village, sans attente.
        AdventureSession a = AdventureSession.Load(data, scenarios, SavePath);
        a.Advance(0.05);
        Assert.Equal(1, a.Expulsions);
        a.Advance(0.05);
        Assert.False(a.Stranded);
        Assert.Equal("Place du village", a.LastSafePoint);
        Assert.InRange(Distance(Position(a), At(-18, -12)), 0.5, 8.0);
        // Aucune place libre autour (règle réduite à deux anneaux) : le point sûr du couvre-feu est l'entrée ; dernier recours, sans exception :
        // l'arrivée y est refusée, la partie le dit, et une reprise réessaie.
        SaveStore.Write(SavePath, night);
        AdventureSession b = AdventureSession.Load(data, scenarios, SavePath, 2);
        b.Advance(0.05);
        Assert.Equal(1, b.Expulsions);
        b.Advance(0.05);
        Assert.True(b.Stranded);
        Assert.Contains("Une créature occupe le point sûr : impossible d'y arriver pour l'instant.", b.DrainMessages());
        Assert.True(b.Continue());
        b.Advance(0.05);
        Assert.True(b.Stranded);
        Assert.Equal(1, b.Expulsions);
    }

    [Fact]
    public void Halte_a_chaque_point_sur_la_session_rouvre_au_meme_point()
    {
        // Relecture indépendante de la PR #156 : la reprise (halte, défaite) passe à la règle d'arrivée le point sûr que la session tient,
        // toujours un point sûr de sa zone : aucun cas réel ne le remplace par l'entrée, sauf la règle elle-même (aucune place libre).
        // Propriété : à chaque point sûr des Vallons, la planque secrète révélée comprise, la halte rouvre la session au même point.
        AdventureSession.Load(DataDirectory, ScenariosDirectory, SavePath).Save();
        WorldSave fresh = SaveStore.Read(SavePath).Save!;
        ZoneDefinition zone = V11TestData.Zone();
        StoryBook book = Book(zone);
        SavedStory story = fresh.Character!.Story;
        SavedCharacter knowing = fresh.Character.WithStory(new SavedStory(story.Facts.Concat(book.Reputation.Hidden.Select(h => h.Fact)), story.Quests, story.Trust,
            story.Discoveries, story.Tracked, story.Guild, story.Hunted, story.Reputation, story.Festivals));
        var rested = new List<string>();
        foreach (SafePoint point in zone.SafePoints)
        {
            SaveStore.Write(SavePath, new WorldSave(fresh.Zone, fresh.WorldTick, fresh.Sessions, fresh.Consumed, knowing, resume: new SavedResume(point.Id, "s07_06")));
            AdventureSession a = Adventure(SavePath);
            Assert.Equal(point.Position, Position(a));
            Assert.Equal(point.Name, a.LastSafePoint);
            if (!a.CanRest) continue;   // un ennemi à moins de 12 m : pas de halte ici
            int opened = a.Opened;
            Assert.True(a.Rest());
            a.Advance(0.05);
            Assert.Equal((opened + 1, point.Position, point.Name), (a.Opened, Position(a), a.LastSafePoint));
            Assert.Equal(point.Id, SaveStore.Read(SavePath).Save!.Resume!.SafePoint);
            rested.Add(point.Id);
        }
        Assert.Contains("place_du_village", rested);
        Assert.Contains("place_du_bourg", rested);
        Assert.Contains(book.Reputation.Hidden.Single().SafePoint, rested);
        Assert.True(rested.Count >= 4, string.Join(", ", rested));
    }

    [Fact]
    public void Regle_d_arrivee_de_la_reprise_et_repli_sur_l_entree()
    {
        ZoneDefinition busy = V11TestData.Zone(scenario: BoarOnTheBourg), calm = V11TestData.Zone();
        WorldSave Save(ZoneDefinition zone, string? safePoint) =>
            new WorldSave(zone.Id, 0, 0, new[] { PlayerCharacters.PlacesKey }, Hero(), resume: safePoint is null ? null : new SavedResume(safePoint, "s07_06"));
        // Point sûr libre : le point sûr même (aucune place à part) ; rien à reprendre : l'entrée.
        Assert.Equal(("place_du_bourg", (GroundVector?)null), WorldSession.ResumeArrival(Save(calm, "place_du_bourg"), calm, Progression));
        Assert.Equal(((string?)null, (GroundVector?)null), WorldSession.ResumeArrival(Save(calm, null), calm, Progression));
        Assert.Equal(((string?)null, (GroundVector?)null), WorldSession.ResumeArrival(Save(calm, "nulle_part"), calm, Progression));
        // Point sûr occupé : la première place libre des anneaux de 0,5 m (ordre fixe : l'est d'abord), hors de l'emprise du sanglier.
        (string? point, GroundVector? place) = WorldSession.ResumeArrival(Save(busy, "place_du_bourg"), busy, Progression);
        Assert.Equal("place_du_bourg", point);
        Assert.NotNull(place);
        Assert.Equal(At(-1090, -40).Z, place!.Value.Z);
        Assert.True(place.Value.X > At(-1090, -40).X);
        Assert.Equal(place, WorldSession.ResumeArrival(Save(busy, "place_du_bourg"), busy, Progression).Place);   // déterministe
        // Les autres points sûrs de la même zone ne sont pas touchés.
        Assert.Equal(("place_du_village", (GroundVector?)null), WorldSession.ResumeArrival(Save(busy, "place_du_village"), busy, Progression));
        // Aucune place libre dans les anneaux (ici réduits à 0,5 m, tous sous le sanglier) : l'entrée de la zone, sans erreur.
        Assert.Equal(((string?)null, (GroundVector?)null), WorldSession.ResumeArrival(Save(busy, "place_du_bourg"), busy, Progression, null, null, rings: 1));
        Assert.Equal(((string?)null, (GroundVector?)null), WorldSession.ResumeArrival(Save(busy, "place_du_bourg"), busy, Progression, null, null, rings: 0));
        // La règle seule : une place hors de l'aire à plus de 8 m n'a aucune place libre ; une place libre est rendue telle quelle.
        Fixed r = WorldSession.CharacterRadius;
        Assert.Null(WorldSession.FreeArrival(calm.Setup, Array.Empty<EdS.Domain.Combat.CombatantSetup>(), At(-1920, 0), r));   // V2.28c : hors de la région
        Assert.Equal(At(-1090, -40), WorldSession.FreeArrival(calm.Setup, Array.Empty<EdS.Domain.Combat.CombatantSetup>(), At(-1090, -40), r));
        Assert.Throws<ArgumentNullException>(() => WorldSession.ResumeArrival(Save(calm, null), calm, null!));
        // La session n'accepte une place d'arrivée qu'autour de son point sûr (8 m), jamais avec une porte.
        var aside = new WorldSession(Save(busy, null), busy, ShippedData, Progression, ItemsCatalog, safePoint: "place_du_bourg", place: place);
        aside.Step();
        aside.Step();
        Assert.True(aside.Zone.Engine.View("bastion").IsPresent);
        Assert.Equal(place, aside.Zone.Engine.View("bastion").Position);
        Assert.Equal("place_du_bourg", aside.LastSafePoint);
        Assert.Throws<ArgumentException>(() => new WorldSession(Save(calm, null), calm, ShippedData, Progression, ItemsCatalog, safePoint: "place_du_bourg", place: At(-1081.9, -40)));
        Assert.Throws<ArgumentException>(() => new WorldSession(Save(calm, null), calm, ShippedData, Progression, ItemsCatalog, door: "porte_auberge", place: At(-1101, -30)));
    }

    [Fact]
    public void Donnees_livrees_aucun_point_sur_n_est_occupe_au_debut_d_une_session()
    {
        // Avec les données livrées, le repli ne sert jamais : le validateur des zones refuse une créature de départ ou une forme de chef sur
        // un point sûr, et aucune créature n'y arrive au premier tick. Propriété : à chaque heure du monde sur quatre jours (nuits, attaque
        // du hameau, faille, chasse de l'aube : niveau 12), chaque point sûr est libre ; un échantillon de sessions le confirme au moteur.
        ZoneDefinition zone = V11TestData.Zone();
        StoryBook story = Book(zone);
        long xp = Enumerable.Range(0, 100_000).Select(i => (long)i * 10).First(x => Progression.LevelFor(x) >= 12);
        SavedCharacter hero = Hero().WithXp(xp).WithStory(new SavedStory(story.Reputation.Hidden.Select(h => h.Fact)));
        int sessions = 0;
        for (int hour = 0; hour < 96; hour++)
            foreach (SafePoint point in zone.SafePoints)
            {
                var save = new WorldSave(zone.Id, hour * 9000L, 3, new[] { PlayerCharacters.PlacesKey }, hero, resume: new SavedResume(point.Id));
                Assert.Equal((point.Id, (GroundVector?)null), WorldSession.ResumeArrival(save, zone, Progression, story, zone.Id));
                if (hour % 8 != 5) continue;   // 13 h, 21 h (attaque du hameau), 5 h (aube) : sessions jouées
                var session = new WorldSession(save, zone, ShippedData, Progression, ItemsCatalog, story, safePoint: point.Id);
                session.Step();
                session.Step();
                Assert.True(session.Zone.Engine.View("bastion").IsPresent, $"{point.Id}, heure {hour}");
                sessions++;
            }
        Assert.Equal(12 * zone.SafePoints.Count, sessions);
    }

    [Fact]
    public void Halte_et_reprise_comme_avant()
    {
        AdventureSession a = Adventure(SavePath);
        WalkToBourg(a);
        Assert.True(a.CanRest);
        int opened = a.Opened;
        Assert.True(a.Rest());
        a.Advance(0.05);
        Assert.Equal((opened + 1, At(-1090, -40)), (a.Opened, Position(a)));
        Assert.Equal("place_du_bourg", SaveStore.Read(SavePath).Save!.Resume!.SafePoint);
    }
}
