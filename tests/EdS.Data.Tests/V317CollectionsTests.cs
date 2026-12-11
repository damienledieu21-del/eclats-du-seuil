using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using EdS.Data.Collections;
using EdS.Data.Crafting;
using EdS.Data.Items;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.Data.Validation;
using EdS.Data.Zones;
using EdS.Domain.Combat;
using EdS.Domain.Stats;
using EdS.Runtime;
using EdS.Simulation.Engine;
using EdS.World;
using Xunit;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.17, chantier « Collections » des Vallons (décisions de Damien : sujets 4 et 53 de la feuille de route) : catalogue
/// <c>kind: "collections"</c> (version 1) et son validateur à chemin précis ; bestiaire (paliers 10, 100, 1 000, petit bonus borné), hauts faits
/// à points (dont un quart cachés), titres, livres, trophées ; sacs (catalogue d'objets v9) aux règles atomiques ; sauvegarde v34.
/// </summary>
[Trait("Category", "World")]
public class V317CollectionsTests
{
    private static readonly Lazy<CraftingBook> Crafting = new(() =>
        CraftingJsonReader.ReadFile(CraftingJsonReader.PathIn(DataDirectory), Texts, Zone(), ItemsCatalog).Book!);

    private static readonly Lazy<CollectionsLoadResult> Shipped = new(() =>
        CollectionsJsonReader.ReadFile(CollectionsJsonReader.PathIn(DataDirectory), Texts, ItemsCatalog, Book(Zone()), Crafting.Value));

    private static CollectionsBook Catalog => Shipped.Value.Book!;

    private static IEnumerable<JsonObject> ZoneFiles() =>
        Directory.GetFiles(Path.Combine(DataDirectory, "world", "zones"), "*.json").OrderBy(f => f, StringComparer.Ordinal)
            .Select(f => JsonNode.Parse(File.ReadAllText(f))!["data"]!.AsObject());

    private static string Base(string creature) => creature.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');

    // --- Catalogue livré ------------------------------------------------------------------------------------------------------

    [Fact]
    public void Catalogue_livre_valide_et_conforme_a_son_schema()
    {
        Assert.True(Shipped.Value.Report.IsValid, Shipped.Value.Report.ToString());
        CollectionsBook book = Catalog;
        Assert.Equal((1, "0.1.0-provisoire"), (book.SchemaVersion, book.ContentVersion));
        Assert.Equal(new[] { 10, 100, 1000 }, book.Thresholds);   // sujet 4 : 10, 100 puis 1 000 bêtes
        Assert.All(book.BonusPermille, b => Assert.InRange(b, 0, CollectionsValidator.MaxBonusPermille));
        Assert.True(book.Species.Count >= 15, book.Species.Count.ToString());
        Assert.True(book.Exploits.Count >= 50, book.Exploits.Count.ToString());   // au moins une cinquantaine pour les Vallons
        Assert.True(book.Books.Count >= 10, book.Books.Count.ToString());   // une dizaine de livres
        Assert.True(book.Trophies.Count >= 15, book.Trophies.Count.ToString());
        MiniJsonSchema schema = MiniJsonSchema.Load(Path.Combine(AppContext.BaseDirectory, "data", "schemas", "collections.schema.json"));
        Assert.True(schema.IsValid(JsonDocument.Parse(File.ReadAllText(CollectionsJsonReader.PathIn(DataDirectory))).RootElement));
    }

    [Fact]
    public void Hauts_faits_a_points_un_quart_caches_paliers_tous_les_500()
    {
        CollectionsBook book = Catalog;
        Assert.All(book.Exploits, e => Assert.Contains(e.Points, CollectionsValidator.Points));   // 5, 10, 25 ou 50
        double hidden = (double)book.Exploits.Count(e => e.Hidden) / book.Exploits.Count;
        Assert.InRange(hidden, 0.20, 0.30);   // environ un quart cachés (sujet 53)
        Assert.All(book.Exploits.Where(e => e.Hidden), e => Assert.NotNull(e.Hint));
        // Thèmes demandés : exploration, combat, quêtes, métiers, pêche, cuisine, cartes, fêtes, donjons, Envers.
        foreach (string theme in new[] { "exploration", "combat", "quetes", "metiers", "peche", "cuisine", "cartes", "fetes", "donjons", "envers" })
            Assert.Contains(book.Exploits, e => e.Category == theme);
        // Jamais de puissance : une récompense est un titre, une apparence ou des places de personnage.
        Assert.All(book.Exploits.Where(e => e.Reward != null), e => Assert.True(e.Reward!.Title != null || e.Reward.Look != null || e.Reward.Slots > 0));
        Assert.Equal(new[] { 500, 1000, 1500 }, book.Tiers.Select(t => t.Points));   // un palier tous les 500 points
        Assert.True(book.Exploits.Sum(e => e.Points) >= 1500, "les trois paliers sont atteignables dans les Vallons");
        // Paliers de collection à 25, 50, 75 et 100 % du bestiaire.
        foreach (int percent in new[] { 25, 50, 75, 100 })
            Assert.Contains(book.Exploits, e => e.When.Metric == CollectionMetric.SpeciesPercent && e.When.AtLeast == percent);
    }

    [Fact]
    public void Chaque_creature_des_zones_a_son_espece_et_chaque_espece_vit_quelque_part()
    {
        CollectionsBook book = Catalog;
        var bases = new SortedSet<string>(StringComparer.Ordinal);
        foreach (JsonObject zone in ZoneFiles())
            foreach (JsonNode? p in zone["populations"]?.AsArray() ?? new JsonArray())
                bases.Add(Base(p!["creature"]!.GetValue<string>()));
        // Toutes les créatures des Vallons, de l'Envers et des dessous ont leur fiche (une créature nouvelle doit être rangée dans une espèce).
        Assert.DoesNotContain(bases, b => book.SpeciesOf(b) is null);
        foreach (Species s in book.Species)
            Assert.All(s.Creatures, c => Assert.Contains(c, bases));
        Assert.Equal("species.loup", book.SpeciesOf("loup12_v3")?.Id);   // vie suivante et numéro ôtés
        Assert.Equal("species.loup", book.SpeciesOf("loup_col_passage2")?.Id);
        Assert.Equal("species.reflet_bete", book.SpeciesOf("loup_echo_envers4")?.Id);
        Assert.Null(book.SpeciesOf("gardien_du_seuil"));   // un chef n'est pas au bestiaire : c'est un trophée
        Assert.Null(book.SpeciesOf(""));
    }

    [Fact]
    public void Butin_revele_egal_a_celui_des_tables_des_populations()
    {
        CollectionsBook book = Catalog;
        var expected = new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        foreach (JsonObject zone in ZoneFiles())
            foreach (JsonNode? p in zone["populations"]?.AsArray() ?? new JsonArray())
            {
                Species s = book.SpeciesOf(p!["creature"]!.GetValue<string>())!;
                if (!expected.TryGetValue(s.Id, out SortedSet<string>? set)) expected[s.Id] = set = new SortedSet<string>(StringComparer.Ordinal);
                if (p["loot"]?.GetValue<string>() is string loot && ItemsCatalog.TryGetLoot(loot, out LootTable table))
                    foreach (LootDrop d in table.Drops) set.Add(d.Item);
            }
        foreach (Species s in book.Species)
            Assert.Equal(expected[s.Id], new SortedSet<string>(s.Loot, StringComparer.Ordinal));
    }

    [Fact]
    public void Faits_des_trophees_et_des_hauts_faits_sont_ceux_des_chefs()
    {
        var facts = new HashSet<string>(StringComparer.Ordinal);
        foreach (JsonObject zone in ZoneFiles())
        {
            if (zone["boss"]?["fact"]?.GetValue<string>() is string boss) facts.Add(boss);
            foreach (JsonNode? c in zone["chiefs"]?.AsArray() ?? new JsonArray()) facts.Add(c!["fact"]!.GetValue<string>());
        }
        JsonNode corruption = JsonNode.Parse(File.ReadAllText(Path.Combine(DataDirectory, "world", "corruption.json")))!["data"]!;
        facts.Add(corruption["challenge"]!["boss"]!["fact"]!.GetValue<string>());
        CollectionsBook book = Catalog;
        Assert.All(book.Trophies.Where(t => t.Fact != null), t => Assert.Contains(t.Fact!, facts));
        Assert.All(book.Exploits.SelectMany(e => e.When.Facts), f => Assert.Contains(f, facts));
        // Chaque chef des Vallons et des dessous (hors souvenir de la Rupture) a son trophée, à exposer dans la maison.
        Assert.All(facts.Where(f => f != "fact.ch1.souvenir.vecu"), f => Assert.Contains(book.Trophies, t => t.Fact == f));
        var home = JsonNode.Parse(File.ReadAllText(Path.Combine(DataDirectory, "world", "home.json")))!["data"]!["furniture"]!.AsArray();
        Assert.All(book.Trophies, t => Assert.Contains(home, p => p!["item"]?.GetValue<string>() == t.Piece));
        Assert.Contains(book.Trophies, t => t.Item == "item.trophee_des_trois_bornes" && t.Piece == t.Item);   // le Grand Solitaire
    }

    [Fact]
    public void Livres_coherents_et_trouvables()
    {
        CollectionsBook book = Catalog;
        Assert.Contains(book.Books, b => b.Item == "item.livre_de_contes");   // le livre qui existait devient lisible
        Assert.All(new[] { "orsedia", "rupture", "vallons", "conte" }, c => Assert.Contains(book.Books, b => b.Category == c));
        // Chaque livre se trouve : vendu par un marchand, ou donné par une quête.
        string merchants = File.ReadAllText(MerchantsPath);
        string story = File.ReadAllText(StoryJsonReader.StoryPathIn(DataDirectory));
        Assert.All(book.Books, b => Assert.True(merchants.Contains("\"" + b.Item + "\"", StringComparison.Ordinal)
            || story.Contains("\"id\": \"" + b.Item + "\"", StringComparison.Ordinal), b.Item));
        // Cohérence avec l'histoire du monde (sujet 2) : la Rupture, la reine Ysolde, Sire Galeran, les Seuillards, la lune fendue.
        string all = string.Join(" ", book.Books.SelectMany(b => b.Pages).Select(Texts.Get));
        foreach (string word in new[] { "Ysolde", "Galeran", "Seuillards", "lune", "Échos", "Paix d'Ambre", "Envers" })
            Assert.Contains(word, all, StringComparison.Ordinal);
        Assert.DoesNotContain("réincarn", all, StringComparison.OrdinalIgnoreCase);   // le grand retournement reste caché
    }

    // --- Validateur : refus à chemin précis -------------------------------------------------------------------------------------

    private static string Mutated(Action<JsonObject> mutate)
    {
        JsonObject root = JsonNode.Parse(File.ReadAllText(CollectionsJsonReader.PathIn(DataDirectory)))!.AsObject();
        mutate((JsonObject)root["data"]!);
        return root.ToJsonString();
    }

    [Theory]
    [InlineData("bonus", "$.data.bestiary.bonusPermille[2]", ValidationCode.OutOfRange)]
    [InlineData("points", "$.data.exploits[0].points", ValidationCode.InvalidValue)]
    [InlineData("hint", "$.data.exploits[0].hint", ValidationCode.InvalidValue)]
    [InlineData("deux_sujets", "$.data.exploits[0].when", ValidationCode.InvalidValue)]
    [InlineData("espece_inconnue", "$.data.exploits[0].when.species", ValidationCode.UnknownReference)]
    [InlineData("creature_en_double", "$.data.bestiary.species[1].creatures[0]", ValidationCode.DuplicateId)]
    [InlineData("titre_orphelin", "$.data.titles[27]", ValidationCode.InvalidValue)]
    [InlineData("pourcentage", "$.data.exploits[0].when.atLeast", ValidationCode.OutOfRange)]
    [InlineData("quete_inconnue", "$.data.exploits[0].when.quest", ValidationCode.UnknownReference)]
    [InlineData("trophee_deux_sources", "$.data.trophies[0]", ValidationCode.InvalidValue)]
    [InlineData("texte_absent", "$.data.books[0].pages[0]", ValidationCode.UnknownReference)]
    [InlineData("paliers", "$.data.bestiary.thresholds[1]", ValidationCode.InvalidValue)]
    public void Refus_avec_chemin_precis(string what, string path, ValidationCode code)
    {
        string json = Mutated(d =>
        {
            JsonObject first = d["exploits"]![0]!.AsObject();
            switch (what)
            {
                case "bonus": d["bestiary"]!["bonusPermille"]![2] = 101; break;
                case "points": first["points"] = 7; break;
                case "hint": first["hint"] = "text.v317.exploit.lievres.hint"; break;
                case "deux_sujets": first["when"]!["fact"] = "fact.chef.vaincu"; break;
                case "espece_inconnue": first["when"] = new JsonObject { ["species"] = "species.dragon", ["atLeast"] = 1 }; break;
                case "creature_en_double": d["bestiary"]!["species"]![1]!["creatures"]![0] = "loup"; break;
                case "titre_orphelin": d["titles"]!.AsArray().Add(new JsonObject { ["id"] = "title.v317.orphelin", ["name"] = "text.v317.titre.naturaliste" }); break;
                case "pourcentage": first["when"] = new JsonObject { ["metric"] = "speciesPercent", ["atLeast"] = 120 }; break;
                case "quete_inconnue": first["when"] = new JsonObject { ["quest"] = "quest.inconnue" }; break;
                case "trophee_deux_sources": d["trophies"]![0]!["item"] = "item.trophee_des_trois_bornes"; break;
                case "texte_absent": d["books"]![0]!["pages"]![0] = "text.v317.livre.absent"; break;
                case "paliers": d["bestiary"]!["thresholds"]![1] = 10; break;
            }
        });
        CollectionsLoadResult r = CollectionsJsonReader.Read(json, Texts, ItemsCatalog, Book(Zone()), Crafting.Value);
        Assert.Null(r.Book);
        Assert.Contains(r.Report.Errors, e => e.Path == path && e.Code == code);
    }

    [Fact]
    public void Paliers_et_bonus_bornes()
    {
        CollectionsBook book = Catalog;
        Assert.Equal((0, 0, 1, 1, 2, 3, 3), (book.TierOf(0), book.TierOf(9), book.TierOf(10), book.TierOf(99), book.TierOf(100), book.TierOf(1000), book.TierOf(SavedCollections.MaxWins)));
        Assert.Equal((0, 0, 20, 50, 50), (book.BonusFor(9), book.BonusFor(99), book.BonusFor(100), book.BonusFor(1000), book.BonusFor(SavedCollections.MaxWins)));
        Assert.True(book.BonusPermille.Max() <= 50, "un petit bonus : 5 % au plus dans les Vallons");
    }

    // --- Sacs ---------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Catalogue_d_objets_v9_et_sacs()
    {
        Assert.Equal((9, 4, 24), (ItemsCatalog.SchemaVersion, ItemsCatalog.BagSlots, ItemsCatalog.InventorySize));
        var bags = ItemsCatalog.Items.Where(i => i.Bag > 0).ToList();
        Assert.Equal(new[] { 8, 12, 12, 16 }, bags.Select(b => b.Bag).OrderBy(x => x));
        Assert.All(bags, b => Assert.Equal((ItemType.Material, 1), (b.Type, b.Stack)));
        // Artisanat (forge), achat (mercerie, tailleur, tanneur) et récompense (quêtes).
        Assert.Contains(Crafting.Value.Recipes, r => r.Output.Item == "item.sac_de_cuir_rivete" && r.Profession == "forge");
        Assert.Contains("\"item.besace_de_toile\"", File.ReadAllText(MerchantsPath), StringComparison.Ordinal);
        Assert.Contains("\"id\": \"item.sac_des_profondeurs\"", File.ReadAllText(StoryJsonReader.StoryPathIn(DataDirectory)), StringComparison.Ordinal);
        // Un sac ailleurs que sur un matériau à pile de 1 est refusé.
        JsonObject root = JsonNode.Parse(File.ReadAllText(ItemJsonReader.PathIn(DataDirectory)))!.AsObject();
        JsonObject potion = root["data"]!["items"]!.AsArray().Select(x => x!.AsObject()).First(x => (string)x["id"]! == "item.potion_de_soin");
        potion["bag"] = 8;
        ItemCatalogLoadResult bad = ItemJsonReader.Read(root.ToJsonString(), ShippedData);
        Assert.Contains(bad.Report.Errors, e => e.Path.EndsWith(".bag", StringComparison.Ordinal) && e.Code == ValidationCode.InvalidValue);
    }

    private static Inventory Bagged(int stacks, params string[] bags)
    {
        var inv = new Inventory(ItemsCatalog, "class.bastion");
        foreach (string b in bags) Assert.Equal(InventoryRefusal.None, inv.Add(b, 1));
        for (int i = 0; i < stacks; i++) Assert.Equal(InventoryRefusal.None, inv.Add(new ItemStack("item.gambison", 1)));
        return inv;
    }

    [Fact]
    public void Porter_et_oter_un_sac_regles_atomiques()
    {
        Inventory inv = Bagged(0, "item.besace_de_toile", "item.sac_des_profondeurs");
        Assert.Equal(24, inv.Capacity);
        Assert.Equal(InventoryRefusal.None, inv.EquipBag(0));   // la besace quitte l'inventaire : +8
        Assert.Equal((32, 1), (inv.Capacity, inv.Stacks.Count));
        Assert.Equal(InventoryRefusal.None, inv.EquipBag(0));
        Assert.Equal((48, 0), (inv.Capacity, inv.Stacks.Count));
        Assert.Equal(new[] { "item.besace_de_toile", "item.sac_des_profondeurs" }, inv.Bags);
        // Rempli au-delà de 24 : ôter le grand sac est refusé, rien ne change.
        for (int i = 0; i < 40; i++) Assert.Equal(InventoryRefusal.None, inv.Add(new ItemStack("item.gambison", 1)));
        var before = inv.Stacks.ToList();
        Assert.Equal(InventoryRefusal.BagNotEmpty, inv.UnequipBag(1));
        Assert.Equal((48, 40), (inv.Capacity, inv.Stacks.Count));
        Assert.Equal(before, inv.Stacks);
        Assert.Equal(InventoryRefusal.NothingThere, inv.UnequipBag(2));
        Assert.Equal(InventoryRefusal.NotBag, inv.EquipBag(0));   // une cotte n'est pas un sac
        // Vidé, le sac s'ôte et revient dans l'inventaire.
        for (int i = 0; i < 30; i++) Assert.Equal(InventoryRefusal.None, inv.RemoveAt(0, out _));
        Assert.Equal(InventoryRefusal.None, inv.UnequipBag(1));
        Assert.Equal((32, 11), (inv.Capacity, inv.Stacks.Count));
        Assert.Equal("item.sac_des_profondeurs", inv.Stacks[^1].Item);
    }

    [Fact]
    public void Quatre_places_de_sacs_et_echange()
    {
        Inventory inv = Bagged(0, "item.besace_de_toile", "item.besace_de_toile", "item.besace_de_toile", "item.besace_de_toile", "item.sac_des_profondeurs");
        for (int k = 0; k < 4; k++) Assert.Equal(InventoryRefusal.None, inv.EquipBag(0));
        Assert.Equal((56, 4), (inv.Capacity, inv.Bags.Count));
        Assert.Equal(InventoryRefusal.BagSlotsFull, inv.EquipBag(0));   // cinquième sac : refusé, rien ne change
        Assert.Equal((56, 1), (inv.Capacity, inv.Stacks.Count));
        Assert.Equal(InventoryRefusal.WrongSlot, inv.EquipBag(0, 4));
        Assert.Equal(InventoryRefusal.None, inv.EquipBag(0, 2));   // échange : le grand sac prend la place 2, la besace revient
        Assert.Equal((64, "item.sac_des_profondeurs", "item.besace_de_toile"), (inv.Capacity, inv.Bags[2], inv.Stacks.Single().Item));
        // Un échange contre un plus petit sac qui laisserait trop d'objets est refusé.
        for (int i = 0; i < 60; i++) Assert.Equal(InventoryRefusal.None, inv.Add(new ItemStack("item.gambison", 1)));
        Assert.Equal(InventoryRefusal.BagNotEmpty, inv.EquipBag(0, 2));
        Assert.Equal("item.sac_des_profondeurs", inv.Bags[2]);
        Assert.Equal(61, inv.Stacks.Count);
    }

    [Fact]
    public void Sacs_gardes_par_la_sauvegarde_et_relus_contre_le_catalogue()
    {
        Inventory inv = Bagged(0, "item.sac_de_cuir_rivete");
        Assert.Equal(InventoryRefusal.None, inv.EquipBag(0));
        for (int i = 0; i < 30; i++) Assert.Equal(InventoryRefusal.None, inv.Add(new ItemStack("item.gambison", 1)));
        SavedCharacter hero = inv.SaveInto(PlayerCharacters.Create("bastion", "class.bastion", Progression));
        Assert.Equal(new[] { "item.sac_de_cuir_rivete" }, hero.Bags);
        Inventory back = Inventory.From(hero, ItemsCatalog, 1);
        Assert.Equal((36, 30), (back.Capacity, back.Stacks.Count));
        // Sans son sac, l'inventaire ne tiendrait pas : refusé à la reprise, comme un inventaire trop plein.
        Assert.Throws<ArgumentException>(() => Inventory.From(hero.WithBags(Array.Empty<string>()), ItemsCatalog, 1));
        Assert.Throws<ArgumentException>(() => Inventory.From(hero.WithBags(new[] { "item.sac_inconnu" }), ItemsCatalog, 1));
        // Un objet qui n'est plus un sac revient dans l'inventaire (compte rendu), s'il y tient.
        Inventory moved = Inventory.From(PlayerCharacters.Create("bastion", "class.bastion", Progression).WithBags(new[] { "item.gambison" }), ItemsCatalog, 1, out IReadOnlyList<string> notes);
        Assert.Equal((24, "item.gambison"), (moved.Capacity, moved.Stacks.Single().Item));
        Assert.Contains(notes, n => n.Contains("n'est plus un sac", StringComparison.Ordinal));
    }

    // --- Sauvegarde v34 -----------------------------------------------------------------------------------------------------------

    private static SavedCollections Sample => new SavedCollections(
        new[] { new KeyValuePair<string, long>("species.loup", 120), new KeyValuePair<string, long>("species.bandit", 3) },
        new[] { "exploit.premier_sang", "exploit.cent_victoires" }, new[] { "book.contes_de_la_veillee" }, new[] { "trophy.croc_gris" },
        "title.v317.naturaliste");

    [Fact]
    public void Sauvegarde_v34_aller_retour_et_schema()
    {
        SavedCharacter hero = PlayerCharacters.Create("bastion", "class.bastion", Progression).WithCollections(Sample).WithBags(new[] { "item.besace_de_toile" });
        string text = SaveJsonReader.Write(new WorldSave("zone.vallons", 10, 1, Array.Empty<string>(), hero));
        Assert.Contains("\"schemaVersion\": 34", text, StringComparison.Ordinal);
        Assert.Contains("\"collections\": {\"bestiary\": {\"species.bandit\": 3, \"species.loup\": 120}, \"exploits\": [\"exploit.cent_victoires\", \"exploit.premier_sang\"], "
            + "\"books\": [\"book.contes_de_la_veillee\"], \"trophies\": [\"trophy.croc_gris\"], \"shown\": \"title.v317.naturaliste\"},", text, StringComparison.Ordinal);
        Assert.Contains("\"bags\": [\"item.besace_de_toile\"],", text, StringComparison.Ordinal);
        SaveLoadResult read = SaveJsonReader.Read(text);
        Assert.True(read.IsValid, read.Report.ToString());
        SavedCollections back = read.Save!.Character!.Collections;
        Assert.Equal((120L, 3L, 2, "title.v317.naturaliste"), (back.WinsOf("species.loup"), back.WinsOf("species.bandit"), back.Exploits.Count, back.Shown));
        Assert.Equal(new[] { "item.besace_de_toile" }, read.Save.Character.Bags);
        Assert.Equal(text, SaveJsonReader.Write(read.Save));   // forme canonique
        Assert.True(MiniJsonSchema.Load(Path.Combine(AppContext.BaseDirectory, "data", "schemas", "save.schema.json")).IsValid(JsonDocument.Parse(text).RootElement));
        // Vide : rien n'est écrit.
        string empty = SaveJsonReader.Write(new WorldSave("zone.vallons", 10, 1, Array.Empty<string>(), PlayerCharacters.Create("bastion", "class.bastion", Progression)));
        Assert.DoesNotContain("\"collections\"", empty, StringComparison.Ordinal);
        Assert.DoesNotContain("\"bags\"", empty, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("\"schemaVersion\": 34", "\"schemaVersion\": 33", "$.data.character.collections", ValidationCode.UnknownField)]
    [InlineData("[\"exploit.cent_victoires\", \"exploit.premier_sang\"]", "[\"exploit.premier_sang\", \"exploit.cent_victoires\"]", "$.data.character.collections.exploits[1]", ValidationCode.InvalidValue)]
    [InlineData("\"species.loup\": 120", "\"species.loup\": 0", "$.data.character.collections.bestiary.species.loup", ValidationCode.OutOfRange)]
    [InlineData("\"trophy.croc_gris\"", "\"croc_gris\"", "$.data.character.collections.trophies[0]", ValidationCode.InvalidValue)]
    [InlineData("\"bags\": [\"item.besace_de_toile\"]", "\"bags\": []", "$.data.character.bags", ValidationCode.OutOfRange)]
    public void Sauvegarde_v34_refus(string from, string to, string path, ValidationCode code)
    {
        SavedCharacter hero = PlayerCharacters.Create("bastion", "class.bastion", Progression).WithCollections(Sample).WithBags(new[] { "item.besace_de_toile" });
        string bad = SaveJsonReader.Write(new WorldSave("zone.vallons", 10, 1, Array.Empty<string>(), hero)).Replace(from, to, StringComparison.Ordinal);
        SaveLoadResult read = SaveJsonReader.Read(bad);
        Assert.False(read.IsValid);
        Assert.Contains(read.Report.Errors, e => e.Path == path && e.Code == code);
    }

    [Fact]
    public void Sauvegarde_v33_lue_puis_ecrite_en_v34()
    {
        string v34 = SaveJsonReader.Write(new WorldSave("zone.vallons", 10, 1, Array.Empty<string>(), PlayerCharacters.Create("bastion", "class.bastion", Progression)));
        string v33 = v34.Replace("\"schemaVersion\": 34", "\"schemaVersion\": 33", StringComparison.Ordinal);
        SaveLoadResult read = SaveJsonReader.Read(v33);
        Assert.True(read.IsValid, read.Report.ToString());
        Assert.True(read.Save!.Character!.Collections.IsEmpty);
        Assert.Empty(read.Save.Character.Bags);
        Assert.Equal(v34, SaveJsonReader.Write(read.Save));
    }

    [Fact]
    public void Un_seul_titre_affiche_en_tout()
    {
        SavedCharacter hero = PlayerCharacters.Create("bastion", "class.bastion", Progression).WithCollections(Sample)
            .WithFeasts(SavedFeasts.Empty);
        string text = SaveJsonReader.Write(new WorldSave("zone.vallons", 10, 1, Array.Empty<string>(), hero));
        string both = text.Replace("\"character\": {", "\"character\": {\n      \"feasts\": {\"shown\": \"fete.semailles\", \"wallets\": {}},", StringComparison.Ordinal);
        SaveLoadResult read = SaveJsonReader.Read(both);
        Assert.False(read.IsValid);
        Assert.Contains(read.Report.Errors, e => e.Path == "$.data.character.collections.shown");
    }

    // --- Dans la partie -------------------------------------------------------------------------------------------------------

    private static WorldSession Near(SavedCharacter hero)
    {
        ZoneDefinition zone = Zone(-18, -12, s =>
        {
            JsonObject wolf = s["data"]!["combatants"]!.AsArray().Select(c => c!.AsObject()).Single(c => c["id"]!.GetValue<string>() == "loup1");
            wolf["health"] = 60;
            wolf["position"] = new JsonArray(-16, -12);
        });
        var w = new WorldSession(new WorldSave("zone.vallons", 0, 0, new[] { PlayerCharacters.PlacesKey }, hero), zone, ShippedData, Progression, ItemsCatalog, Book(zone));
        w.UseCollections(Catalog);
        return w;
    }

    /// <summary>Le personnage au calme, au Bourg (aucune bête autour).</summary>
    private static WorldSession Calm(SavedCharacter hero)
    {
        ZoneDefinition zone = Zone(-1090, -40);
        var w = new WorldSession(new WorldSave("zone.vallons", 0, 0, new[] { PlayerCharacters.PlacesKey }, hero), zone, ShippedData, Progression, ItemsCatalog, Book(zone));
        w.UseCollections(Catalog);
        return w;
    }

    private static bool KillWolf(WorldSession w)
    {
        for (int i = 0; i < 1200; i++)
        {
            if (i % 20 == 0)
                try { w.Zone.Engine.Submit(new CombatCommand(w.Zone.Engine.CurrentTick * 50, w.CombatantId, "skill.bastion.frappe_du_rempart", w.CurrentCreature("loup1"))); }
                catch (ArgumentException) { }
                catch (InvalidOperationException) { }
            if (w.Step().Experience.Count > 0) return true;
        }
        return false;
    }

    [Fact]
    public void Victoire_comptee_au_bestiaire_et_hauts_faits_annonces()
    {
        WorldSession w = Near(PlayerCharacters.Create("bastion", "class.bastion", Progression));
        Assert.True(KillWolf(w));
        Assert.Equal(1, w.CollectionsState.WinsOf("species.loup"));
        for (int i = 0; i < WorldSession.CollectionsCheckTicks; i++) w.Step();
        IReadOnlyList<CollectionEvent> events = w.DrainCollectionEvents();
        Assert.Contains(events, e => e.Kind == CollectionEventKind.SpeciesDiscovered && e.Id == "species.loup");
        Assert.Contains(events, e => e.Kind == CollectionEventKind.ExploitUnlocked && e.Id == "exploit.premier_sang" && e.Value == 5);
        Assert.Contains(events, e => e.Kind == CollectionEventKind.ExploitUnlocked && e.Id == "exploit.premiere_fiche");
        Assert.Contains("exploit.premier_sang", w.CollectionsState.Exploits);
        Assert.Empty(w.DrainCollectionEvents());   // la file est vidée
        Assert.Equal(10, w.ExploitPoints);
        // Gardé par la sauvegarde, relu tel quel.
        WorldSave save = w.Save();
        Assert.Equal(1, SaveJsonReader.Read(SaveJsonReader.Write(save)).Save!.Character!.Collections.WinsOf("species.loup"));
    }

    [Fact]
    public void Palier_du_bestiaire_atteint_et_titre_gagne()
    {
        var wins = new SavedCollections(new[] { new KeyValuePair<string, long>("species.loup", 999) });
        WorldSession w = Near(PlayerCharacters.Create("bastion", "class.bastion", Progression).WithCollections(wins));
        Assert.DoesNotContain("title.v317.fleau_des_loups", w.CollectionTitles);
        Assert.True(KillWolf(w));
        IReadOnlyList<CollectionEvent> events = w.DrainCollectionEvents();
        Assert.Contains(events, e => e.Kind == CollectionEventKind.SpeciesTier && e.Id == "species.loup" && e.Value == 3);
        Assert.Contains(events, e => e.Kind == CollectionEventKind.TitleEarned && e.Id == "title.v317.fleau_des_loups");
        Assert.Contains("title.v317.fleau_des_loups", w.CollectionTitles);
        Assert.Equal(50, w.BanePermille("species.loup"));
        // Le titre s'affiche sous le nom, à la place de tout autre ; un titre non gagné est refusé sans rien changer.
        Assert.Equal(GuildRefusal.None, w.ShowTitle("title.v317.fleau_des_loups", out _));
        Assert.Equal("title.v317.fleau_des_loups", w.ActiveTitle);
        Assert.Equal(GuildRefusal.UnknownTitle, w.ShowTitle("title.v317.roi_des_rats", out _));
        Assert.Equal("title.v317.fleau_des_loups", w.ActiveTitle);
        Assert.Equal(GuildRefusal.None, w.ShowTitle(null, out _));
        Assert.Null(w.ActiveTitle);
    }

    [Fact]
    public void Petit_bonus_contre_l_espece_qui_attaque_et_borne()
    {
        var wins = new SavedCollections(new[] { new KeyValuePair<string, long>("species.loup", 1000) });
        WorldSession w = Near(PlayerCharacters.Create("bastion", "class.bastion", Progression).WithCollections(wins));
        GearBonus calm = w.CombatGear;
        bool raised = false;
        for (int i = 0; i < 200 && !raised; i++)
        {
            w.Step();
            raised = !w.CombatGear.Equals(calm);
        }
        Assert.True(raised, "le loup engagé fait monter la puissance");
        GearBonus fighting = w.CombatGear;
        Assert.True(fighting.PhysicalPower > calm.PhysicalPower);
        // +5 % au plus de la puissance du personnage (attributs et équipement), arrondi en dessous ; rien d'autre ne change.
        DerivedStats stats = DerivedStats.Calculate(ShippedData.Rules.Stats, w.Build.Attributes, calm.IsNone ? null : new[] { calm.ToContributions() });
        long power = stats.PhysicalPower.Raw / EdS.Domain.Numerics.Fixed.Scale;
        Assert.InRange(fighting.PhysicalPower - calm.PhysicalPower, 1, power * 50 / 1000);
        Assert.Equal((calm.Armor, calm.MaxHealth), (fighting.Armor, fighting.MaxHealth));
        // Sans victoires, aucun bonus : le même combat ne change pas la puissance.
        WorldSession plain = Near(PlayerCharacters.Create("bastion", "class.bastion", Progression));
        GearBonus before = plain.CombatGear;
        for (int i = 0; i < 200; i++) plain.Step();
        Assert.Equal(before, plain.CombatGear);
    }

    [Fact]
    public void Trophee_remis_une_fois_en_entier_ou_en_attente()
    {
        SavedCharacter hero = PlayerCharacters.Create("bastion", "class.bastion", Progression)
            .WithStory(new SavedStory(new[] { "fact.croc_gris.vaincu" }));
        // Inventaire plein : la pièce attend, annoncée une fois ; rien n'est gardé.
        ItemStack[] full = Enumerable.Range(0, ItemsCatalog.InventorySize).Select(_ => new ItemStack("item.gambison", 1)).ToArray();
        WorldSession w = Near(hero.WithItems(full, new Dictionary<string, string>()));
        for (int i = 0; i < 3 * WorldSession.CollectionsCheckTicks; i++) w.Step();
        Assert.DoesNotContain("trophy.croc_gris", w.CollectionsState.Trophies);
        Assert.Single(w.DrainCollectionEvents(), e => e.Kind == CollectionEventKind.TrophyWaiting);
        // Une place se libère : la pièce est remise, une seule fois.
        Assert.Equal(InventoryRefusal.None, w.Inventory.RemoveAt(0, out _));
        for (int i = 0; i < 2 * WorldSession.CollectionsCheckTicks; i++) w.Step();
        Assert.Contains("trophy.croc_gris", w.CollectionsState.Trophies);
        Assert.Equal(1, w.Inventory.Count("item.trophee_croc_gris"));
        Assert.Contains("title.v317.tueur_de_croc_gris", w.CollectionTitles);
        for (int i = 0; i < 2 * WorldSession.CollectionsCheckTicks; i++) w.Step();
        Assert.Equal(1, w.Inventory.Count("item.trophee_croc_gris"));
    }

    [Fact]
    public void Lire_un_livre_le_range_dans_la_bibliotheque()
    {
        SavedCharacter hero = PlayerCharacters.Create("bastion", "class.bastion", Progression)
            .WithItems(new[] { new ItemStack("item.livre_des_vallons", 1), new ItemStack("item.livre_des_vallons", 1) }, new Dictionary<string, string>());
        WorldSession w = Calm(hero);
        w.Step();
        Assert.Equal(CollectionRefusal.NotBook, w.ReadBook("item.gambison"));
        Assert.Equal(CollectionRefusal.NothingThere, w.ReadBook("item.livre_herbier_de_sauge"));
        int stacks = w.Inventory.Stacks.Count;
        Assert.Equal(CollectionRefusal.None, w.ReadBook("item.livre_des_vallons"));
        Assert.Equal(stacks - 1, w.Inventory.Stacks.Count);   // une place se libère
        Assert.Contains("book.livre_des_vallons", w.CollectionsState.Books);
        Assert.Contains(w.DrainCollectionEvents(), e => e.Kind == CollectionEventKind.BookRead);
        Assert.Contains("exploit.premier_livre", w.CollectionsState.Exploits);
        // Déjà lu : refusé, l'exemplaire en double reste dans l'inventaire.
        Assert.Equal(CollectionRefusal.AlreadyRead, w.ReadBook("item.livre_des_vallons"));
        Assert.Equal(1, w.Inventory.Count("item.livre_des_vallons"));
    }

    [Fact]
    public void Catalogue_regle_entrees_inconnues_retirees_sans_rendre_la_partie_illisible()
    {
        var odd = new SavedCollections(new[] { new KeyValuePair<string, long>("species.dragon", 4), new KeyValuePair<string, long>("species.loup", 2) },
            new[] { "exploit.disparu" }, shown: "title.v317.fleau_des_loups");
        WorldSession w = Near(PlayerCharacters.Create("bastion", "class.bastion", Progression).WithCollections(odd));
        Assert.Equal(2, w.CollectionsState.WinsOf("species.loup"));
        Assert.Equal(0, w.CollectionsState.WinsOf("species.dragon"));
        Assert.Empty(w.CollectionsState.Exploits);
        Assert.Null(w.CollectionsState.Shown);   // titre pas gagné : plus affiché
        Assert.Equal(3, w.CollectionNotes.Count);
    }

    // --- Dans l'aventure (écrans) -----------------------------------------------------------------------------------------------

    [Fact]
    public void Aventure_charge_les_collections_et_les_montre()
    {
        string folder = Path.Combine(Path.GetTempPath(), "eds_v317_" + Guid.NewGuid().ToString("N"));
        try
        {
            // Une partie déjà lancée, reprise au calme sur la place du Bourg.
            string path = Path.Combine(folder, "sauvegarde.json");
            Directory.CreateDirectory(folder);
            SavedCharacter hero = Inventory.Outfit(PlayerCharacters.Create(AdventureSession.PlayerId, AdventureSession.PlayerClass, Progression), ItemsCatalog);
            File.WriteAllText(path, SaveJsonReader.Write(new WorldSave("zone.vallons", 0, 0, new[] { PlayerCharacters.PlacesKey, "zone.vallons/safe/place_du_bourg" },
                hero, resume: new SavedResume("place_du_bourg"))));
            AdventureSession a = Adventure(path);
            Assert.NotNull(a.Collections);
            IReadOnlyList<ExploitEntry> exploits = a.Exploits();
            Assert.Equal(Catalog.Exploits.Count, exploits.Count);
            Assert.All(exploits.Where(e => e.Hidden && !e.Done), e => Assert.Equal("???", e.Name));   // un caché garde son nom secret
            Assert.Contains(exploits, e => !e.Done && e.Progress != null);   // l'avancement d'un haut fait mesuré
            Assert.All(a.Bestiary(), s => Assert.False(s.Known));
            Assert.Equal((Catalog.Books.Count, Catalog.Trophies.Count), (a.Library().Count, a.Trophies().Count));
            var score = a.ExploitScore();
            Assert.Equal((Catalog.Exploits.Count, 500), (score.Total, score.NextTier));
            // Un livre du sac se lit depuis l'aventure : rangé dans la bibliothèque, annoncé, la place libérée.
            Assert.Equal(InventoryRefusal.None, a.World.Inventory.Add("item.livre_des_vallons", 1));
            Assert.True(a.IsBook("item.livre_des_vallons"));
            Assert.Equal(CollectionRefusal.None, a.ReadBook("item.livre_des_vallons"));
            Assert.Contains(a.DrainMessages(), m => m.Contains("Les Vallons d'Aube, de la source au col", StringComparison.Ordinal));
            BookEntry read = a.Library().Single(b => b.Item == "item.livre_des_vallons");
            Assert.True(read.Read);
            Assert.True(read.Pages.Count >= 3);
            Assert.Equal(CollectionRefusal.NothingThere, a.ReadBook("item.livre_des_vallons"));
            // Les titres de la guilde, des cartes, des fêtes et des collections sont dans la même liste.
            Assert.Empty(a.AllTitles());
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }
}
