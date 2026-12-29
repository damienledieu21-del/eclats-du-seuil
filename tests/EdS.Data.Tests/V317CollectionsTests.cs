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

    internal static CollectionsBook Catalog => Shipped.Value.Book!;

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
        Assert.Equal((5, "0.16.0-provisoire"), (book.SchemaVersion, book.ContentVersion));   // V3.24.7 : 0.14.0 (Nuit Rouge : haut fait, apparence, reflets) ; V3.24.8 : 0.13.0 (Échos qui racontent, PR #414) ; V3.24.9 : schéma 4, 0.12.0 (album complet) ; V3.24.5 : 0.11.0 ; V3.24.2 : 0.9.0 (Brisaille : espèce et trophée ; 0.8.0 est pris par la V3.23.27) ; V3.23.27 : 0.8.0 (île des saules dormants, butins des grottes noyées ; 0.7.0 est pris par la V3.24.1) ; V3.24.1 : 0.7.0 (0.6.0 est pris par V3.23.26 ; cloches : deux hauts faits, deux titres, la chanson du colporteur)   // V3.21 : 0.4.0 (hauts faits de l'Érance et du frère Gaucelin, seuils de l'exploration) ; V3.20 : 0.3.0 (haut fait du Serment, butin des pierres) ; V3.19 : version 2, les grandeurs de l'exploration   // V3.22 : rares nommées et arène du camp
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
        // V3.22 : et ceux des rares nommées et des défis de l'arène du camp.
        facts.UnionWith(RaresJsonReader.DeclaredFacts(RaresJsonReader.PathIn(DataDirectory)));
        facts.UnionWith(ArenaJsonReader.DeclaredFacts(ArenaJsonReader.PathIn(DataDirectory)));
        CollectionsBook book = Catalog;
        Assert.All(book.Trophies.Where(t => t.Fact != null), t => Assert.Contains(t.Fact!, facts));
        // V3.21 : les réveils renforcés vaincus (« fact.erance.<donjon>.vaincue ») comptent aussi pour les hauts faits (sans trophée).
        var erance = new HashSet<string>(facts, StringComparer.Ordinal);
        foreach (JsonNode? d in JsonNode.Parse(File.ReadAllText(Path.Combine(DataDirectory, "world", "dungeons.json")))!["data"]!["dungeons"]!.AsArray())
            erance.Add("fact.erance." + d!["id"]!.GetValue<string>() + ".vaincue");
        // V3.24.1 : les sept cloches sonnées et la salle cachée ouverte (faits posés par le cœur, sans trophée).
        erance.Add(EdS.World.WorldSession.BellsFact);
        erance.Add(EdS.World.WorldSession.StagFact);
        // V3.24.8 : les douze Échos-souvenirs regardés, puis les treize (faits posés par le cœur, sans trophée).
        erance.Add(EdS.World.WorldSession.EchoesTwelveFact);
        erance.Add(EdS.World.WorldSession.EchoesAllFact);
        // V3.25.6 : le mariage célébré (appris par l'histoire) et les sept pièces de ta main (apprises par la grande commande).
        erance.Add("fact.v325.noces.maries");
        erance.UnionWith(StallsJsonReader.DeclaredFacts(StallsJsonReader.PathIn(DataDirectory)).Where(f => f.EndsWith(".main", StringComparison.Ordinal)));
        // V3.24.4 : les faits de l'Héroïque, posés par le cœur (course finie, paliers de temps, chaque chef du donjon tombé en Héroïque).
        foreach (Dungeons.Dungeon d in V321DonjonsTests.Book.Dungeons.Where(d => d.Heroic != null))
        {
            erance.Add(d.HeroicFact);
            foreach (Dungeons.HeroicTier t in new[] { Dungeons.HeroicTier.Bronze, Dungeons.HeroicTier.Silver, Dungeons.HeroicTier.Gold }) erance.Add(d.HeroicTierFact(t));
            foreach (string z in d.Zones)
                foreach (var chief in V321DonjonsTests.Linked.First(l => l.Id == z).Chiefs) erance.Add(d.HeroicChiefFact(chief.Id));
        }
        // V3.24.7 : la première faille de la lune refermée (fait de la récompense des failles de la lune, moon.json).
        foreach (JsonNode? r in JsonNode.Parse(File.ReadAllText(Path.Combine(DataDirectory, "world", "moon.json")))!["data"]!["rifts"]!.AsArray())
            erance.Add(r!["reward"]!["fact"]!.GetValue<string>());
        Assert.All(book.Exploits.SelectMany(e => e.When.Facts), f => Assert.Contains(f, erance));
        // Chaque chef des Vallons et des dessous (hors souvenir de la Rupture) a son trophée, à exposer dans la maison.
        // V3.22 : chaque rare nommée aussi ; les épreuves de l'arène, elles, donnent leur trophée par objet (la couronne de la Fosse).
        Assert.All(facts.Where(f => f != "fact.ch1.souvenir.vecu" && !f.StartsWith("fact.arene.", StringComparison.Ordinal)), f => Assert.Contains(book.Trophies, t => t.Fact == f));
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
        // Chaque livre se trouve : vendu par un marchand, ou donné par une quête ; V3.21 : ou par une découverte (le fantôme de la crypte).
        string merchants = File.ReadAllText(MerchantsPath);
        string story = File.ReadAllText(StoryJsonReader.StoryPathIn(DataDirectory));
        string exploration = File.ReadAllText(Path.Combine(DataDirectory, "world", "exploration.json"));
        Assert.All(book.Books, b => Assert.True(merchants.Contains("\"" + b.Item + "\"", StringComparison.Ordinal)
            || story.Contains("\"id\": \"" + b.Item + "\"", StringComparison.Ordinal) || exploration.Contains("\"item\": \"" + b.Item + "\"", StringComparison.Ordinal), b.Item));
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
    [InlineData("titre_orphelin", "$.data.titles[52]", ValidationCode.InvalidValue)]   // V3.24.8 : et celui des Échos ; V3.24.9 : et le titre de l'album complet ; V3.19 : quatre titres de l'exploration avant lui ; V3.22 : et six de l'arène et des rares ; V3.24.1 : et deux des cloches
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
        Assert.Equal((10, 4, 24), (ItemsCatalog.SchemaVersion, ItemsCatalog.BagSlots, ItemsCatalog.InventorySize));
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
        Assert.Contains(SaveVersion.Current, text, StringComparison.Ordinal);   // V3.19 : écrite en 35 (exploration)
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
    [InlineData("\"schemaVersion\": {current}", "\"schemaVersion\": 33", "$.data.character.collections", ValidationCode.UnknownField)]   // V3.19 : courante
    [InlineData("[\"exploit.cent_victoires\", \"exploit.premier_sang\"]", "[\"exploit.premier_sang\", \"exploit.cent_victoires\"]", "$.data.character.collections.exploits[1]", ValidationCode.InvalidValue)]
    [InlineData("\"species.loup\": 120", "\"species.loup\": 0", "$.data.character.collections.bestiary.species.loup", ValidationCode.OutOfRange)]
    [InlineData("\"trophy.croc_gris\"", "\"croc_gris\"", "$.data.character.collections.trophies[0]", ValidationCode.InvalidValue)]
    [InlineData("\"bags\": [\"item.besace_de_toile\"]", "\"bags\": []", "$.data.character.bags", ValidationCode.OutOfRange)]
    public void Sauvegarde_v34_refus(string from, string to, string path, ValidationCode code)
    {
        SavedCharacter hero = PlayerCharacters.Create("bastion", "class.bastion", Progression).WithCollections(Sample).WithBags(new[] { "item.besace_de_toile" });
        string bad = SaveJsonReader.Write(new WorldSave("zone.vallons", 10, 1, Array.Empty<string>(), hero)).Replace(SaveVersion.Expand(from), to, StringComparison.Ordinal);
        SaveLoadResult read = SaveJsonReader.Read(bad);
        Assert.False(read.IsValid);
        Assert.Contains(read.Report.Errors, e => e.Path == path && e.Code == code);
    }

    [Fact]
    public void Sauvegarde_v33_lue_puis_ecrite_en_v34()
    {
        string v34 = SaveJsonReader.Write(new WorldSave("zone.vallons", 10, 1, Array.Empty<string>(), PlayerCharacters.Create("bastion", "class.bastion", Progression)));
        string v33 = v34.Replace(SaveVersion.Current, "\"schemaVersion\": 33", StringComparison.Ordinal);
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
    public void Le_bonus_suit_l_attaquant_le_plus_proche_meme_sans_bonus()
    {
        // Remarque Codex (PR #363) : l'attaquant le plus proche est choisi avant de regarder son bonus.
        CollectionsBook book = Catalog;
        Species loup = book.SpeciesOf("loup1")!;
        Species sanglier = book.SpeciesOf("sanglier1")!;
        Func<Species, bool> seulLeLoup = s => s.Id == loup.Id;
        // Le plus proche n'a pas de bonus (sanglier), un loup maîtrisé plus loin : aucun bonus.
        Assert.Null(WorldSession.NearestWithBonus(new (long, Species?)[] { (900, loup), (100, sanglier) }, seulLeLoup));
        // Le plus proche est un chef hors bestiaire : aucun bonus.
        Assert.Null(WorldSession.NearestWithBonus(new (long, Species?)[] { (900, loup), (100, null) }, seulLeLoup));
        // Le plus proche est le loup maîtrisé : son bonus.
        Assert.Same(loup, WorldSession.NearestWithBonus(new (long, Species?)[] { (100, loup), (900, sanglier) }, seulLeLoup));
        // À égalité, le premier dans l'ordre du moteur.
        Assert.Null(WorldSession.NearestWithBonus(new (long, Species?)[] { (100, sanglier), (100, loup) }, seulLeLoup));
        Assert.Same(loup, WorldSession.NearestWithBonus(new (long, Species?)[] { (100, loup), (100, sanglier) }, seulLeLoup));
        // Personne n'attaque : aucun bonus.
        Assert.Null(WorldSession.NearestWithBonus(Array.Empty<(long, Species?)>(), seulLeLoup));
    }

    [Fact]
    public void La_carte_d_aventurier_et_les_collections_ne_se_superposent_pas()
    {
        // Remarque Codex (PR #363) : les deux onglets du journal s'excluent ; chacun efface l'autre en s'ouvrant.
        string game = Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game");
        string guild = File.ReadAllText(Path.Combine(game, "AdventureBook.Guild.cs"));
        string collections = File.ReadAllText(Path.Combine(game, "AdventureBook.Collections.cs"));
        Assert.Contains("_cardShown = true; _collectionsShown = false;", guild);
        Assert.DoesNotContain("Left = () => _cardShown = true;", guild);
        int open = collections.IndexOf("_collectionsShown = true;", StringComparison.Ordinal);
        Assert.True(open >= 0);
        Assert.Contains("_cardShown = false;", collections.Substring(open, 120));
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

    // --- Relecture indépendante de la PR #363 -----------------------------------------------------------------------------------

    [Fact]
    public void Place_de_sacs_au_dela_de_la_premiere_libre_refusee()
    {
        // Les sacs sont rangés sans trou : une place désignée est occupée (échange) ou la première libre ; plus loin, refusé sans rien changer.
        Inventory inv = Bagged(0, "item.besace_de_toile", "item.besace_de_toile", "item.sac_des_profondeurs");
        Assert.Equal(InventoryRefusal.WrongSlot, inv.EquipBag(0, 1));
        Assert.Equal(InventoryRefusal.WrongSlot, inv.EquipBag(0, -1));
        Assert.Equal((24, 3, 0), (inv.Capacity, inv.Stacks.Count, inv.Bags.Count));
        Assert.Equal(InventoryRefusal.None, inv.EquipBag(0, 0));   // la première libre
        Assert.Equal(InventoryRefusal.WrongSlot, inv.EquipBag(0, 2));
        Assert.Equal(InventoryRefusal.WrongSlot, inv.EquipBag(0, 3));
        Assert.Equal((32, 2, 1), (inv.Capacity, inv.Stacks.Count, inv.Bags.Count));
        Assert.Equal(InventoryRefusal.None, inv.EquipBag(0, 1));
        Assert.Equal(new[] { "item.besace_de_toile", "item.besace_de_toile" }, inv.Bags);
    }

    /// <summary>Personnage d'une vraie partie de version 33 : inventaire, équipement, maison (posée, coffre, besoins donnés), histoire, métiers,
    /// pêche, corruption, fête, événements, apparence, expérience et argent.</summary>
    private static SavedCharacter RichV33()
    {
        var stacks = new[] { new ItemStack("item.potion_de_soin", 3), new ItemStack("item.bois", 12), new ItemStack("item.gambison", 1) };
        var worn = new Dictionary<string, string> { ["shield"] = "item.ecu_du_novice", ["shard"] = "item.eclat_du_seuil_endormi" };
        var placed = new[] { new SavedPiece("meuble_lit", 0, 4, 0), new SavedPiece("meuble_etabli", 10, 4, 0) };
        return PlayerCharacters.Create("bastion", "class.bastion", Progression)
            .WithXp(2400)
            .WithItems(stacks, worn)
            .WithMoney(4321)
            .WithProfessions(new Dictionary<string, long> { ["bucheronnage"] = 1 })
            .WithStory(new SavedStory(new[] { "fact.croc_gris.vaincu" }))
            .WithHome(new SavedHome(1, new[] { new KeyValuePair<string, long>("planches", 4) }, placed, new[] { new ItemStack("item.planche", 5) }))
            .WithFishing(new SavedFishing(7, new[] { new SavedCatch("item.gardon", 2, 21) }))
            .WithCorruption(new SavedCorruption(new[] { new KeyValuePair<string, long>("pierres_ouest", 6) }))
            .WithFeasts(new SavedFeasts(new[] { new SavedFeast("festival.lanternes", 12) }))
            .WithEvents(new[] { new SavedEvent("zone.vallons/attaque_hameau", 1, 0, 1, EventOutcome.Won) });
    }

    [Fact]
    public void Sauvegarde_v33_riche_relue_puis_ecrite_en_v34_sans_perte()
    {
        string v34 = SaveJsonReader.Write(new WorldSave("zone.vallons", 1234, 3, new[] { PlayerCharacters.PlacesKey, "zone.vallons/safe/place_du_bourg" }, RichV33(),
            resume: new SavedResume("place_du_bourg")));
        foreach (string field in new[] { "\"inventory\"", "\"equipment\"", "\"home\"", "\"story\"", "\"professions\"", "\"fishing\"", "\"corruption\"", "\"feasts\"", "\"events\"" })
            Assert.Contains(field, v34, StringComparison.Ordinal);
        Assert.DoesNotContain("\"collections\"", v34, StringComparison.Ordinal);
        Assert.DoesNotContain("\"bags\"", v34, StringComparison.Ordinal);
        string v33 = v34.Replace(SaveVersion.Current, "\"schemaVersion\": 33", StringComparison.Ordinal);
        SaveLoadResult read = SaveJsonReader.Read(v33);
        Assert.True(read.IsValid, read.Report.ToString());
        Assert.True(read.Save!.Character!.Collections.IsEmpty);
        Assert.Empty(read.Save.Character.Bags);
        Assert.Equal(v34, SaveJsonReader.Write(read.Save));   // réécrite en v34 octet pour octet : rien de perdu
        Assert.True(MiniJsonSchema.Load(Path.Combine(AppContext.BaseDirectory, "data", "schemas", "save.schema.json")).IsValid(JsonDocument.Parse(v34).RootElement));
        // Reprise en jeu puis sauvegarde : l'inventaire, l'équipement, la maison et le reste passent tels quels ; le bestiaire commence vide.
        WorldSession w = Calm(read.Save.Character);
        w.Step();
        SavedCharacter after = w.Save().Character!;
        SavedCharacter before = read.Save.Character;
        Assert.Equal(before.Inventory.Append(new ItemStack("item.trophee_croc_gris", 1)), after.Inventory);   // + la pièce du trophée de Croc-Gris
        Assert.Equal(before.Equipment, after.Equipment);
        Assert.Equal((before.Money, before.Xp), (after.Money, after.Xp));
        Assert.Equal(before.Home!.Placed.Select(p => (p.Piece, p.X, p.Z)), after.Home!.Placed.Select(p => (p.Piece, p.X, p.Z)));
        Assert.Equal(before.Home.Chest, after.Home.Chest);
        Assert.Equal(before.Fishing!.Casts, after.Fishing!.Casts);
        Assert.Contains("fact.croc_gris.vaincu", after.Story.Facts);
        Assert.Empty(after.Bags);
        Assert.Single(after.Collections.Trophies);   // le fait de Croc-Gris remet son trophée
        // Un objet « collections » vide (limite assumée) est accepté puis réécrit sans le champ.
        string empty = v34.Replace("\"character\": {", "\"character\": {\n      \"collections\": {},", StringComparison.Ordinal);
        SaveLoadResult blank = SaveJsonReader.Read(empty);
        Assert.True(blank.IsValid, blank.Report.ToString());
        Assert.Equal(v34, SaveJsonReader.Write(blank.Save!));
    }

    /// <summary>Frappe le loup <paramref name="wolf"/> jusqu'à sa mort : (mort ?, expériences gagnées).</summary>
    private static (bool Dead, int Gains) Strike(WorldSession w, string wolf)
    {
        int gains = 0;
        for (int i = 0; i < 1200; i++)
        {
            if (i % 20 == 0)
                try { w.Zone.Engine.Submit(new CombatCommand(w.Zone.Engine.CurrentTick * 50, w.CombatantId, "skill.bastion.frappe_du_rempart", wolf)); }
                catch (ArgumentException) { }
                catch (InvalidOperationException) { }
            gains += w.Step().Experience.Count;
            if (w.Zone.Engine.View(wolf).IsDead) return (true, gains);
        }
        return (false, gains);
    }

    [Fact]
    public void Bestiaire_une_mort_comptee_une_fois_avec_la_meme_garde_que_l_experience()
    {
        // Une mort n'est donnée qu'une fois par vie (registre de la zone, FirstTime) ; le bestiaire passe par la même garde que l'expérience
        // (même boucle de récompense, après FirstTime, la présence et HurtByCharacter) : une victoire, une seule entrée.
        WorldSession first = Near(PlayerCharacters.Create("bastion", "class.bastion", Progression));
        (bool dead, int gains) = Strike(first, first.CurrentCreature("loup1"));
        Assert.True(dead);
        Assert.Equal((1, 1L), (gains, first.CollectionsState.WinsOf("species.loup")));
        // La même mort ne se recompte pas pendant que la partie continue.
        for (int i = 0; i < 3 * WorldSession.CollectionsCheckTicks; i++) gains += first.Step().Experience.Count;
        Assert.Equal((1, 1L), (gains, first.CollectionsState.WinsOf("species.loup")));
        // Reprise de la sauvegarde (clés de mort purgées, V2.26) : le loup d'une session nouvelle est une nouvelle vie, une nouvelle victoire.
        WorldSave saved = SaveJsonReader.Read(SaveJsonReader.Write(first.Save())).Save!;
        Assert.Equal(1, saved.Character!.Collections.WinsOf("species.loup"));
        WorldSession again = Near(saved.Character);
        (bool deadAgain, int gainsAgain) = Strike(again, again.CurrentCreature("loup1"));
        Assert.True(deadAgain);
        Assert.Equal((1, 2L), (gainsAgain, again.CollectionsState.WinsOf("species.loup")));
    }

    [Fact]
    public void Bestiaire_meme_garde_que_l_experience_bete_tuee_par_une_bete_forme_du_boss()
    {
        // Une bête tuée par d'autres bêtes (HurtByCharacter faux, V2.4, vérifié au moteur par V24AnimauxTests), une mort déjà vue (FirstTime
        // faux) ou une forme du Grand Solitaire ne donnent rien : le bestiaire est compté dans la même boucle de récompense, après ces gardes.
        // Dans le monde, les bêtes visent toujours le personnage présent : la mêlée de bêtes seules ne se met pas en scène en session (essayé).
        string source = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "src", "EdS.World", "WorldSession.cs"));
        int reward = source.IndexOf("private void Reward(", StringComparison.Ordinal);
        int end = source.IndexOf("experience = gains;", reward, StringComparison.Ordinal);
        string body = source[reward..end];
        int count = body.IndexOf("CountVictory(", StringComparison.Ordinal);
        Assert.True(count > 0);
        Assert.Equal(count, body.LastIndexOf("CountVictory(", StringComparison.Ordinal));   // un seul appel
        foreach (string guard in new[] { "!e.FirstTime", "if (IsWorldBossForm(e.Combatant)) continue;", "if (!here || !creature.HurtByCharacter) continue;" })
        {
            int at = body.IndexOf(guard, StringComparison.Ordinal);
            Assert.InRange(at, 0, count);
        }
        Assert.Single(Regex.Matches(source, @"CountVictory\("));   // compté nulle part ailleurs dans la session
    }

    [Fact]
    public void Bestiaire_creature_d_evenement_comptee_une_fois_pour_l_espece_de_son_modele()
    {
        // L'attaque du hameau (V2.5) n'a que des loups du pré : chaque victoire donnant de l'expérience compte une fois, au bestiaire du loup.
        ZoneDefinition zone = V25EvenementsTests.Weak(86, -38);
        EventOccurrence o = V25EvenementsTests.First(zone, "attaque_hameau");
        WorldSession w = V25EvenementsTests.Session(zone, WorldEventSchedule.TickAt(V25EvenementsTests.Clock, o.StartAt) - 5);
        w.UseCollections(Catalog);
        var deaths = new List<string>();
        for (int i = 0; i < 10; i++) deaths.AddRange(w.Step().Experience.Select(x => x.Source.Combatant));
        CombatEngine e = w.Zone.Engine;
        for (int i = 0; i < 120 * 20; i++)
        {
            string? target = w.WorldEvents.SelectMany(v => v.Creatures).FirstOrDefault(t => e.View(t).IsPresent && !e.View(t).IsDead);
            CombatantView me = e.View(w.CombatantId);
            if (me.IsDead || target is null) break;
            CombatantView it = e.View(target);
            long now = e.CurrentTick * 50;
            string[] skills = w.Character.ActiveSkills.Append(w.Character.Ultimate).OfType<string>().ToArray();
            try { e.Submit(new CombatCommand(now, w.CombatantId, skills[i % skills.Length], target)); }
            catch (ArgumentException) { }
            if (me.Position is EdS.Domain.Space.GroundVector a && it.Position is EdS.Domain.Space.GroundVector b)
            {
                double dx = (b.X.Raw - a.X.Raw) / 1e4, dz = (b.Z.Raw - a.Z.Raw) / 1e4, d = Math.Sqrt(dx * dx + dz * dz);
                try
                {
                    e.Submit(d > 2.2
                        ? new CombatCommand(now, w.CombatantId, new EdS.Domain.Space.GroundVector(EdS.Domain.Numerics.Fixed.FromRaw((long)(dx / d * 1e4)), EdS.Domain.Numerics.Fixed.FromRaw((long)(dz / d * 1e4))))
                        : new CombatCommand(now, w.CombatantId, CombatAction.Stop));
                }
                catch (ArgumentException) { }
            }
            deaths.AddRange(w.Step().Experience.Select(x => x.Source.Combatant));
        }
        for (int i = 0; i < 3; i++) deaths.AddRange(w.Step().Experience.Select(x => x.Source.Combatant));
        Assert.Contains(deaths, c => c.StartsWith("loup1_ev", StringComparison.Ordinal));   // des créatures de l'événement, vaincues
        Assert.Equal(deaths.Count, deaths.Distinct().Count());
        // Une victoire, une seule entrée au bestiaire : toutes espèces confondues, autant de victoires que d'expériences gagnées.
        Assert.Equal(deaths.Count, w.CollectionsState.Bestiary.Values.Sum());
        Assert.True(w.CollectionsState.WinsOf("species.loup") >= deaths.Count(c => c.StartsWith("loup1_ev", StringComparison.Ordinal)));
    }

    [Fact]
    public void Bestiaire_le_grand_solitaire_ne_compte_pas_comme_une_bete_son_trophee_une_fois()
    {
        WorldBossOccurrence occ = GrandSolitaireMondeTests.FirstOccurrence();
        WorldSession w = GrandSolitaireMondeTests.Open();
        w.UseCollections(Catalog);
        GrandSolitaireMondeTests.At(w, occ.SignsStartMs + GrandSolitaireMondeTests.Boss.SignsMs + 2000);
        WorldBossEvent e = w.WorldBossNow("grand_solitaire")!;
        Assert.True(e.Damage(w.CombatantId, e.MaxHealth));
        GrandSolitaireMondeTests.At(w, e.NowMs + 1000);
        for (int i = 0; i < 2 * WorldSession.CollectionsCheckTicks; i++) w.Step();
        Assert.Empty(w.CollectionsState.Bestiary);   // le boss du monde n'est pas une bête du bestiaire
        Assert.Contains("trophy.grand_solitaire", w.CollectionsState.Trophies);
        Assert.Contains("exploit.grand_solitaire", w.CollectionsState.Exploits);
        Assert.Single(w.DrainCollectionEvents(), x => x.Kind == CollectionEventKind.ExploitUnlocked && x.Id == "exploit.grand_solitaire");
        // Ses formes dans le moteur ne sont l'espèce de personne (une mort de forme n'est jamais une victoire du bestiaire).
        foreach (string form in GrandSolitaireMondeTests.Boss.Phases.Select(p => p.Form!.Id))
            Assert.Null(Catalog.SpeciesOf(form));
        for (int i = 0; i < 2 * WorldSession.CollectionsCheckTicks; i++) w.Step();
        Assert.DoesNotContain(w.DrainCollectionEvents(), x => x.Id == "exploit.grand_solitaire");
    }

    [Fact]
    public void Sacs_en_session_refuses_en_combat_reserve_du_combat_intacte()
    {
        var stacks = new List<ItemStack> { new ItemStack("item.potion_de_soin", 3), new ItemStack("item.besace_de_toile", 1) };
        SavedCharacter hero = PlayerCharacters.Create("bastion", "class.bastion", Progression).WithItems(stacks, new Dictionary<string, string>());
        // En combat (le loup engagé) : refusé, rien ne bouge, la réserve des potions emportées reste la même.
        WorldSession fight = Near(hero);
        for (int i = 0; i < 200 && !fight.InCombatForGear; i++) fight.Step();
        Assert.True(fight.InCombatForGear);
        int reserved = fight.Inventory.Reserved("item.potion_de_soin");
        Assert.True(reserved > 0);
        var before = fight.Inventory.Stacks.ToList();
        int bag = before.FindIndex(st => st.Item == "item.besace_de_toile");
        Assert.Equal(InventoryRefusal.InCombat, fight.EquipBag(bag));
        Assert.Equal(InventoryRefusal.InCombat, fight.UnequipBag(0));
        Assert.Equal(before, fight.Inventory.Stacks);
        Assert.Empty(fight.Inventory.Bags);
        Assert.Equal(reserved, fight.Inventory.Reserved("item.potion_de_soin"));
        // Au calme : permis ; la réserve et les potions restent.
        WorldSession calm = Calm(hero);
        calm.Step();
        int kept = calm.Inventory.Reserved("item.potion_de_soin");
        Assert.True(kept > 0);
        Assert.Equal(InventoryRefusal.None, calm.EquipBag(calm.Inventory.Stacks.ToList().FindIndex(st => st.Item == "item.besace_de_toile")));
        Assert.Equal((32, kept, 3), (calm.Inventory.Capacity, calm.Inventory.Reserved("item.potion_de_soin"), calm.Inventory.Count("item.potion_de_soin")));
        // Plein au-delà de 24 (potions réservées comprises) : ôter le sac est refusé, rien ne bouge.
        while (calm.Inventory.Stacks.Count < 30) Assert.Equal(InventoryRefusal.None, calm.Inventory.Add(new ItemStack("item.gambison", 1)));
        var full = calm.Inventory.Stacks.ToList();
        Assert.Equal(InventoryRefusal.BagNotEmpty, calm.UnequipBag(0));
        Assert.Equal(full, calm.Inventory.Stacks);
        Assert.Equal(new[] { "item.besace_de_toile" }, calm.Inventory.Bags);
        Assert.Equal(kept, calm.Inventory.Reserved("item.potion_de_soin"));
    }

    [Fact]
    public void Places_de_sacs_prises_un_meilleur_sac_remplace_un_porte_en_session()
    {
        // Revue Codex de la PR #363 : quatre sacs portés et l'inventaire plein au-delà de 24 : ôter un sac est refusé, porter le grand sac sans
        // place aussi ; l'échange direct à une place (EquipBag(place, slot)) passe, atomique, et reste refusé en combat.
        string[] worn = { "item.besace_de_toile", "item.besace_de_toile", "item.besace_de_toile", "item.besace_de_toile" };
        var stacks = new List<ItemStack> { new ItemStack("item.sac_des_profondeurs", 1) };
        while (stacks.Count < 50) stacks.Add(new ItemStack("item.gambison", 1));
        SavedCharacter hero = PlayerCharacters.Create("bastion", "class.bastion", Progression).WithItems(stacks, new Dictionary<string, string>()).WithBags(worn);
        WorldSession calm = Calm(hero);
        calm.Step();
        int big = calm.Inventory.Stacks.ToList().FindIndex(st => st.Item == "item.sac_des_profondeurs");
        Assert.Equal((56, 4), (calm.Inventory.Capacity, calm.Inventory.Bags.Count));
        Assert.Equal(InventoryRefusal.BagSlotsFull, calm.EquipBag(big));
        Assert.Equal(InventoryRefusal.BagNotEmpty, calm.UnequipBag(2));
        Assert.Equal(InventoryRefusal.WrongSlot, calm.EquipBag(big, 4));
        var before = calm.Inventory.Stacks.ToList();
        Assert.Equal(worn, calm.Inventory.Bags);
        Assert.Equal(before, calm.Inventory.Stacks);
        // Échange à la place 2 : le grand sac la prend, la besace revient dans l'inventaire (une place de plus que le sac qui part).
        Assert.Equal(InventoryRefusal.None, calm.EquipBag(big, 2));
        Assert.Equal((64, "item.sac_des_profondeurs"), (calm.Inventory.Capacity, calm.Inventory.Bags[2]));
        Assert.Equal(before.Count, calm.Inventory.Stacks.Count);
        Assert.Equal(1, calm.Inventory.Count("item.besace_de_toile"));
        Assert.Equal(0, calm.Inventory.Count("item.sac_des_profondeurs"));
        // En combat, le même échange est refusé sans rien changer.
        WorldSession fight = Near(hero);
        for (int i = 0; i < 200 && !fight.InCombatForGear; i++) fight.Step();
        Assert.True(fight.InCombatForGear);
        int place = fight.Inventory.Stacks.ToList().FindIndex(st => st.Item == "item.sac_des_profondeurs");
        var held = fight.Inventory.Stacks.ToList();
        Assert.Equal(InventoryRefusal.InCombat, fight.EquipBag(place, 2));
        Assert.Equal(held, fight.Inventory.Stacks);
        Assert.Equal(worn, fight.Inventory.Bags);
        // L'interface passe la place : sac choisi quand les places sont prises, puis clic sur une place portée = échange.
        string ui = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "AdventureBook.Collections.cs"));
        string book = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "AdventureBook.cs"));
        Assert.Contains("else if (_session.IsBag(item.Id)) UseBagItem(place, item.Id);", book, StringComparison.Ordinal);
        Assert.Contains("if (refusal == InventoryRefusal.BagSlotsFull)", ui, StringComparison.Ordinal);
        Assert.Contains("_session.EquipBag(place, slot);", ui, StringComparison.Ordinal);
        Assert.Contains("() => ClickBagSlot(slot)", ui, StringComparison.Ordinal);
        Assert.Contains("clique la place du sac à remplacer", Texts.Get("text.ui.bag.refus.bagslotsfull"), StringComparison.Ordinal);
    }

    [Fact]
    public void Journal_des_collections_chaque_liste_se_feuillette_contenu_livre_compris()
    {
        // Revue Codex de la PR #363 : 37 espèces depuis le V3.18 pour 18 lignes ; chaque liste du journal se feuillette (rang de la page + ligne),
        // sélection comprise, pour que rien du contenu livré ne soit hors d'atteinte.
        string ui = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "AdventureBook.Collections.cs"));
        int Rows(string name) => int.Parse(Regex.Match(ui, @"\b" + name + @" = (\d+)").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        var lists = new (string Field, string Rows, int PerPage, int Delivered)[]
        {
            ("_exploitPager", "ExploitRows", Rows("ExploitRows"), Catalog.Exploits.Count),
            ("_speciesPager", "SpeciesRows", Rows("SpeciesRows"), Catalog.Species.Count),
            ("_titlePager", "CollectionTitleRows", Rows("CollectionTitleRows"), Catalog.Titles.Count),
            ("_bookPager", "BookRows", Rows("BookRows"), Catalog.Books.Count),
            ("_trophyPager", "2 * TrophyRows", 2 * Rows("TrophyRows"), Catalog.Trophies.Count),
        };
        foreach (var l in lists)
        {
            Assert.Contains($"{l.Field} = new Pager(root, {l.Rows}, ", ui, StringComparison.Ordinal);
            Assert.Contains($"{l.Field}.Refresh(", ui, StringComparison.Ordinal);
            Assert.Contains($"int index = {l.Field}.First + i;", ui, StringComparison.Ordinal);
            // Règle des pages (Pager.Refresh) : ceil(n / lignes) pages ; la dernière entrée livrée est sur la dernière page, à une ligne existante.
            int pages = (l.Delivered + l.PerPage - 1) / l.PerPage;
            Assert.True(pages >= 1 && (pages - 1) * l.PerPage <= l.Delivered - 1 && l.Delivered - 1 - (pages - 1) * l.PerPage < l.PerPage, l.Field);
        }
        Assert.True(Catalog.Species.Count > Rows("SpeciesRows"));   // le bestiaire livré tient sur plusieurs pages
        Assert.True(Catalog.Exploits.Count > Rows("ExploitRows"));
        Assert.Contains("_speciesSelected = _speciesPager.First + index", ui, StringComparison.Ordinal);
        Assert.Contains("_bookSelected = _bookPager.First + index", ui, StringComparison.Ordinal);
        Assert.Contains("_collectionTitleIds[i] = used ? titles[index].Id : null;", ui, StringComparison.Ordinal);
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
