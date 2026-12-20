using System.Text.Json.Nodes;
using EdS.Data.Characters;
using EdS.Data.Dungeons;
using EdS.Data.Exploration;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Validation;
using EdS.Data.Zones;
using EdS.Domain.Combat;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.21 (donjons au max) : le catalogue des donjons (<c>dungeons.json</c>, version 1) et son validateur unique à chemin précis ; les
/// scénarios des pièges ; la sauvegarde v37 (<c>character.erance</c>).
/// </summary>
[Trait("Category", "World")]
public sealed class V321DonjonsTests
{
    internal static IReadOnlyList<ZoneDefinition> Linked { get; } = new[] { GrandeCarteLieux.Vallons.Value }.Concat(V16TestData.Interiors).ToList();

    internal static ExplorationBook Exploration { get; } = ExplorationJsonReader.ReadFile(ExplorationJsonReader.PathIn(DataDirectory), Linked, ItemsCatalog, Texts).Book!;

    private static string Shipped => File.ReadAllText(DungeonJsonReader.PathIn(DataDirectory));

    internal static DungeonLoadResult Read(Action<JsonObject>? mutate = null)
    {
        JsonObject root = JsonNode.Parse(Shipped)!.AsObject();
        mutate?.Invoke(root["data"]!.AsObject());
        return DungeonJsonReader.Read(root.ToJsonString(), Linked, ItemsCatalog, Texts, ScenariosDirectory, ShippedData, Exploration);
    }

    internal static DungeonBook Book { get; } = Read().Book!;

    [Fact]
    public void Donnees_livrees_valides_et_chaque_donjon_a_ses_pieges()
    {
        DungeonLoadResult r = Read();
        Assert.True(r.IsValid, r.Report.ToString());
        Assert.Equal((2, 46, 37), (DungeonValidator.CurrentSchemaVersion, SaveValidator.CurrentSchemaVersion, SaveValidator.EranceSince));   // V3.22 : l'arène du camp prend la 38 ; V3.24.4 : donjons en version 2 (Héroïque) ; V3.24.6 : sauvegarde 46 (échoppes)
        Assert.Equal(7, r.Book!.Dungeons.Count);
        Assert.True(MiniJsonSchema.Load(Path.Combine(AppContext.BaseDirectory, "data", "schemas", "dungeons.schema.json")).IsValid(System.Text.Json.JsonDocument.Parse(Shipped).RootElement));
        foreach (Dungeon d in r.Book.Dungeons)
        {
            Assert.True(r.Book.Traps.Count(t => d.Zones.Contains(t.Zone)) >= 2, d.Id);
            foreach (string z in d.Zones.Where(z => Linked.First(l => l.Id == z).Doors.Count > 0 && z != "zone.crypte_reliquaire"))
                Assert.True(r.Book.Traps.Any(t => t.Zone == z), $"{d.Id} : aucun piège dans {z}");
        }
        // Les six genres de pièges sont là ; la marée n'est que dans les grottes noyées.
        Assert.Equal(6, r.Book.Traps.Select(t => t.Kind).Distinct().Count());
        Assert.All(r.Book.Traps.Where(t => t.Tide), t => Assert.StartsWith("zone.grottes_noyees", t.Zone));
    }

    [Theory]
    [InlineData("team", "\"pieges\"", "\"echos\"", "équipe")]
    [InlineData("health", null, "500", "immortel")]
    [InlineData("speed", "0.1", "3", "ne bouge pas")]
    [InlineData("shape", "\"circle\"", "\"target\"", "zone annoncée")]
    [InlineData("rawDamage", "14", "80", "dégâts bruts")]
    [InlineData("radius_attack", "1.5", "9", "portée")]
    public void Combattant_de_piege_hors_des_regles_refuse_au_chemin_du_piege(string field, string? from, string to, string why)
    {
        string dir = Path.Combine(Path.GetTempPath(), "eds_v321_" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(dir, "zones"));
            foreach (string f in Directory.GetFiles(Path.Combine(ScenariosDirectory, "zones"))) File.Copy(f, Path.Combine(dir, "zones", Path.GetFileName(f)));
            string path = Path.Combine(dir, "zones", "crypte_chapelle_pieges.json");
            JsonObject s = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            JsonObject trap = s["data"]!["combatants"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string)c["id"]! == "piege_dalles_des_humbles");
            JsonObject attack = trap["attacks"]![0]!.AsObject();
            switch (field)
            {
                case "health": trap["health"] = JsonNode.Parse(to); break;
                case "shape": attack["shape"] = JsonNode.Parse(to); attack.Remove("center"); attack.Remove("radius"); attack.Remove("telegraphMs"); attack["range"] = 1.2; break;
                case "rawDamage": attack["rawDamage"] = JsonNode.Parse(to); break;
                case "radius_attack": attack["radius"] = JsonNode.Parse(to); attack["telegraphMs"] = 3000; break;
                default: trap[field] = JsonNode.Parse(to); break;
            }
            _ = from;
            File.WriteAllText(path, s.ToJsonString());
            DungeonLoadResult r = DungeonJsonReader.Read(Shipped, Linked, ItemsCatalog, Texts, dir, ShippedData, Exploration);
            Assert.False(r.IsValid);
            ValidationError e = Assert.Single(r.Report.Errors);
            int index = Book.Traps.ToList().FindIndex(t => t.Id == "dalles_des_humbles");
            Assert.Equal($"$.data.traps[{index}].scenario", e.Path);
            Assert.Contains(why, e.Message, StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Refus_du_catalogue_au_chemin_precis()
    {
        int dalles = Book.Traps.ToList().FindIndex(t => t.Id == "dalles_des_humbles");
        void Refused(Action<JsonObject> mutate, string path, ValidationCode code)
        {
            DungeonLoadResult r = Read(mutate);
            Assert.False(r.IsValid);
            Assert.Contains(r.Report.Errors, e => e.Path == path && e.Code == code);
        }
        Refused(d => d["traps"]![dalles]!["kind"] = "foudre", $"$.data.traps[{dalles}].kind", ValidationCode.InvalidValue);
        Refused(d => d["traps"]![dalles]!["notice"] = 40, $"$.data.traps[{dalles}].notice", ValidationCode.OutOfRange);
        Refused(d => d["traps"]![dalles]!["disarm"]!["position"] = new JsonArray(-25, 2), $"$.data.traps[{dalles}].disarm.position", ValidationCode.InvalidValue);
        Refused(d => d["traps"]![dalles]!["tide"] = true, $"$.data.traps[{dalles}].tide", ValidationCode.InvalidValue);
        Refused(d => d["traps"]![dalles]!["scenario"] = "../zones/x", $"$.data.traps[{dalles}].scenario", ValidationCode.InvalidValue);
        Refused(d => d["traps"]![dalles]!["id"] = Book.Traps[0].Id, $"$.data.traps[{dalles}].id", ValidationCode.DuplicateId);
        Refused(d => d["erance"]!["percents"] = new JsonArray(150, 140), "$.data.erance.percents[1]", ValidationCode.InvalidValue);
        Refused(d => d["erance"]!["percents"] = new JsonArray(100), "$.data.erance.percents[0]", ValidationCode.OutOfRange);
        Refused(d => d["dungeons"]![0]!["chief"]!["id"] = "personne", "$.data.dungeons[0].chief.id", ValidationCode.UnknownReference);
        Refused(d => d["dungeons"]![0]!["seal"]!["position"] = new JsonArray(0, -2), "$.data.dungeons[0].seal.position", ValidationCode.InvalidValue);
        Refused(d => d["dungeons"]![1]!["zones"]!.AsArray().Add("zone.grotte_cascade"), "$.data.dungeons[1].zones[3]", ValidationCode.DuplicateId);
        Refused(d => d["dungeons"]![0]!["zones"] = new JsonArray("zone.vallons"), "$.data.dungeons[0].zones[0]", ValidationCode.InvalidValue);
        Refused(d => d["dungeons"]![0]!["first"] = new JsonObject(), "$.data.dungeons[0].first", ValidationCode.InvalidValue);
    }

    /// <summary>
    /// Zone de déclenchement d'un piège pour qui passe : sa distance d'engagement (bords : son rayon et celui du héros), ou, pour un piège
    /// qui tourne sans attendre, la portée de son danger ; plus 0,5 m de marge.
    /// </summary>
    internal static ((double X, double Z) At, double Radius) TriggerDisk(DungeonTrap t)
    {
        double hero = Math.Max(ZoneValidator.CharacterRadius.Raw / 1e4, 0.9);
        double r = t.Template.Behavior!.AggroRange is { } aggro ? aggro.Raw / 1e4 + t.Template.Placement!.Radius.Raw / 1e4 + hero : t.Reach.Raw / 1e4 + hero;
        return (GrandeCarteLieux.P(t.Position), r + 0.5);
    }

    public static IEnumerable<object[]> TrappedLevels() => Book.Traps.Select(t => t.Zone).Distinct().Select(z => new object[] { z });

    /// <summary>
    /// Jamais sur le chemin obligatoire sans moyen de l'éviter : de l'entrée de chaque niveau à chaque porte et à chaque chef, il existe un
    /// chemin qui ne déclenche aucun piège et reste hors de l'aggro des créatures ajoutées au V3.18 (rencontres de côté) ; le mécanisme (ou le
    /// levier) de chaque piège se rejoint sans déclencher un autre piège.
    /// </summary>
    [Theory]
    [MemberData(nameof(TrappedLevels))]
    public void Chaque_niveau_se_traverse_sans_declencher_un_piege(string zoneId)
    {
        ZoneDefinition zone = Linked.First(z => z.Id == zoneId);
        List<DungeonTrap> traps = Book.TrapsIn(zoneId).ToList();
        var disks = traps.Select(TriggerDisk).ToList();
        (double X, double Z) origin = GrandeCarteLieux.P(zone.Setup.Space!.Min);
        int Cell((double X, double Z) p, int[,] field, int w, int h)
        {
            int best = int.MaxValue;
            int ci = (int)Math.Round((p.X - origin.X) / 0.5), cj = (int)Math.Round((p.Z - origin.Z) / 0.5);
            for (int di = -3; di <= 3; di++)
                for (int dj = -3; dj <= 3; dj++)
                    if (ci + di >= 0 && cj + dj >= 0 && ci + di < w && cj + dj < h) best = Math.Min(best, field[ci + di, cj + dj]);
            return best;
        }
        (double X, double Z) entry = GrandeCarteLieux.P(zone.Entry.Position);
        foreach ((string name, (double X, double Z) at, string? _) in V318ParcoursTests.Targets(zone))
        {
            (int[,] field, int w, int h) = V318ParcoursTests.FieldTo(zone, at, true, disks);
            Assert.True(Cell(entry, field, w, h) != int.MaxValue, $"{zoneId} / {name} : aucun chemin sans piège");
        }
        foreach (DungeonTrap t in traps)
        {
            var others = traps.Where(o => o != t || t.Disarm.Kind == DisarmKind.Lever).Select(TriggerDisk).ToList();
            (int[,] field, int w, int h) = V318ParcoursTests.FieldTo(zone, GrandeCarteLieux.P(t.Disarm.Position), false, others);
            Assert.True(Cell(entry, field, w, h) != int.MaxValue, $"{zoneId} / {t.Id} : mécanisme injoignable sans déclencher un piège");
        }
    }

    /// <summary>
    /// Jamais sur le chemin obligatoire : le héros d'essai du V3.18 suit le même chemin (qui contourne les pièges) vers chaque porte et chaque
    /// chef, avec et sans les pièges : même issue (cible atteinte ou non, héros tombé ou non). Le déroulement est le même au pas près dans
    /// presque tous les niveaux ; un combat contre des créatures qui le tirent près d'un piège peut différer (le piège frappe ce qui reste dans
    /// son annonce, et les zones du héros le touchent comme un ennemi immortel) : c'est voulu, un piège se retourne aussi contre l'imprudent.
    /// </summary>
    [Theory]
    [MemberData(nameof(TrappedLevels))]
    public void Le_chemin_de_chaque_cible_se_joue_pareil_avec_les_pieges(string zoneId)
    {
        ZoneDefinition zone = Linked.First(z => z.Id == zoneId);
        foreach ((string name, (double X, double Z) at, string? chief) in V318ParcoursTests.Targets(zone))
        {
            int level = zone.Places.Where(p => at.X >= GrandeCarteLieux.P(p.Min).X && at.X <= GrandeCarteLieux.P(p.Max).X && at.Z >= GrandeCarteLieux.P(p.Min).Z
                && at.Z <= GrandeCarteLieux.P(p.Max).Z).Select(p => p.MinLevel).DefaultIfEmpty(zone.Places[0].MinLevel).Max();
            V318ParcoursTests.Run with = V318ParcoursTests.Cross(zone, zone, at, level, chief, 2_500, Book);
            V318ParcoursTests.Run without = V318ParcoursTests.Cross(zone, zone, at, level, chief, 2_500, Book, armed: false);
            Assert.True((without.Reached, without.Died) == (with.Reached, with.Died), $"{zoneId} / {name} : sans pièges {without}, avec {with}");
        }
    }

    /// <summary>
    /// Les gardes voulues : une découverte qu'un piège garde exprès (il faut le voir, l'éviter ou le désarmer pour la prendre). Toute autre
    /// découverte d'un niveau piégé est hors des zones de déclenchement, avec au moins <see cref="SpotMargin"/> m de marge.
    /// </summary>
    private static readonly (string Spot, string Trap)[] Guarded =
    {
        ("treasure.reliquaire_du_bedeau", "voute_des_bedeaux"),   // le reliquaire du V3.19, sous la voûte qui s'effondre : la garde du caveau
    };

    /// <summary>Marge (m) entre une découverte non gardée et la zone de déclenchement d'un piège (qui compte déjà 0,5 m de marge).</summary>
    private const double SpotMargin = 0.5;

    /// <summary>Les places à atteindre d'une découverte : les éléments d'une énigme, les traces et la tanière d'une chasse, sinon sa place.</summary>
    private static IEnumerable<(string Name, (double X, double Z) At)> Spots(Discovery d) => d switch
    {
        Puzzle p => p.Elements.Select(e => (d.Key + "." + e.Id, GrandeCarteLieux.P(e.Position))),
        Hunt h => h.Steps.Select((s, i) => (d.Key + ".trace" + i, GrandeCarteLieux.P(s.Position))).Append((d.Key + ".taniere", GrandeCarteLieux.P(h.Den.Position))),
        _ => new[] { (d.Key, GrandeCarteLieux.P(d.Position)) },
    };

    /// <summary>
    /// Relecture indépendante de la PR #368 : trésors, pierres, éléments d'énigme et traces des niveaux piégés se rejoignent depuis l'entrée
    /// sans déclencher de piège (sauf le piège qui garde exprès), et, sauf garde voulue, sont hors de toute zone de déclenchement, avec de la
    /// marge.
    /// </summary>
    [Theory]
    [MemberData(nameof(TrappedLevels))]
    public void Decouvertes_des_niveaux_pieges_atteignables_et_hors_des_declenchements(string zoneId)
    {
        ZoneDefinition zone = Linked.First(z => z.Id == zoneId);
        List<DungeonTrap> traps = Book.TrapsIn(zoneId).ToList();
        (double X, double Z) origin = GrandeCarteLieux.P(zone.Setup.Space!.Min), entry = GrandeCarteLieux.P(zone.Entry.Position);
        var problems = new List<string>();
        var spots = Exploration.All.Where(d => d.Zone == zoneId).SelectMany(Spots).ToList();
        foreach ((string name, (double X, double Z) at) in spots)
        {
            var guards = Guarded.Where(g => name == g.Spot || name.StartsWith(g.Spot + ".", StringComparison.Ordinal)).Select(g => g.Trap).ToList();
            foreach (DungeonTrap t in traps)
            {
                ((double X, double Z) c, double r) = TriggerDisk(t);
                double d = Math.Sqrt((c.X - at.X) * (c.X - at.X) + (c.Z - at.Z) * (c.Z - at.Z));
                if (!guards.Contains(t.Id) && d < r + SpotMargin) problems.Add($"{name} à {d:0.00} m de {t.Id} (déclenchement {r:0.00} m + {SpotMargin} de marge)");
            }
            var disks = traps.Where(t => !guards.Contains(t.Id)).Select(TriggerDisk).ToList();
            (int[,] field, int w, int h) = V318ParcoursTests.FieldTo(zone, at, false, disks);
            int ci = (int)Math.Round((entry.X - origin.X) / 0.5), cj = (int)Math.Round((entry.Z - origin.Z) / 0.5), best = int.MaxValue;
            for (int di = -3; di <= 3; di++)
                for (int dj = -3; dj <= 3; dj++)
                    if (ci + di >= 0 && cj + dj >= 0 && ci + di < w && cj + dj < h) best = Math.Min(best, field[ci + di, cj + dj]);
            if (best == int.MaxValue) problems.Add($"{name} : injoignable depuis l'entrée sans déclencher de piège");
        }
        Assert.True(problems.Count == 0, zoneId + " : " + string.Join(" ; ", problems));
        Assert.All(Guarded, g => Assert.NotNull(Book.TrapOf(g.Trap)));
    }

    // --- Sauvegarde v37 ------------------------------------------------------------------------------------------------------------

    private static string SaveText(SavedErance erance) =>
        SaveJsonReader.Write(new WorldSave("zone.vallons", 12, 1, Array.Empty<string>(),
            V321DonjonsMondeTests.HeroAt(7).WithErance(erance)));

    /// <summary>
    /// La v37 se chaîne après la v36 de la forge poussée (V3.20) : une partie de la version 36 avec une pièce forgée (amélioration, pierres,
    /// rune) portée et une autre dans le sac, l'exploration, les collections et un sac porté, se relit puis se réécrit en 37 octet pour octet
    /// (rien de perdu) ; un réveil y est refusé, au chemin précis ; en 37, réveil et pièces forgées vont ensemble.
    /// </summary>
    [Fact]
    public void Sauvegarde_v36_avec_forge_exploration_collections_et_sacs_reecrite_en_37_sans_perte()
    {
        var collections = new SavedCollections(new[] { new KeyValuePair<string, long>("species.loup", 9) }, new[] { "exploit.premiers_pas" },
            new[] { "book.contes_de_la_veillee" }, new[] { "trophy.croc_gris" }, null);
        var exploration = new SavedExploration(new[] { "puzzle.gisants_de_la_galerie", "stone.pierre_des_vergers" },
            new[] { new KeyValuePair<string, int>("harde_des_bergers", 2) });
        SavedCharacter hero = V321DonjonsMondeTests.HeroAt(12);
        var forged = new ItemStack("item.epee_de_garde", 1, null, ItemQuality.Normal, null, null, 3, new[] { "item.grenat_taille" }, "item.rune_d_aube");
        var bagged = new ItemStack("item.epee_de_garde", 1, null, ItemQuality.Normal, null, 40, 1, null, null);
        hero = hero.WithItems(new[] { bagged, new ItemStack("item.potion_de_soin", 3) },
                hero.Equipment.ToDictionary(e => e.Key, e => e.Key == "weapon" ? forged : hero.WornInstance(e.Key)!))
            .WithCollections(collections).WithBags(new[] { "item.besace_de_toile" }).WithExploration(exploration);
        string v37 = SaveJsonReader.Write(new WorldSave("zone.crypte_abbaye", 40, 2, new[] { PlayerCharacters.PlacesKey }, hero));
        Assert.Contains(SaveVersion.Current, v37, StringComparison.Ordinal);
        Assert.Contains("\"upgrade\": 3", v37, StringComparison.Ordinal);
        Assert.Contains("\"rune\": \"item.rune_d_aube\"", v37, StringComparison.Ordinal);
        Assert.DoesNotContain("\"erance\"", v37, StringComparison.Ordinal);
        string v36 = v37.Replace(SaveVersion.Current, "\"schemaVersion\": 36", StringComparison.Ordinal);
        SaveLoadResult r = SaveJsonReader.Read(v36);
        Assert.True(r.IsValid, r.Report.ToString());
        Assert.True(r.Save!.Migrated);
        Assert.Equal(v37, SaveJsonReader.Write(r.Save));   // octet pour octet : forge, exploration, collections, sacs gardés
        SavedCharacter back = r.Save.Character!;
        Assert.Equal((3, "item.rune_d_aube"), (back.WornInstance("weapon")!.Upgrade, back.WornInstance("weapon")!.Rune));
        Assert.Equal(new[] { "item.grenat_taille" }, back.WornInstance("weapon")!.Gems);
        Assert.Equal((9L, "item.besace_de_toile", 2), (back.Collections.WinsOf("species.loup"), back.Bags.Single(), back.Exploration.StageOf("harde_des_bergers")));
        Assert.True(back.Erance.IsEmpty);
        // Un réveil en v36 : champ inconnu, au chemin précis ; en v37, il va avec tout le reste.
        string awake = SaveJsonReader.Write(new WorldSave("zone.crypte_abbaye", 40, 2, new[] { PlayerCharacters.PlacesKey },
            hero.WithErance(SavedErance.Empty.WithAwakened("abbaye", 2))));
        SaveLoadResult early = SaveJsonReader.Read(awake.Replace(SaveVersion.Current, "\"schemaVersion\": 36", StringComparison.Ordinal));
        Assert.False(early.IsValid);
        Assert.Contains(early.Report.Errors, e => e.Path == "$.data.character.erance" && e.Code == ValidationCode.UnknownField);
        SaveLoadResult now = SaveJsonReader.Read(awake);
        Assert.True(now.IsValid, now.Report.ToString());
        Assert.Equal((2, 3), (now.Save!.Character!.Erance.Of("abbaye")!.Active, now.Save.Character.WornInstance("weapon")!.Upgrade));
        Assert.Equal(awake, SaveJsonReader.Write(now.Save));
    }

    /// <summary>
    /// Les chefs renforcés gardent leurs tables de butin (celles des chefs des dessous données par la forge poussée, V3.20) : le réveil ne
    /// change que leurs PV et leurs dégâts.
    /// </summary>
    [Fact]
    public void Chefs_renforces_gardent_leur_butin()
    {
        int seen = 0;
        foreach (Dungeon d in Book.Dungeons)
            foreach (string id in d.Zones)
            {
                ZoneDefinition zone = Linked.First(z => z.Id == id);
                ZoneDefinition awake = zone.Awakened(Book.Erance.PercentOf(3));
                Assert.Equal(zone.Chiefs.Select(c => (c.Id, c.Loot, c.Fact)), awake.Chiefs.Select(c => (c.Id, c.Loot, c.Fact)));
                Assert.Equal(zone.Boss?.Loot, awake.Boss?.Loot);
                seen += zone.Chiefs.Count(c => c.Loot != null && c.Loot.StartsWith("loot.chef_", StringComparison.Ordinal));
            }
        Assert.True(seen > 0);   // des tables propres aux chefs (forge poussée) sont bien là
    }

    [Theory]
    [InlineData(33)]
    [InlineData(34)]
    [InlineData(35)]
    [InlineData(36)]
    public void Sauvegarde_ancienne_lue_sans_reveil_et_reecrite_en_37(int version)
    {
        string current = SaveText(SavedErance.Empty);
        Assert.DoesNotContain("\"erance\"", current, StringComparison.Ordinal);
        SaveLoadResult old = SaveJsonReader.Read(current.Replace(SaveVersion.Current, $"\"schemaVersion\": {version}", StringComparison.Ordinal));
        Assert.True(old.IsValid, old.Report.ToString());
        Assert.True(old.Save!.Character!.Erance.IsEmpty);
        Assert.Equal(current, SaveJsonReader.Write(old.Save));
        // Un réveil dans une version d'avant : champ inconnu, au chemin précis.
        string awake = SaveText(SavedErance.Empty.WithAwakened("chapelle", 1));
        SaveLoadResult refused = SaveJsonReader.Read(awake.Replace(SaveVersion.Current, $"\"schemaVersion\": {version}", StringComparison.Ordinal));
        Assert.Contains(refused.Report.Errors, e => e.Path == "$.data.character.erance" && e.Code == ValidationCode.UnknownField);
    }

    [Theory]
    [InlineData("{\"chapelle\": {\"active\": 1}}", null, null)]
    [InlineData("{\"chapelle\": {\"wins\": 2, \"day\": 14}, \"mine\": {\"wins\": 1, \"day\": 3, \"active\": 2}}", null, null)]
    [InlineData("{}", "$.data.character.erance", ValidationCode.InvalidValue)]
    [InlineData("{\"chapelle\": {}}", "$.data.character.erance.chapelle", ValidationCode.InvalidValue)]
    [InlineData("{\"chapelle\": {\"wins\": 0, \"active\": 1}}", "$.data.character.erance.chapelle.wins", ValidationCode.OutOfRange)]
    [InlineData("{\"chapelle\": {\"wins\": 1}}", "$.data.character.erance.chapelle.day", ValidationCode.InvalidValue)]
    [InlineData("{\"chapelle\": {\"day\": 3, \"active\": 1}}", "$.data.character.erance.chapelle.day", ValidationCode.InvalidValue)]
    [InlineData("{\"chapelle\": {\"active\": 6}}", "$.data.character.erance.chapelle.active", ValidationCode.OutOfRange)]
    [InlineData("{\"mine\": {\"active\": 1}, \"chapelle\": {\"active\": 1}}", "$.data.character.erance.chapelle", ValidationCode.InvalidValue)]
    [InlineData("{\"Mine\": {\"active\": 1}}", "$.data.character.erance.Mine", ValidationCode.InvalidValue)]
    [InlineData("{\"chapelle\": {\"active\": 1, \"rang\": 2}}", "$.data.character.erance.chapelle.rang", ValidationCode.UnknownField)]
    public void Sauvegarde_v37_reveil_lu_ou_refuse_au_chemin_precis(string erance, string? path, ValidationCode? code)
    {
        string text = SaveText(SavedErance.Empty.WithAwakened("chapelle", 1));
        string mutated = text.Replace("\"erance\": {\"chapelle\": {\"active\": 1}}", "\"erance\": " + erance, StringComparison.Ordinal);
        Assert.True(text != mutated || erance == "{\"chapelle\": {\"active\": 1}}");
        SaveLoadResult r = SaveJsonReader.Read(mutated);
        if (path is null)
        {
            Assert.True(r.IsValid, r.Report.ToString());
            Assert.Equal(mutated, SaveJsonReader.Write(r.Save!));   // écriture canonique
        }
        else Assert.Contains(r.Report.Errors, e => e.Path == path && e.Code == code);
    }
}
