using System.Text.Json;
using System.Text.Json.Nodes;
using EdS.Data.Items;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.Data.Validation;
using EdS.Data.Zones;
using EdS.Domain.Combat;
using EdS.Domain.Stats;
using EdS.Runtime;
using EdS.Simulation.Randomness;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.20 (forge poussée, chantier 28 du plan jusqu'à l'alpha) : catalogue des objets en version 9 (bloc <c>forge</c> : améliorations de +1 à
/// +10, emplacements et pierres à sertir, runes et accords, arme légendaire par classe), sauvegarde en version 36 (amélioration, pierres et
/// rune d'une instance), opérations atomiques de la forge (améliorer, sertir, retirer, graver, effacer) avec un tirage <c>Pcg32</c> sur une
/// clé stable, effets des runes passés au combat comme ceux des objets nommés (aucun changement du moteur), quête de l'arme légendaire.
/// </summary>
[Trait("Category", "World")]
public class V320ForgePousseeTests
{
    private static ItemCatalog Items => ItemsCatalog;

    /// <summary>Devant la forge de Maëlle, et chez Ysarn dans les hautes pierres (le graveur).</summary>
    private static readonly Lazy<ZoneDefinition> AtForge = new Lazy<ZoneDefinition>(() => Zone(-19, -5));
    private static readonly Lazy<ZoneDefinition> AtYsarn = new Lazy<ZoneDefinition>(() => Zone(66, 50));
    private static readonly Lazy<ZoneDefinition> Elsewhere = new Lazy<ZoneDefinition>(() => Zone(-1080, -40));

    private static ItemCatalogLoadResult ItemsMutated(Action<JsonObject> mutate)
    {
        JsonObject root = JsonNode.Parse(File.ReadAllText(ItemJsonReader.PathIn(DataDirectory)))!.AsObject();
        mutate(root);
        return ItemJsonReader.Read(root.ToJsonString(), ShippedData);
    }

    private static JsonObject ForgeOf(JsonObject root) => root["data"]!["forge"]!.AsObject();

    private static string FirstPath(ItemCatalogLoadResult r)
    {
        Assert.False(r.IsValid);
        return r.Report.Errors[0].Path;
    }

    /// <summary>Le Bastion de départ, sa bourse, son sac ; l'épée du novice remplacée par <paramref name="weapon"/> si elle est donnée.</summary>
    private static SavedCharacter Smith(long money, ItemStack? weapon = null, long crafts = 0, params ItemStack[] bag)
    {
        // Niveau 10 : l'épée de garde (niveau 4) et l'anneau de fer (niveau 5) restent portés.
        SavedCharacter hero = Inventory.Outfit(Hero(money), Items).WithXp(Progression.XpToLevel[9]);
        var worn = hero.Equipment.ToDictionary(e => e.Key, e => e.Key == "weapon" && weapon != null ? weapon : new ItemStack(e.Value, 1));
        return hero.WithItems(bag, worn).WithCrafts(crafts);
    }

    private static ItemStack Sword(int upgrade = 0, IEnumerable<string>? gems = null, string? rune = null, ItemQuality quality = ItemQuality.Normal) =>
        new ItemStack("item.epee_de_garde", 1, null, quality, quality == ItemQuality.Masterwork ? "bastion" : null, null, upgrade, gems, rune);

    // --- Catalogue des objets, version 9 --------------------------------------------------------------------------------------------

    [Fact]
    public void Catalogue_en_version_9_avec_la_forge_poussee_livree()
    {
        Assert.Equal((10, 10, "0.40.0-provisoire"), (Items.SchemaVersion, ItemValidator.CurrentSchemaVersion, Items.ContentVersion));   // V3.22 : rares nommées et arène du camp
        ForgeRules f = Items.Forge;
        Assert.Equal(10, f.MaxLevel);
        Assert.Equal(new[] { 100, 100, 95, 90, 80, 70, 60, 45, 35, 30 }, f.Levels.Select(l => l.ChancePercent));
        Assert.Equal(new[] { 2, 4, 6, 8, 10, 13, 16, 20, 25, 30 }, f.Levels.Select(l => l.GainPercent));
        // Décision de Damien du 29 octobre 2026 : un échec ne casse rien ; au-delà de +7, un échec fait perdre un niveau.
        Assert.Equal(new[] { 0, 0, 0, 0, 0, 0, 0, 1, 1, 1 }, f.Levels.Select(l => l.FailLoses));
        // « Par exemple de 30 % de base jusqu'à 100 % » : les aides au plus montent le dernier palier à 100 %.
        Assert.Equal(100, Math.Min(100, f.Levels[^1].ChancePercent + f.Aids.Sum(a => a.ChancePercent * a.Max)));
        Assert.Contains(f.Levels.SelectMany(l => l.Materials), m => m.Item == "item.aile_de_chauve_souris");   // matériaux des donjons (V3.18)
        foreach (string item in new[] { "item.peau_de_salamandre", "item.pince_de_crabe", "item.glande_de_crapaud", "item.minerai_de_fer", "item.griffe_d_ours" })
            Assert.Contains(f.Levels.SelectMany(l => l.Materials), m => m.Item == item);
        Assert.Equal(new[] { 0, 1, 1, 1, 2, 2 }, f.RaritySockets);
        Assert.Equal((1, 3), (f.MasterworkSockets, f.MaxSockets));
        Assert.Equal((12, 7, 3, 3), (f.Gems.Count, f.Runes.Count, f.Accords.Count, f.MaxActiveRunes));
        Assert.Equal("item.veille_aube", f.LegendaryOf("class.bastion"));
        Assert.Equal(new[] { "forge" }, f.Places);
        Assert.Equal(new[] { "hautes_pierres", "coeur_du_seuil" }, f.RunePlaces);
        // Chaque classe chargée a son arme légendaire (une seule classe aujourd'hui).
        foreach (var c in ShippedData.Classes) Assert.NotNull(f.LegendaryOf(c.Definition.Id));
        ItemDefinition legend = Items.Item("item.veille_aube");
        Assert.Equal((ItemRarity.Legendary, true, "weapon", 22), (legend.Rarity, legend.Named, legend.Slot, legend.RequiredLevel));
        Assert.Equal(2, Items.Sockets(legend, ItemQuality.Normal));
        Assert.True(Items.TakesRune(legend));
    }

    [Fact]
    public void Lieux_de_la_forge_et_du_graveur_existent_dans_les_vallons()
    {
        var places = AtForge.Value.Places.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        foreach (string place in Items.Forge.Places.Concat(Items.Forge.RunePlaces)) Assert.Contains(place, places);
    }

    [Fact]
    public void Prix_d_un_palier_monte_avec_le_niveau_de_l_objet()
    {
        // ⌈money × (100 + 10 × (niveau − 1)) / 100⌉ : +1 d'une épée de niveau 4 (40 cuivre) coûte 52 ; +10 d'une arme de niveau 22 coûte 3 255.
        Assert.Equal(52, Items.Forge.UpgradeMoney(1, 4));
        Assert.Equal(1050 * 310 / 100, Items.Forge.UpgradeMoney(10, 22));
        Assert.Equal(40, Items.Forge.UpgradeMoney(1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Items.Forge.UpgradeMoney(11, 1));
    }

    [Fact]
    public void Bonus_d_amelioration_au_moins_le_niveau_jamais_plus_que_le_bonus_de_base()
    {
        ItemDefinition sword = Items.Item("item.epee_de_garde");   // 22 de puissance physique
        Assert.Equal(GearBonus.None, Items.UpgradeBonus(sword, 0));
        Assert.Equal(1, Items.UpgradeBonus(sword, 1).PhysicalPower);   // ⌊22 × 2 %⌋ = 0 : au moins 1
        Assert.Equal(7, Items.UpgradeBonus(sword, 7).PhysicalPower);   // ⌊22 × 16 %⌋ = 3 : au moins 7
        Assert.Equal(10, Items.UpgradeBonus(sword, 10).PhysicalPower);
        ItemDefinition hammer = Items.Item("item.marteau_des_hautes_pierres");   // 70
        Assert.Equal(21, Items.UpgradeBonus(hammer, 10).PhysicalPower);   // ⌊70 × 30 %⌋
        ItemDefinition belt = Items.Item("item.ceinture_de_corde");   // 5 d'endurance maximale
        Assert.Equal(5, Items.UpgradeBonus(belt, 10).MaxEndurance);   // jamais plus que la base
        // Monotone, jamais au-delà de la base, sur tout le catalogue et chaque statistique.
        foreach (ItemDefinition item in Items.Items.Where(Items.Forgeable))
            for (int stat = 0; stat < GearBonus.Fields.Count; stat++)
                for (int level = 1; level <= 10; level++)
                {
                    int v = Items.UpgradeBonus(item, level)[stat];
                    Assert.True(v <= item.Bonus[stat], item.Id);
                    Assert.True(v >= Items.UpgradeBonus(item, level - 1)[stat], item.Id);
                }
        Assert.Equal(GearBonus.None, Items.UpgradeBonus(Items.Item("item.eclat_du_seuil_endormi"), 5));   // l'Éclat ne se forge pas
    }

    [Fact]
    public void Bonus_d_une_instance_compte_amelioration_et_pierres_rien_usee_a_zero()
    {
        ItemStack sword = Sword(5, new[] { "item.grenat_taille" }, quality: ItemQuality.Masterwork);
        Assert.Equal(22 + 4 + 5 + 5, Items.BonusOf(sword).PhysicalPower);   // base, chef-d'œuvre (20 %), +5, grenat taillé
        Assert.Equal(0, Items.BonusOf(sword.WithWear(0)).PhysicalPower);
        Assert.True(sword.IsUnique && sword.IsForged);
        Assert.False(new ItemStack("item.epee_de_garde", 1).IsForged);
    }

    [Fact]
    public void Pire_cumul_compte_la_forge_et_reste_dans_la_limite_du_combat()
    {
        int power = GearBonus.FieldIndex("physicalPower");
        Assert.True(Items.ForgeBound(power) > 0);
        for (int stat = 0; stat < GearBonus.Fields.Count; stat++)
        {
            (long b, long r, long s) = Items.WornBound(stat);
            Assert.True(b >= Items.ForgeBound(stat), GearBonus.Fields[stat]);
            Assert.True(b + r + s + Items.BoonBound(stat) <= GearBonus.MaxValue, GearBonus.Fields[stat]);
        }
        // Huit emplacements partout, chacun d'une pierre de 5 000 d'armure, sur des objets de 20 000 d'armure : la limite est dépassée, surtout
        // par la forge ; refusé, chemin vers la pierre.
        ItemCatalogLoadResult loud = ItemsMutated(r =>
        {
            foreach (JsonNode? item in r["data"]!["items"]!.AsArray())
                if (item!["type"]!.GetValue<string>() == "equipment" && item["slot"]!.GetValue<string>() is not ("shard" or "tool")) item["bonus"] = new JsonObject { ["armor"] = 20_000 };
            ForgeOf(r)["sockets"]!["max"] = 8;
            ForgeOf(r)["sockets"]!["rarity"] = new JsonArray(8, 8, 8, 8, 8, 8);
            ForgeOf(r)["gems"]![4]!["bonus"] = new JsonObject { ["armor"] = 5_000 };
            ForgeOf(r)["gems"]![4]!.AsObject().Remove("slots");
        });
        Assert.False(loud.IsValid);
        Assert.Contains(loud.Report.Errors, e => e.Code == ValidationCode.LimitExceeded && e.Path == "$.data.forge.gems[4].bonus.armor");
    }

    [Theory]
    [InlineData("levels3chance", "$.data.forge.upgrade.levels[3].chancePercent")]
    [InlineData("firstLoses", "$.data.forge.upgrade.levels[0].failLoses")]
    [InlineData("gainDown", "$.data.forge.upgrade.levels[5].gainPercent")]
    [InlineData("unknownMaterial", "$.data.forge.upgrade.levels[2].materials[0].item")]
    [InlineData("aidTooMany", "$.data.forge.upgrade.aids[0].max")]
    [InlineData("socketsDown", "$.data.forge.sockets.rarity[3]")]
    [InlineData("gemEquipment", "$.data.forge.gems[0].item")]
    [InlineData("gemSlot", "$.data.forge.gems[0].slots[0]")]
    [InlineData("runeTooStrong", "$.data.forge.runes.list[0].effects.modifiers[0].add")]
    [InlineData("runeNoText", "$.data.forge.runes.list[1].effects.text")]
    [InlineData("accordUnknown", "$.data.forge.runes.accords[0].runes[1]")]
    [InlineData("accordId", "$.data.forge.runes.accords[1].id")]
    [InlineData("legendaryNotLegendary", "$.data.forge.legendaries[0].item")]
    [InlineData("legendaryClass", "$.data.forge.legendaries[0].class")]
    [InlineData("noForge", "$.data.forge")]
    [InlineData("placeName", "$.data.forge.runes.places[1]")]
    public void Validateur_unique_refuse_avec_un_chemin_precis(string mutation, string path)
    {
        ItemCatalogLoadResult r = ItemsMutated(root =>
        {
            JsonObject f = ForgeOf(root);
            JsonArray levels = f["upgrade"]!["levels"]!.AsArray();
            switch (mutation)
            {
                case "levels3chance": levels[3]!["chancePercent"] = 99; break;
                case "firstLoses": levels[0]!["failLoses"] = 1; break;
                case "gainDown": levels[5]!["gainPercent"] = 8; break;
                case "unknownMaterial": levels[2]!["materials"]![0]!["item"] = "item.inconnu"; break;
                case "aidTooMany": f["upgrade"]!["aids"]![0]!["max"] = 100; break;
                case "socketsDown": f["sockets"]!["rarity"]![3] = 0; break;
                case "gemEquipment": f["gems"]![0]!["item"] = "item.epee_de_garde"; break;
                case "gemSlot": f["gems"]![0]!["slots"]![0] = "shard"; break;
                case "runeTooStrong": f["runes"]!["list"]![0]!["effects"]!["modifiers"]![0]!["add"] = 0.5; break;
                case "runeNoText": f["runes"]!["list"]![1]!["effects"]!.AsObject().Remove("text"); break;
                case "accordUnknown": f["runes"]!["accords"]![0]!["runes"]![1] = "item.minerai_de_fer"; break;
                case "accordId": f["runes"]!["accords"]![1]!["id"] = "set.garde_de_la_tour"; break;
                case "legendaryNotLegendary": f["legendaries"]![0]!["item"] = "item.lame_du_seuil"; break;
                case "legendaryClass": f["legendaries"]![0]!["class"] = "class.inconnue"; break;
                case "noForge": root["data"]!.AsObject().Remove("forge"); break;
                case "placeName": f["runes"]!["places"]![1] = "Cœur"; break;
            }
        });
        Assert.False(r.IsValid);
        Assert.Contains(r.Report.Errors, e => e.Path == path);
    }

    [Theory]
    [InlineData(8)]
    [InlineData(9)]   // la version des sacs (V3.17) : la forge poussée vient en version 10
    public void Versions_anterieures_du_catalogue_refusees(int version)
    {
        ItemCatalogLoadResult r = ItemsMutated(root => root["schemaVersion"] = version);
        Assert.Equal("$.schemaVersion", FirstPath(r));
    }

    // --- Instances : validateur unique et accord au catalogue -----------------------------------------------------------------------

    [Fact]
    public void Instance_travaillee_verifiee_contre_le_catalogue()
    {
        Assert.Null(Items.CheckInstance(Sword(10, new[] { "item.grenat_taille" })));
        Assert.Null(Items.CheckInstance(new ItemStack("item.anneau_de_fer", 1, rune: "item.rune_d_aube")));
        Assert.Contains("2 pierre(s) serties pour 1", Items.CheckInstance(Sword(0, new[] { "item.grenat_taille", "item.grenat_brut" })));
        Assert.Contains("impossible sur", Items.CheckInstance(Sword(0, new[] { "item.ambre_taille" })));   // l'ambre ne va pas sur une arme
        Assert.Contains("inconnue de la forge", Items.CheckInstance(Sword(0, new[] { "item.minerai_de_fer" })));
        Assert.Contains("ne prend pas de rune", Items.CheckInstance(new ItemStack("item.gambison", 1, rune: "item.rune_d_aube")));
        Assert.Contains("ne se forge pas", Items.CheckInstance(new ItemStack("item.eclat_du_seuil_endormi", 1, upgrade: 1)));
        Assert.Contains("quantité 1", Items.CheckInstance(new ItemStack("item.minerai_de_fer", 2, upgrade: 1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Sword(11));
        // Un chef-d'œuvre a un emplacement de plus.
        Assert.Null(Items.CheckInstance(Sword(0, new[] { "item.grenat_taille", "item.grenat_brut" }, quality: ItemQuality.Masterwork)));
    }

    [Fact]
    public void Instance_accordee_au_catalogue_regle_depuis()
    {
        // Le catalogue réglé : sept paliers, les grenats sans place d'arme, l'aube plus une rune.
        ItemCatalog tuned = ItemsMutated(root =>
        {
            JsonObject f = ForgeOf(root);
            JsonArray levels = f["upgrade"]!["levels"]!.AsArray();
            while (levels.Count > 7) levels.RemoveAt(levels.Count - 1);
            f["gems"]![0]!["slots"] = new JsonArray("hands");
            JsonArray runes = f["runes"]!["list"]!.AsArray();
            runes.RemoveAt(0);
            f["runes"]!["accords"]!.AsArray().RemoveAt(0);
        }).Catalog!;
        ItemStack settled = tuned.Settle(Sword(9, new[] { "item.grenat_brut", "item.jaspe_brut" }, "item.rune_d_aube", ItemQuality.Masterwork), out IReadOnlyList<string> notes);
        Assert.Equal(7, settled.Upgrade);
        Assert.Equal(new[] { "item.jaspe_brut" }, settled.Gems);
        Assert.Null(settled.Rune);
        Assert.Equal(3, notes.Count);
        Assert.Null(tuned.CheckInstance(settled));
        ItemStack fine = Sword(3);
        Assert.Same(fine, Items.Settle(fine, out notes));
        Assert.Empty(notes);
    }

    // --- Sauvegarde, version 36 --------------------------------------------------------------------------------------------------

    [Fact]
    public void Sauvegarde_v36_aller_retour_sac_porte_et_forme_canonique()
    {
        Assert.Equal((46, 36, 35, 34, 10, 8), (SaveValidator.CurrentSchemaVersion, SaveValidator.ForgeSince, SaveValidator.ExplorationSince,   // V3.22 : rares nommées et arène du camp
            SaveValidator.CollectionsSince, SaveValidator.MaxUpgrade, SaveValidator.MaxGems));
        SavedCharacter hero = Smith(0, Sword(8, new[] { "item.grenat_taille" }, "item.rune_d_aube"), 0, new ItemStack("item.anneau_de_fer", 1, upgrade: 2, rune: "item.rune_de_seve"));
        string text = SaveJsonReader.Write(new WorldSave("zone.vallons", 0, 0, Array.Empty<string>(), hero));
        Assert.Contains("\"weapon\": {\"item\": \"item.epee_de_garde\", \"upgrade\": 8, \"gems\": [\"item.grenat_taille\"], \"rune\": \"item.rune_d_aube\"}", text);
        Assert.Contains("{\"item\": \"item.anneau_de_fer\", \"count\": 1, \"upgrade\": 2, \"rune\": \"item.rune_de_seve\"}", text);
        SaveLoadResult back = SaveJsonReader.Read(text);
        Assert.True(back.IsValid, back.Report.ToString());
        Assert.Equal(hero.WornInstance("weapon"), back.Save!.Character!.WornInstance("weapon"));
        Assert.Equal(hero.Inventory[0], back.Save.Character.Inventory[0]);
        Assert.Equal(text, SaveJsonReader.Write(back.Save));
        Assert.True(MiniJsonSchema.Load(Path.Combine(AppContext.BaseDirectory, "data", "schemas", "save.schema.json")).IsValid(JsonDocument.Parse(text).RootElement));
    }

    [Theory]
    [InlineData("\"upgrade\": 0", ".upgrade", ValidationCode.OutOfRange)]
    [InlineData("\"upgrade\": 11", ".upgrade", ValidationCode.OutOfRange)]
    [InlineData("\"gems\": []", ".gems", ValidationCode.OutOfRange)]
    [InlineData("\"gems\": [\"Grenat\"]", ".gems[0]", ValidationCode.InvalidValue)]
    [InlineData("\"rune\": \"rune\"", ".rune", ValidationCode.InvalidValue)]
    public void Sauvegarde_v36_refuse_une_forme_fausse(string field, string suffix, ValidationCode code)
    {
        SavedCharacter hero = Smith(0, null, 0, new ItemStack("item.epee_de_garde", 1, wear: 50));
        string text = SaveJsonReader.Write(new WorldSave("zone.vallons", 0, 0, Array.Empty<string>(), hero)).Replace("\"wear\": 50", field);
        SaveLoadResult r = SaveJsonReader.Read(text);
        Assert.False(r.IsValid);
        Assert.Contains(r.Report.Errors, e => e.Path == "$.data.character.inventory[0]" + suffix && e.Code == code);
    }

    [Fact]
    public void Sauvegarde_v33_relue_et_ecrite_en_v36_sans_champ_de_forge()
    {
        SavedCharacter hero = Smith(120, null, 4, new ItemStack("item.epee_de_garde", 1, wear: 50));
        string v36 = SaveJsonReader.Write(new WorldSave("zone.vallons", 0, 0, Array.Empty<string>(), hero));
        string v33 = v36.Replace(SaveVersion.Current, "\"schemaVersion\": 33");
        SaveLoadResult r = SaveJsonReader.Read(v33);
        Assert.True(r.IsValid, r.Report.ToString());
        Assert.Equal(v36, SaveJsonReader.Write(r.Save!));   // mise à jour : même contenu, version 36
        // Les champs de la forge sont inconnus avant la version 36 (chemin précis).
        string forged = v33.Replace("\"wear\": 50", "\"wear\": 50, \"upgrade\": 2");
        SaveLoadResult refused = SaveJsonReader.Read(forged);
        Assert.Contains(refused.Report.Errors, e => e.Path == "$.data.character.inventory[0].upgrade" && e.Code == ValidationCode.UnknownField);
    }

    [Fact]
    public void Sauvegarde_v34_avec_collections_et_sacs_relue_puis_ecrite_en_v36_sans_perte()
    {
        // Une partie de la version 34 (V3.17) : bestiaire, hauts faits, titre, un sac porté et une pièce dedans ; aucune forge poussée.
        var collections = new SavedCollections(new[] { new KeyValuePair<string, long>("species.loup", 42) }, new[] { "exploit.premiers_pas" },
            new[] { "book.contes_de_la_veillee" }, new[] { "trophy.croc_gris" }, null);
        SavedCharacter hero = Smith(300, null, 2, new ItemStack("item.epee_de_garde", 1, wear: 50)).WithCollections(collections)
            .WithBags(new[] { "item.besace_de_toile" });
        string v36 = SaveJsonReader.Write(new WorldSave("zone.vallons", 0, 0, Array.Empty<string>(), hero));
        Assert.Contains("\"collections\"", v36, StringComparison.Ordinal);
        Assert.Contains("\"bags\": [\"item.besace_de_toile\"]", v36, StringComparison.Ordinal);
        string v34 = v36.Replace(SaveVersion.Current, "\"schemaVersion\": 34");
        SaveLoadResult r = SaveJsonReader.Read(v34);
        Assert.True(r.IsValid, r.Report.ToString());
        Assert.Equal(v36, SaveJsonReader.Write(r.Save!));   // réécrite en 36 octet pour octet : collections et sacs gardés
        Assert.Equal(42L, r.Save!.Character!.Collections.WinsOf("species.loup"));
        Assert.Equal(new[] { "item.besace_de_toile" }, r.Save.Character.Bags);
        // Une v34 ne connaît pas encore la forge poussée (chemin précis) ; une v33 ne connaît ni les collections, ni la forge.
        SaveLoadResult forged = SaveJsonReader.Read(v34.Replace("\"wear\": 50", "\"wear\": 50, \"rune\": \"item.rune_d_aube\""));
        Assert.Contains(forged.Report.Errors, e => e.Path == "$.data.character.inventory[0].rune" && e.Code == ValidationCode.UnknownField);
        SaveLoadResult old = SaveJsonReader.Read(v36.Replace(SaveVersion.Current, "\"schemaVersion\": 33"));
        Assert.Contains(old.Report.Errors, e => e.Path == "$.data.character.collections" && e.Code == ValidationCode.UnknownField);
    }

    [Fact]
    public void Sauvegarde_v35_avec_exploration_relue_puis_ecrite_en_v36_sans_perte()
    {
        // Une partie de la version 35 (V3.19) : découvertes faites, une chasse en cours, collections et un sac porté ; aucune forge poussée.
        var collections = new SavedCollections(new[] { new KeyValuePair<string, long>("species.loup", 7) }, new[] { "exploit.premiers_pas" },
            Array.Empty<string>(), Array.Empty<string>(), null);
        var exploration = new SavedExploration(new[] { "stone.pierre_des_vergers", "treasure.coffre_de_la_lavandiere" },
            new[] { new KeyValuePair<string, int>("harde_des_bergers", 2) });
        SavedCharacter hero = Smith(500, null, 3, new ItemStack("item.epee_de_garde", 1, wear: 50)).WithCollections(collections)
            .WithBags(new[] { "item.besace_de_toile" }).WithExploration(exploration);
        string v36 = SaveJsonReader.Write(new WorldSave("zone.vallons", 0, 0, Array.Empty<string>(), hero));
        Assert.Contains("\"exploration\": {\"done\": [\"stone.pierre_des_vergers\", \"treasure.coffre_de_la_lavandiere\"], \"hunts\": {\"harde_des_bergers\": 2}}", v36,
            StringComparison.Ordinal);
        string v35 = v36.Replace(SaveVersion.Current, "\"schemaVersion\": 35");
        SaveLoadResult r = SaveJsonReader.Read(v35);
        Assert.True(r.IsValid, r.Report.ToString());
        Assert.True(r.Save!.Migrated);
        Assert.Equal(v36, SaveJsonReader.Write(r.Save));   // réécrite en 36 octet pour octet : exploration, collections et sacs gardés
        Assert.Equal(exploration.Done, r.Save.Character!.Exploration.Done);
        Assert.Equal(2, r.Save.Character.Exploration.StageOf("harde_des_bergers"));
        Assert.Equal((7L, "item.besace_de_toile"), (r.Save.Character.Collections.WinsOf("species.loup"), r.Save.Character.Bags.Single()));
        // Une v35 ne connaît pas encore la forge poussée : chacun de ses trois champs est refusé au chemin précis, sur le sac comme sur l'équipement.
        foreach ((string field, string name) in new[] { ("\"upgrade\": 3", "upgrade"), ("\"gems\": [\"item.grenat_taille\"]", "gems"), ("\"rune\": \"item.rune_d_aube\"", "rune") })
        {
            SaveLoadResult early = SaveJsonReader.Read(v35.Replace("\"wear\": 50", "\"wear\": 50, " + field));
            Assert.False(early.IsValid);
            Assert.Contains(early.Report.Errors, e => e.Path == "$.data.character.inventory[0]." + name && e.Code == ValidationCode.UnknownField);
        }
        SavedCharacter forged = hero.WithItems(hero.Inventory, hero.Equipment.ToDictionary(e => e.Key, e => e.Key == "weapon" ? Sword(2) : hero.WornInstance(e.Key)!));
        string worn = SaveJsonReader.Write(new WorldSave("zone.vallons", 0, 0, Array.Empty<string>(), forged)).Replace(SaveVersion.Current, "\"schemaVersion\": 35");
        Assert.Contains(SaveJsonReader.Read(worn).Report.Errors, e => e.Path == "$.data.character.equipment.weapon.upgrade" && e.Code == ValidationCode.UnknownField);
        // La v36 garde le tout : une pièce travaillée avec l'exploration.
        SaveLoadResult both = SaveJsonReader.Read(SaveJsonReader.Write(new WorldSave("zone.vallons", 0, 0, Array.Empty<string>(), forged)));
        Assert.True(both.IsValid, both.Report.ToString());
        Assert.Equal((2, 2), (both.Save!.Character!.WornInstance("weapon")!.Upgrade, both.Save.Character.Exploration.StageOf("harde_des_bergers")));
    }

    [Fact]
    public void Pieces_travaillees_dans_les_places_d_un_sac_porte()
    {
        // Le sac plein jusqu'aux places du sac porté : la pièce sertie y reste une instance unique, se retire intacte et la pierre revient.
        SavedCharacter hero = Smith(1_000, null, 0, Enumerable.Range(0, Items.InventorySize).Select(i => new ItemStack("item.jaspe_brut", 20))
            .Append(Sword(4, new[] { "item.grenat_taille" })).ToArray()).WithBags(new[] { "item.besace_de_toile" });
        WorldSession w = Play(AtForge.Value, hero);
        int place = w.Inventory.Stacks.ToList().FindIndex(x => x.Item == "item.epee_de_garde");
        Assert.True(place >= Items.InventorySize);   // dans une place du sac
        Assert.True(w.Inventory.Stacks[place].IsUnique);
        Assert.Equal(ForgeRefusal.None, w.Unsocket(null, place, 0, true, out _));
        Assert.Equal(1, w.Inventory.Count("item.grenat_taille"));
        Assert.Contains(w.Inventory.Stacks, x => x.Item == "item.epee_de_garde" && x.Upgrade == 4 && x.Gems.Count == 0);
        // Le sac ne s'ôte pas tant que ses places sont prises (règle des sacs inchangée).
        Assert.Equal(InventoryRefusal.BagNotEmpty, w.Inventory.UnequipBag(0));
    }

    // --- Améliorer --------------------------------------------------------------------------------------------------------------------

    private static ItemStack[] Materials(int ore = 20, int ferrures = 5) =>
        new[] { new ItemStack("item.minerai_de_fer", ore), new ItemStack("item.ferrure", ferrures) };

    [Fact]
    public void Ameliorer_a_la_forge_prend_l_or_et_les_materiaux_et_monte_d_un_niveau()
    {
        WorldSession w = Play(AtForge.Value, Smith(1_000, Sword(), 0, Materials()));
        Assert.Equal(ForgeRefusal.None, w.CanForgeHere());
        UpgradePlan plan = w.PlanUpgrade("weapon", -1)!;
        Assert.Equal((0, 1, 100, 52), (plan.From, plan.To, plan.ChancePercent, (int)plan.Money));
        Assert.Equal(ForgeRefusal.None, w.Upgrade("weapon", -1, null, false, out ForgeLogEntry? done));
        Assert.True(done!.Success);
        Assert.Equal(1, w.Inventory.WornInstanceAt("weapon")!.Upgrade);
        Assert.Equal(1_000 - 52, w.Money);
        Assert.Equal(18, w.Inventory.Count("item.minerai_de_fer"));
        Assert.Equal(1, w.Save().Character!.Crafts);   // le compteur des tirages avance
        Assert.Equal(done.Key, WorldSession.UpgradeKey("bastion", "item.epee_de_garde", 0, 0, 0));
        Assert.Single(w.ForgeLog);
        // Le travail entre dans la sauvegarde.
        Assert.Equal(1, w.Save().Character!.WornInstance("weapon")!.Upgrade);
    }

    [Fact]
    public void Refus_atomiques_de_l_amelioration()
    {
        WorldSession far = Play(Elsewhere.Value, Smith(1_000, Sword(), 0, Materials()));
        Assert.Equal(ForgeRefusal.NotHere, far.Upgrade("weapon", -1, null, true, out _));
        WorldSession poor = Play(AtForge.Value, Smith(10, Sword(), 0, Materials()));
        Assert.Equal(ForgeRefusal.NotEnoughMoney, poor.Upgrade("weapon", -1, null, true, out _));
        WorldSession bare = Play(AtForge.Value, Smith(1_000, Sword()));
        Assert.Equal(ForgeRefusal.MissingMaterials, bare.Upgrade("weapon", -1, null, true, out _));
        WorldSession top = Play(AtForge.Value, Smith(1_000_000, Sword(10), 0, Materials()));
        Assert.Equal(ForgeRefusal.MaxLevel, top.Upgrade("weapon", -1, null, true, out _));
        Assert.Equal(ForgeRefusal.NotForgeable, top.Upgrade("shard", -1, null, true, out _));
        Assert.Equal(ForgeRefusal.NothingThere, top.Upgrade(null, 7, null, true, out _));
        Assert.Equal(ForgeRefusal.BadAid, bare.Upgrade("weapon", -1, new Dictionary<string, int> { ["item.minerai_de_fer"] = 1 }, true, out _));
        foreach (WorldSession w in new[] { far, poor, bare, top })
        {
            Assert.Empty(w.ForgeLog);
            Assert.Equal(0, w.Save().Character!.Crafts);
        }
        Assert.Equal(1_000_000, top.Money);
    }

    [Fact]
    public void V3211_l_eclat_d_erance_est_une_quatrieme_aide_plus_forte_que_la_braise()
    {
        // Valeur provisoire (décision de Damien du 12 décembre 2026) : +35 % chacun, deux au plus ; la chance reste bornée à 100 %.
        Assert.True(Items.Forge.TryGetAid("item.eclat_d_erance", out UpgradeAid erance));
        Assert.True(Items.Forge.TryGetAid("item.braise_du_seuil", out UpgradeAid braise));
        Assert.Equal((35, 2), (erance.ChancePercent, erance.Max));
        Assert.True(erance.ChancePercent > braise.ChancePercent);
        Assert.Equal(4, Items.Forge.Aids.Count);
        Assert.Equal(ForgePages.AidRows, Items.Forge.Aids.Count);
        Assert.Equal("item.eclat_d_erance", Items.Forge.Aids[^1].Item);
        // Le plan : +9 (35 %) monte à 70 % avec un éclat, à 100 % (borné, 105 sinon) avec deux ; +10 (30 %) à 65 % avec un.
        WorldSession w = Play(AtForge.Value, Smith(100_000, Sword(8), 0, HighMaterials().Concat(new[] { new ItemStack("item.eclat_d_erance", 3) }).ToArray()));
        Assert.Equal(35, w.PlanUpgrade("weapon", -1)!.ChancePercent);
        Assert.Equal(70, w.PlanUpgrade("weapon", -1, new Dictionary<string, int> { ["item.eclat_d_erance"] = 1 })!.ChancePercent);
        Assert.Equal(100, w.PlanUpgrade("weapon", -1, new Dictionary<string, int> { ["item.eclat_d_erance"] = 2 })!.ChancePercent);
        // Au-delà de deux exemplaires : refusé, sans rien prendre.
        Assert.Equal(ForgeRefusal.BadAid, w.Upgrade("weapon", -1, new Dictionary<string, int> { ["item.eclat_d_erance"] = 3 }, true, out _));
        Assert.Equal(3, w.Inventory.Count("item.eclat_d_erance"));
        // Deux éclats d'Érance rendent le palier +9 sûr (la pièce part de +8) : réussite certaine, les deux éclats sont pris, la pièce passe à +9.
        var two = new Dictionary<string, int> { ["item.eclat_d_erance"] = 2 };
        Assert.Equal(ForgeRefusal.None, w.Upgrade("weapon", -1, two, false, out ForgeLogEntry? done));
        Assert.True(done!.Success);
        Assert.Equal(9, w.Inventory.WornInstanceAt("weapon")!.Upgrade);
        Assert.Equal(1, w.Inventory.Count("item.eclat_d_erance"));
        // Sans éclat dans le sac : manque, et rien ne change.
        WorldSession poor = Play(AtForge.Value, Smith(100_000, Sword(8), 0, HighMaterials()));
        Assert.Equal(ForgeRefusal.MissingMaterials, poor.Upgrade("weapon", -1, two, true, out _));
        Assert.Equal(8, poor.Inventory.WornInstanceAt("weapon")!.Upgrade);
    }

    [Fact]
    public void V3211_l_aide_en_plus_fait_partie_de_l_etat_confirme()
    {
        WorldSession w = Play(AtForge.Value, Smith(100_000, Sword(8), 0, HighMaterials().Concat(new[] { new ItemStack("item.eclat_d_erance", 3) }).ToArray()));
        ItemStack worn = w.Inventory.WornInstanceAt("weapon")!;
        var one = new Dictionary<string, int> { ["item.eclat_d_erance"] = 1 };
        var two = new Dictionary<string, int> { ["item.eclat_d_erance"] = 2 };
        UpgradePlan plan = w.PlanUpgrade("weapon", -1)!;
        UpgradePlan p1 = w.PlanUpgrade("weapon", -1, one)!, p2 = w.PlanUpgrade("weapon", -1, two)!;
        Assert.False(ForgeConfirmation.Upgrade(worn, plan, null).Same(ForgeConfirmation.Upgrade(worn, p1, one)));
        Assert.False(ForgeConfirmation.Upgrade(worn, p1, one).Same(ForgeConfirmation.Upgrade(worn, p2, two)));
        Assert.True(ForgeConfirmation.Upgrade(worn, p1, one).Same(ForgeConfirmation.Upgrade(worn, p1, new Dictionary<string, int> { ["item.eclat_d_erance"] = 1 })));
        // Même chance affichée, autre aide : l'état confirmé change quand même (une aide remplacée par une autre).
        var flux = new Dictionary<string, int> { ["item.flux_de_forge"] = 1 };
        Assert.False(ForgeConfirmation.Upgrade(worn, p1, one).Same(ForgeConfirmation.Upgrade(worn, p1, flux)));
        // La page : aucune des quatre aides n'est tronquée, l'écran Unity ne garde aucun nombre de lignes à part.
        Assert.Equal(4, ForgePages.AidRows);
        string screen = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "AdventureBook.Upgrades.cs"));
        Assert.Contains("AidRows = ForgePages.AidRows", screen, StringComparison.Ordinal);
    }

    /// <summary>Le tirage de la clé (déterminisme : le même que celui de la forge).</summary>
    private static int Roll(string item, int from, long crafts) =>
        (int)new Pcg32(Loot.Fnv1a(WorldSession.UpgradeKey("bastion", item, from, 0, crafts)), Loot.Fnv1a("upgrade:" + item)).NextBounded(100);

    private static ItemStack[] HighMaterials() => new[]
    {
        new ItemStack("item.acier_d_aube", 10), new ItemStack("item.eclat_de_seuil", 20), new ItemStack("item.braise_du_seuil", 10),
        new ItemStack("item.griffe_d_ours", 10), new ItemStack("item.flux_de_forge", 20),
    };

    [Fact]
    public void Au_dela_de_plus_7_un_echec_fait_perdre_un_niveau_seulement_si_le_joueur_l_accepte()
    {
        // Un compteur qui fait rater le palier +9 (35 %) : la clé est connue, le tirage se prévoit (déterminisme).
        long crafts = Enumerable.Range(0, 200).First(c => Roll("item.epee_de_garde", 8, c) >= 35);
        WorldSession w = Play(AtForge.Value, Smith(100_000, Sword(8), crafts, HighMaterials()));
        UpgradePlan plan = w.PlanUpgrade("weapon", -1)!;
        Assert.True(plan.Risky);
        Assert.Equal((8, 9, 35, 7), (plan.From, plan.To, plan.ChancePercent, plan.OnFailure));
        // Sans l'accord du joueur : rien ne change (jamais de perte sans avertissement).
        Assert.Equal(ForgeRefusal.RiskNotAccepted, w.Upgrade("weapon", -1, null, false, out _));
        Assert.Equal((8, 100_000L, 10), (w.Inventory.WornInstanceAt("weapon")!.Upgrade, w.Money, w.Inventory.Count("item.acier_d_aube")));
        Assert.Equal(ForgeRefusal.None, w.Upgrade("weapon", -1, null, true, out ForgeLogEntry? done));
        Assert.False(done!.Success);
        Assert.Equal(Roll("item.epee_de_garde", 8, crafts), done.Roll);
        Assert.Equal(7, w.Inventory.WornInstanceAt("weapon")!.Upgrade);   // un niveau perdu, rien de cassé
        Assert.Equal(10 - 2 + 1, w.Inventory.Count("item.acier_d_aube"));   // la moitié des matériaux revient (vers le bas)
        Assert.Equal(20 - 2 + 1, w.Inventory.Count("item.eclat_de_seuil"));
        Assert.Equal(100_000 - Items.Forge.UpgradeMoney(9, 4), w.Money);
    }

    [Fact]
    public void Sous_plus_8_un_echec_ne_fait_rien_perdre_et_les_aides_montent_la_chance_jusqu_a_100()
    {
        long crafts = Enumerable.Range(0, 200).First(c => Roll("item.epee_de_garde", 6, c) >= 60);
        WorldSession w = Play(AtForge.Value, Smith(100_000, Sword(6), crafts, HighMaterials().Concat(new[] { new ItemStack("item.peau_de_salamandre", 10) }).Concat(Materials()).ToArray()));
        Assert.False(w.PlanUpgrade("weapon", -1)!.Risky);
        Assert.Equal(ForgeRefusal.None, w.Upgrade("weapon", -1, null, false, out ForgeLogEntry? failed));
        Assert.False(failed!.Success);
        Assert.Equal(6, w.Inventory.WornInstanceAt("weapon")!.Upgrade);
        // Avec deux braises (+50) et trois éclats (+30), le palier +7 (60 %) est sûr.
        var aids = new Dictionary<string, int> { ["item.braise_du_seuil"] = 2, ["item.eclat_de_seuil"] = 3 };
        Assert.Equal(100, w.PlanUpgrade("weapon", -1, aids)!.ChancePercent);
        Assert.Equal(ForgeRefusal.None, w.Upgrade("weapon", -1, aids, false, out ForgeLogEntry? sure));
        Assert.True(sure!.Success);
        Assert.Equal(7, w.Inventory.WornInstanceAt("weapon")!.Upgrade);
        Assert.Equal(8, w.Inventory.Count("item.braise_du_seuil"));
        // Au-delà du maximum d'une aide : refusé.
        Assert.Equal(ForgeRefusal.BadAid, w.Upgrade("weapon", -1, new Dictionary<string, int> { ["item.flux_de_forge"] = 5 }, true, out _));
    }

    [Fact]
    public void Meme_partie_meme_tirage()
    {
        long crafts = 17;
        ForgeLogEntry Once()
        {
            WorldSession w = Play(AtForge.Value, Smith(100_000, Sword(9), crafts, HighMaterials()));
            Assert.Equal(ForgeRefusal.None, w.Upgrade("weapon", -1, null, true, out ForgeLogEntry? e));
            return e!;
        }
        ForgeLogEntry a = Once(), b = Once();
        Assert.Equal((a.Key, a.Roll, a.To), (b.Key, b.Roll, b.To));
        Assert.Equal(Roll("item.epee_de_garde", 9, crafts), a.Roll);
    }

    [Fact]
    public void Une_piece_du_sac_s_ameliore_aussi_et_reste_la_meme_piece()
    {
        WorldSession w = Play(AtForge.Value, Smith(1_000, null, 0, new[] { new ItemStack("item.minerai_de_fer", 2), new ItemStack("item.anneau_de_fer", 1) }));
        int place = w.Inventory.Stacks.ToList().FindIndex(s => s.Item == "item.anneau_de_fer");
        Assert.Equal(ForgeRefusal.None, w.Upgrade(null, place, null, false, out _));
        // Le minerai pris entièrement libère sa place : l'anneau, devenu +1, est toujours dans le sac.
        Assert.Single(w.Inventory.Stacks, s => s.Item == "item.anneau_de_fer" && s.Upgrade == 1);
        Assert.Equal(0, w.Inventory.Count("item.minerai_de_fer"));
    }

    // --- Sertir, retirer --------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Sertir_puis_retirer_intacte_contre_de_l_or_ou_briser()
    {
        WorldSession w = Play(AtForge.Value, Smith(1_000, Sword(quality: ItemQuality.Masterwork), 0,
            new ItemStack("item.grenat_taille", 2), new ItemStack("item.ambre_taille", 1)));
        Assert.Equal(ForgeRefusal.GemDoesNotFit, w.Socket("weapon", -1, "item.ambre_taille", out _));
        Assert.Equal(ForgeRefusal.None, w.Socket("weapon", -1, "item.grenat_taille", out long paid));
        Assert.Equal(50, paid);
        Assert.Equal(ForgeRefusal.None, w.Socket("weapon", -1, "item.grenat_taille", out _));
        Assert.Equal(ForgeRefusal.NoSocket, w.Socket("weapon", -1, "item.grenat_taille", out _));   // chef-d'œuvre rare : deux emplacements
        Assert.Equal(new[] { "item.grenat_taille", "item.grenat_taille" }, w.Inventory.WornInstanceAt("weapon")!.Gems);
        Assert.Equal(0, w.Inventory.Count("item.grenat_taille"));
        Assert.Equal(ForgeRefusal.None, w.Unsocket("weapon", -1, 0, true, out paid));
        Assert.Equal(180, paid);
        Assert.Equal(1, w.Inventory.Count("item.grenat_taille"));
        Assert.Equal(ForgeRefusal.None, w.Unsocket("weapon", -1, 0, false, out paid));   // brisée : gratuit, perdue
        Assert.Equal(0, paid);
        Assert.Empty(w.Inventory.WornInstanceAt("weapon")!.Gems);
        Assert.Equal(1, w.Inventory.Count("item.grenat_taille"));
        Assert.Equal(1_000 - 100 - 180, w.Money);
        Assert.Equal(ForgeRefusal.NothingThere, w.Unsocket("weapon", -1, 0, true, out _));
    }

    [Fact]
    public void Retirer_intacte_avec_le_sac_plein_refuse_sans_rien_changer()
    {
        // Le sac plein (24 places) de pierres brutes d'un autre objet : la pierre retirée ne trouve pas de place.
        ItemStack[] bag = Enumerable.Range(0, Items.InventorySize).Select(i => new ItemStack(i % 2 == 0 ? "item.jaspe_brut" : "item.ambre_brut", 20)).ToArray();
        WorldSession w = Play(AtForge.Value, Smith(1_000, Sword(0, new[] { "item.grenat_taille" }), 0, bag));
        Assert.Equal(ForgeRefusal.BagFull, w.Unsocket("weapon", -1, 0, true, out _));
        Assert.Equal(new[] { "item.grenat_taille" }, w.Inventory.WornInstanceAt("weapon")!.Gems);
        Assert.Equal(1_000, w.Money);
    }

    // --- Graver, effacer ; effets au combat ----------------------------------------------------------------------------------------------

    [Fact]
    public void Graver_chez_Ysarn_remplacer_demande_l_accord_effacer_la_perd()
    {
        WorldSession forge = Play(AtForge.Value, Smith(1_000, Sword(), 0, new ItemStack("item.rune_d_aube", 1)));
        Assert.Equal(ForgeRefusal.NotHere, forge.Engrave("weapon", -1, "item.rune_d_aube", false, out _));
        WorldSession w = Play(AtYsarn.Value, Smith(1_000, Sword(), 0, new ItemStack("item.rune_d_aube", 1), new ItemStack("item.rune_du_rempart", 1)));
        Assert.Equal(ForgeRefusal.None, w.CanEngraveHere());
        Assert.Equal(ForgeRefusal.NoRuneSlot, w.Engrave("shard", -1, "item.rune_d_aube", false, out _));
        Assert.Equal(ForgeRefusal.None, w.Engrave("weapon", -1, "item.rune_d_aube", false, out long paid));
        Assert.Equal((250L, 750L), (paid, w.Money));
        Assert.Equal(ForgeRefusal.ReplaceNotAccepted, w.Engrave("weapon", -1, "item.rune_du_rempart", false, out _));
        Assert.Equal(1, w.Inventory.Count("item.rune_du_rempart"));
        Assert.Equal(ForgeRefusal.None, w.Engrave("weapon", -1, "item.rune_du_rempart", true, out _));
        Assert.Equal("item.rune_du_rempart", w.Inventory.WornInstanceAt("weapon")!.Rune);
        Assert.Equal(ForgeRefusal.None, w.Erase("weapon", -1));
        Assert.Null(w.Inventory.WornInstanceAt("weapon")!.Rune);
        Assert.Equal(ForgeRefusal.NoRuneThere, w.Erase("weapon", -1));
    }

    [Fact]
    public void Runes_actives_une_fois_chacune_trois_au_plus_et_accords()
    {
        SavedCharacter hero = Smith(0, Sword(rune: "item.rune_d_aube"));
        var worn = hero.Equipment.ToDictionary(e => e.Key, e => hero.WornInstance(e.Key)!);
        worn["shield"] = worn["shield"].WithRune("item.rune_du_rempart");
        worn["ring_1"] = new ItemStack("item.anneau_de_fer", 1, rune: "item.rune_d_aube");   // la même rune : une fois
        worn["ring_2"] = new ItemStack("item.anneau_de_fer", 1, rune: "item.rune_de_seve");
        worn["neck"] = new ItemStack("item.amulette_de_l_aube", 1, rune: "item.rune_du_souffle");   // la quatrième rune : sans effet
        hero = hero.WithItems(Array.Empty<ItemStack>(), worn);
        var inventory = Inventory.From(hero, Items, 30);
        // Dans l'ordre des places : arme, bouclier, cou, puis les anneaux (la rune d'aube déjà active ; la sève, quatrième, reste sans effet).
        Assert.Equal(new[] { "item.rune_d_aube", "item.rune_du_rempart", "item.rune_du_souffle" }, inventory.ActiveRunes());
        IReadOnlyList<EquipmentEffect> effects = inventory.Effects();
        Assert.Contains(effects, e => e.Source == "item.rune_d_aube");
        Assert.Contains(effects, e => e.Source == "set.accord_de_l_aube_et_du_rempart");
        Assert.DoesNotContain(effects, e => e.Source == "item.rune_de_seve");
        Assert.DoesNotContain(effects, e => e.Source == "set.accord_de_seve_et_de_souffle");
        Assert.Equal(effects.Count, effects.Select(e => e.Source).Distinct().Count());
        // Une pièce usée à zéro : sa rune ne compte plus.
        worn["weapon"] = worn["weapon"].WithWear(0);
        Assert.DoesNotContain("item.rune_d_aube", Inventory.From(hero.WithItems(Array.Empty<ItemStack>(), worn), Items, 30).ActiveRunes().Take(1));
    }

    [Fact]
    public void Un_personnage_grave_entre_en_combat_effets_admis_par_le_moteur()
    {
        SavedCharacter hero = Smith(0, Sword(10, new[] { "item.grenat_taille" }, "item.rune_de_braise", ItemQuality.Masterwork));
        var worn = hero.Equipment.ToDictionary(e => e.Key, e => hero.WornInstance(e.Key)!);
        worn["shield"] = worn["shield"].WithRune("item.rune_d_echo").WithUpgrade(10);
        worn["ring_1"] = new ItemStack("item.anneau_de_fer", 1, rune: "item.rune_du_marteau", upgrade: 10);
        hero = hero.WithItems(Array.Empty<ItemStack>(), worn);
        WorldSession w = Play(AtForge.Value, hero);   // le moteur valide les effets à l'entrée (CombatSetup)
        Assert.Contains(w.Inventory.Effects(), e => e.Source == "set.accord_d_echo_et_de_braise");
        Assert.Equal(22 + 4 + 10 + 5, Items.BonusOf(w.Inventory.WornInstanceAt("weapon")!).PhysicalPower);
    }

    [Fact]
    public void Fiche_d_objet_dit_l_amelioration_les_pierres_les_emplacements_libres_et_la_rune()
    {
        SavedCharacter hero = Smith(0, Sword(3, new[] { "item.grenat_taille" }, "item.rune_d_aube", ItemQuality.Masterwork));
        var inventory = Inventory.From(hero, Items, 10);
        ItemComparison sheet = ItemComparison.For(inventory, inventory.WornInstanceAt("weapon")!, "weapon")!;
        var lines = sheet.Details.Select(d => d.Text).ToList();
        Assert.Contains("Amélioré +3 : +3 puissance physique", lines);
        Assert.Contains(lines, l => l.StartsWith("Serti : Grenat taillé (+5 ", StringComparison.Ordinal));
        Assert.Contains("1 emplacement libre (forge de Maëlle)", lines);
        Assert.Contains(sheet.Details, d => d.Text.StartsWith("Rune d'aube : Gravée", StringComparison.Ordinal) && d.Active);
    }

    // --- Écran de la forge : listes feuilletées (revue Codex de la PR #367) ----------------------------------------------------------

    [Fact]
    public void Pages_des_listes_de_l_ecran_de_forge()
    {
        Assert.Equal((1, 1, 3, 3), (ForgePages.Count(0, 3), ForgePages.Count(3, 3), ForgePages.Count(7, 3), ForgePages.Count(9, 3)));
        Assert.Equal((0, 3, 6, 0), (ForgePages.Clamp(2, 7, 3), ForgePages.Clamp(5, 7, 3), ForgePages.Clamp(6, 7, 3), ForgePages.Clamp(7, 7, 3)));
        Assert.Equal((3, 6, 0, 6), (ForgePages.Turn(0, 7, 3, 1), ForgePages.Turn(3, 7, 3, 1), ForgePages.Turn(6, 7, 3, 1), ForgePages.Turn(0, 7, 3, -1)));
        Assert.Equal(("1 / 3", "3 / 3", "1 / 1"), (ForgePages.Label(0, 7, 3), ForgePages.Label(6, 7, 3), ForgePages.Label(0, 0, 4)));
        Assert.Equal((6, -1, -1), (ForgePages.Index(6, 7, 3, 0), ForgePages.Index(6, 7, 3, 1), ForgePages.Index(0, 7, 3, 3)));
        Assert.Throws<ArgumentOutOfRangeException>(() => ForgePages.Count(1, 0));
    }

    /// <summary>Indices atteints en feuilletant une liste de <paramref name="count"/> entrées page par page, de la première à la dernière.</summary>
    private static SortedSet<int> Reached(int count, int rows)
    {
        var seen = new SortedSet<int>();
        int offset = 0;
        for (int page = 0; page < ForgePages.Count(count, rows); page++)
        {
            for (int row = 0; row < rows; row++)
                if (ForgePages.Index(offset, count, rows, row) is int i && i >= 0) seen.Add(i);
            offset = ForgePages.Turn(offset, count, rows, 1);
        }
        return seen;
    }

    [Fact]
    public void Tout_le_contenu_livre_est_accessible_dans_l_ecran_de_forge()
    {
        // Runes du sac : les sept runes livrées, sur trois pages de trois lignes.
        Assert.Equal(Enumerable.Range(0, Items.Forge.Runes.Count), Reached(Items.Forge.Runes.Count, ForgePages.RuneRows));
        Assert.True(Items.Forge.Runes.Count > ForgePages.RuneRows);   // la pagination sert vraiment
        // Pierres du sac : les sortes qui vont à une même pièce (au plus dix, sur une bague), page par page.
        int gemKinds = Items.Places.Select(p => p.Accepts).Distinct().Max(kind => Items.Forge.Gems.Count(g => g.FitsKind(kind)));
        Assert.True(gemKinds > ForgePages.GemRows);
        Assert.Equal(Enumerable.Range(0, gemKinds), Reached(gemKinds, ForgePages.GemRows));
        // Pièces : tout le sac, sacs portés compris, et les places portées.
        int pieces = Items.InventorySize + Items.BagSlots * Items.Items.Max(i => i.Bag) + Items.Places.Count;
        Assert.Equal(Enumerable.Range(0, pieces), Reached(pieces, ForgePages.PieceRows));
        // Emplacements et aides tiennent sur leurs lignes (sans pagination).
        Assert.True(Items.Forge.MaxSockets <= ForgePages.SocketRows);
        Assert.True(Items.Forge.Aids.Count <= ForgePages.AidRows);
        // L'écran Unity feuillette bien les pierres et les runes par cette règle (et ne garde aucun nombre de lignes à part).
        string screen = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "AdventureBook.Upgrades.cs"));
        Assert.Contains("ForgePages.Index(_fpGemOffset, _fpGemLines.Count, GemRows, r)", screen, StringComparison.Ordinal);
        Assert.Contains("ForgePages.Index(_fpRuneOffset, _fpRuneLines.Count, RuneRows, r)", screen, StringComparison.Ordinal);
        Assert.Contains("ForgePages.Index(_fpGemOffset, _fpGemLines.Count, GemRows, row)", screen, StringComparison.Ordinal);
        Assert.Contains("ForgePages.Index(_fpRuneOffset, _fpRuneLines.Count, RuneRows, row)", screen, StringComparison.Ordinal);
        Assert.Contains("GemRows = ForgePages.GemRows, RuneRows = ForgePages.RuneRows, SocketRows = ForgePages.SocketRows", screen, StringComparison.Ordinal);
    }

    // --- Écran de la forge : la pièce choisie suit l'instance travaillée (revue Codex de la PR #367) --------------------------------------

    /// <summary>Deux épées de garde égales en valeur, mais deux instances (deux exemplaires).</summary>
    private static (ItemStack A, ItemStack B) TwoSwords(Func<ItemStack> make)
    {
        (ItemStack a, ItemStack b) = (make(), make());
        Assert.Equal(a, b);
        Assert.False(ReferenceEquals(a, b));
        return (a, b);
    }

    /// <summary>
    /// Ce que fait l'écran après une opération (AdventureSession.Reselect) : l'instance travaillée, retrouvée par son identité parmi les
    /// pièces de la forge (portées, puis le sac). Rend sa place dans le sac (−1 si portée ou perdue).
    /// </summary>
    private static int ScreenKeeps(WorldSession w)
    {
        var pieces = w.Inventory.Places().Select(p => w.Inventory.WornInstanceAt(p)).OfType<ItemStack>().Concat(w.Inventory.Stacks).ToList();
        int i = ForgeSelection.Find(pieces, w.LastWorked);
        Assert.True(i >= 0, "l'instance travaillée est toujours là");
        Assert.Equal(w.Inventory.Locate(w.LastWorked).Place, i - (pieces.Count - w.Inventory.Stacks.Count));
        return w.Inventory.Locate(w.LastWorked).Place;
    }

    [Fact]
    public void Regle_pure_de_la_piece_choisie_par_identite_jamais_un_autre_exemplaire()
    {
        (ItemStack a, ItemStack b) = TwoSwords(() => Sword());
        var pieces = new[] { new ItemStack("item.minerai_de_fer", 2), a, b };
        Assert.Equal((1, 2), (ForgeSelection.Find(pieces, a), ForgeSelection.Find(pieces, b)));
        Assert.Equal(-1, ForgeSelection.Find(pieces, Sword()));   // un exemplaire égal en valeur, mais pas celui-ci
        Assert.Equal(-1, ForgeSelection.Find(pieces, null));
        Assert.Equal(-1, ForgeSelection.Find(Array.Empty<ItemStack>(), a));
        Assert.Throws<ArgumentNullException>(() => ForgeSelection.Find(null!, a));
        // Place d'une instance dans l'inventaire, par identité aussi.
        WorldSession w = Play(AtForge.Value, Smith(0, null, 0, pieces));
        Assert.Equal(((string?)null, 1), w.Inventory.Locate(w.Inventory.Stacks[1]));
        Assert.Equal(((string?)null, 2), w.Inventory.Locate(w.Inventory.Stacks[2]));
        Assert.Equal(("weapon", -1), w.Inventory.Locate(w.Inventory.WornInstanceAt("weapon")));
        Assert.Equal(((string?)null, -1), w.Inventory.Locate(Sword()));
        Assert.Equal(((string?)null, -1), w.Inventory.Locate(null));
        Assert.Null(w.LastWorked);
    }

    [Fact]
    public void Ameliorer_un_exemplaire_quand_le_minerai_s_epuise_garde_la_piece_travaillee()
    {
        // Le cas de la revue : [minerai ×2, épée A, épée B] ; améliorer A prend tout le minerai, A passe à la place 0 et B à la place 1 (l'ancienne
        // place de A). L'écran reste sur A : le clic suivant n'améliore jamais B.
        (ItemStack a, ItemStack b) = TwoSwords(() => Sword());
        WorldSession w = Play(AtForge.Value, Smith(1_000, null, 0, new ItemStack("item.minerai_de_fer", 2), a, b));
        ItemStack bInBag = w.Inventory.Stacks[2];
        Assert.Equal(ForgeRefusal.None, w.Upgrade(null, 1, null, false, out _));
        Assert.Equal(0, w.Inventory.Count("item.minerai_de_fer"));
        Assert.Equal(0, ScreenKeeps(w));
        Assert.Equal(1, w.LastWorked!.Upgrade);
        Assert.Same(w.Inventory.Stacks[0], w.LastWorked);
        Assert.Same(bInBag, w.Inventory.Stacks[1]);
        Assert.Equal(0, w.Inventory.Stacks[1].Upgrade);
        // Un refus (plus de minerai) ne touche à rien : l'instance choisie reste la même.
        ItemStack kept = w.LastWorked;
        Assert.Equal(ForgeRefusal.MissingMaterials, w.Upgrade(null, 0, null, false, out _));
        Assert.Same(kept, w.LastWorked);
        Assert.Same(kept, w.Inventory.Stacks[0]);
    }

    [Fact]
    public void Sertir_graver_retirer_effacer_un_exemplaire_garde_la_piece_travaillee()
    {
        // Sertir : la dernière pierre prise libère sa place, avant la pièce.
        (ItemStack a, ItemStack b) = TwoSwords(() => Sword(quality: ItemQuality.Masterwork));
        WorldSession w = Play(AtForge.Value, Smith(1_000, null, 0, new ItemStack("item.grenat_taille", 1), a, b));
        Assert.Equal(ForgeRefusal.None, w.Socket(null, 1, "item.grenat_taille", out _));
        Assert.Equal(0, ScreenKeeps(w));
        Assert.Equal(new[] { "item.grenat_taille" }, w.Inventory.Stacks[0].Gems);
        Assert.Empty(w.Inventory.Stacks[1].Gems);
        // Retirer d'un des deux exemplaires sertis à l'identique (la pierre gardée va au bout du sac).
        (a, b) = TwoSwords(() => Sword(0, new[] { "item.grenat_taille" }, null, ItemQuality.Masterwork));
        w = Play(AtForge.Value, Smith(1_000, null, 0, a, b));
        Assert.Equal(ForgeRefusal.None, w.Unsocket(null, 1, 0, true, out _));
        Assert.Equal(1, ScreenKeeps(w));
        Assert.Empty(w.Inventory.Stacks[1].Gems);
        Assert.Equal(new[] { "item.grenat_taille" }, w.Inventory.Stacks[0].Gems);
        // Graver chez Ysarn : la rune prise libère sa place, avant la pièce.
        (a, b) = TwoSwords(() => Sword());
        w = Play(AtYsarn.Value, Smith(1_000, null, 0, new ItemStack("item.rune_d_aube", 1), a, b));
        Assert.Equal(ForgeRefusal.None, w.Engrave(null, 1, "item.rune_d_aube", false, out _));
        Assert.Equal(0, ScreenKeeps(w));
        Assert.Equal(("item.rune_d_aube", (string?)null), (w.Inventory.Stacks[0].Rune, w.Inventory.Stacks[1].Rune));
        // Effacer la rune d'un des deux exemplaires gravés à l'identique.
        (a, b) = TwoSwords(() => Sword(rune: "item.rune_d_aube"));
        w = Play(AtYsarn.Value, Smith(1_000, null, 0, a, b));
        Assert.Equal(ForgeRefusal.None, w.Erase(null, 0));
        Assert.Equal(0, ScreenKeeps(w));
        Assert.Equal(((string?)null, "item.rune_d_aube"), (w.Inventory.Stacks[0].Rune, w.Inventory.Stacks[1].Rune));
    }

    [Fact]
    public void L_ecran_de_forge_suit_l_instance_travaillee_de_bout_en_bout()
    {
        // L'aventure posée devant la forge de Maëlle (premier point sûr des vallons déplacé), [minerai ×2, épée A, épée B] dans le sac.
        string folder = Path.Combine(Path.GetTempPath(), "eds_v320_" + Guid.NewGuid().ToString("N"));
        try
        {
            string data = Path.Combine(folder, "data", "v0");
            foreach (string file in Directory.GetFiles(DataDirectory, "*", SearchOption.AllDirectories))
            {
                string target = Path.Combine(data, Path.GetRelativePath(DataDirectory, file));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target, true);
            }
            string zp = ZoneJsonReader.PathIn(data, "zone.vallons");
            JsonObject z = JsonNode.Parse(File.ReadAllText(zp))!.AsObject();
            z["data"]!["safePoints"]![0]!["position"] = new JsonArray(-19, -5);
            File.WriteAllText(zp, z.ToJsonString());
            string save = Path.Combine(folder, "partie.json");
            (ItemStack a, ItemStack b) = TwoSwords(() => Sword());
            SaveStore.Write(save, new WorldSave("zone.vallons", 0, 0, Array.Empty<string>(), Smith(1_000, null, 0, new ItemStack("item.minerai_de_fer", 2), a, b)));
            AdventureSession s = Adventure(save, data);
            Assert.True(s.AtForgeAnvil);
            ForgePieceLine chosen = s.ForgePieces.Single(l => l.Slot == null && l.Place == 1);
            Assert.Equal(ForgeRefusal.None, s.UpgradePiece(chosen, null, false));
            ForgePieceLine? kept = s.Reselect(chosen, true);
            Assert.NotNull(kept);
            Assert.Equal(((string?)null, 0, 1), (kept!.Slot, kept.Place, kept.Stack.Upgrade));
            Assert.Same(s.World.Inventory.Stacks[0], kept.Stack);
            // L'image suivante garde la même pièce ; l'autre exemplaire, à l'ancienne place de A, n'est pas choisi.
            ForgePieceLine? next = s.Reselect(kept, false, s.ForgePieces);
            Assert.True(next!.Same(kept));
            ForgePieceLine other = s.ForgePieces.Single(l => l.Slot == null && l.Place == 1);
            Assert.Equal(0, other.Stack.Upgrade);
            Assert.False(other.Same(next));
            // Une opération refusée (plus de minerai) laisse la même pièce choisie.
            Assert.NotEqual(ForgeRefusal.None, s.UpgradePiece(next, null, false));
            Assert.True(s.Reselect(next, false)!.Same(kept));
            // L'écran Unity passe par cette règle après chaque opération et à chaque image (plus de « place la plus proche »).
            string screen = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "AdventureBook.Upgrades.cs"));
            Assert.DoesNotContain("Math.Abs(line.Place - old.Place)", screen, StringComparison.Ordinal);
            Assert.Contains("_session.Reselect(_fpSelected, done == ForgeRefusal.None)", screen, StringComparison.Ordinal);
            Assert.Contains("a.Reselect(_fpSelected, false, _fpLines)", screen, StringComparison.Ordinal);
            foreach (string call in new[] { "Reselect(done);", "Reselect(_session.UnsocketGem(", "Reselect(_session.SocketGem(", "Reselect(_session.EngraveRune(",
                         "Reselect(_session.EraseRune(" })
                Assert.Contains(call, screen, StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    // --- Écran de la forge : une confirmation liée à l'état présenté (revue Codex de la PR #367, sur aa6815e) ------------------------------

    [Fact]
    public void Briser_n_est_jamais_confirme_pour_une_autre_pierre_apres_un_retrait()
    {
        // Le cas de la revue : deux pierres serties ; « Briser » la première est armé, puis le joueur « Retire » cette première pierre
        // intacte : la seconde passe à l'indice 0. Un seul clic sur « Briser » ne doit jamais la détruire.
        WorldSession w = Play(AtForge.Value, Smith(1_000, Sword(0, new[] { "item.grenat_taille", "item.jaspe_taille" }, null, ItemQuality.Masterwork)));
        ItemStack before = w.Inventory.WornInstanceAt("weapon")!;
        ForgeConfirmation? armed = null;
        Assert.False(ForgeConfirmation.Confirm(ref armed, ForgeConfirmation.Break(before, 0)));   // premier clic : armé
        Assert.NotNull(armed);
        Assert.Equal(ForgeRefusal.None, w.Unsocket("weapon", -1, 0, true, out _));
        ItemStack after = w.Inventory.WornInstanceAt("weapon")!;
        Assert.Equal(new[] { "item.jaspe_taille" }, after.Gems);
        // L'écran laisse tomber la confirmation (autre instance) ; et même gardée, elle ne confirmerait pas : un clic arme seulement.
        Assert.Null(ForgeConfirmation.Keep(armed, after));
        Assert.False(ForgeConfirmation.Confirm(ref armed, ForgeConfirmation.Break(after, 0)));
        Assert.Equal(new[] { "item.jaspe_taille" }, w.Inventory.WornInstanceAt("weapon")!.Gems);
        Assert.True(ForgeConfirmation.Confirm(ref armed, ForgeConfirmation.Break(after, 0)));   // le second clic sur l'état présenté confirme
        Assert.Null(armed);
    }

    [Fact]
    public void Regle_pure_des_confirmations_de_la_forge()
    {
        ItemStack piece = Sword(8, new[] { "item.grenat_taille", "item.grenat_taille" }, "item.rune_d_aube", ItemQuality.Masterwork);
        ItemStack twin = Sword(8, new[] { "item.grenat_taille", "item.grenat_taille" }, "item.rune_d_aube", ItemQuality.Masterwork);
        Assert.Equal(piece, twin);
        // Même pierre à une autre place, autre pierre à la même place, autre exemplaire égal en valeur : jamais la même confirmation.
        Assert.True(ForgeConfirmation.Break(piece, 0).Same(ForgeConfirmation.Break(piece, 0)));
        Assert.False(ForgeConfirmation.Break(piece, 0).Same(ForgeConfirmation.Break(piece, 1)));
        Assert.False(ForgeConfirmation.Break(piece, 0).Same(ForgeConfirmation.Break(twin, 0)));
        Assert.False(ForgeConfirmation.Break(piece, 0).Same(ForgeConfirmation.Break(piece.WithGems(new[] { "item.jaspe_taille", "item.grenat_taille" }), 0)));
        // Runes : remplacer vise la rune gravée et la nouvelle ; effacer vise la rune gravée.
        Assert.False(ForgeConfirmation.Replace(piece, "item.rune_de_seve").Same(ForgeConfirmation.Replace(piece, "item.rune_du_rempart")));
        Assert.False(ForgeConfirmation.Replace(piece, "item.rune_de_seve").Same(ForgeConfirmation.Erase(piece)));
        ItemStack other = piece.WithRune("item.rune_du_rempart");
        Assert.False(ForgeConfirmation.Erase(piece).Same(ForgeConfirmation.Erase(other)));
        // Amélioration risquée : le palier, la chance, le repli et les aides présentés font partie de l'état.
        WorldSession w = Play(AtForge.Value, Smith(100_000, Sword(8), 0, HighMaterials()));
        ItemStack worn = w.Inventory.WornInstanceAt("weapon")!;
        UpgradePlan plan = w.PlanUpgrade("weapon", -1)!;
        var aids = new Dictionary<string, int> { ["item.flux_de_forge"] = 2 };
        UpgradePlan helped = w.PlanUpgrade("weapon", -1, aids)!;
        Assert.True(plan.Risky);
        Assert.True(ForgeConfirmation.Upgrade(worn, plan, null).Same(ForgeConfirmation.Upgrade(worn, plan, new Dictionary<string, int>())));
        Assert.False(ForgeConfirmation.Upgrade(worn, plan, null).Same(ForgeConfirmation.Upgrade(worn, helped, aids)));
        Assert.False(ForgeConfirmation.Upgrade(worn, plan, null).Same(ForgeConfirmation.Upgrade(worn.WithUpgrade(7), plan, null)));
        // Une action en attente tombe dès que la pièce présentée change (instance ou niveau) ; une autre action arme sans rien faire.
        ForgeConfirmation? armed = null;
        Assert.False(ForgeConfirmation.Confirm(ref armed, ForgeConfirmation.Erase(piece)));
        Assert.Same(armed, ForgeConfirmation.Keep(armed, piece));
        Assert.Null(ForgeConfirmation.Keep(armed, twin));
        Assert.Null(ForgeConfirmation.Keep(armed, null));
        Assert.False(ForgeConfirmation.Confirm(ref armed, ForgeConfirmation.Break(piece, 0)));
        Assert.Equal(ForgeRiskAction.Break, armed!.Action);
        Assert.True(ForgeConfirmation.Confirm(ref armed, ForgeConfirmation.Break(piece, 0)));
        // L'écran Unity passe par cette règle pour ses quatre confirmations, l'annule après toute opération et à chaque image.
        string screen = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "AdventureBook.Upgrades.cs"));
        foreach (string use in new[] { "Confirmed(ForgeConfirmation.Upgrade(_fpSelected.Stack, plan, _fpAidCounts))", "Confirmed(ForgeConfirmation.Break(_fpSelected.Stack, index))",
                     "Confirmed(ForgeConfirmation.Replace(_fpSelected.Stack, _fpRuneLines[i].Item))", "Confirmed(ForgeConfirmation.Erase(_fpSelected.Stack))",
                     "_fpArmed = ForgeConfirmation.Keep(_fpArmed, ", "_fpArmed = null;   // après toute opération", "private ForgeConfirmation _fpArmed;" })
            Assert.Contains(use, screen, StringComparison.Ordinal);
        Assert.DoesNotContain("\"break:\"", screen, StringComparison.Ordinal);
        Assert.DoesNotContain("_fpArmed == \"", screen, StringComparison.Ordinal);
    }

    // --- Croisements avec l'exploration récompensée (V3.19, PR #366) ---------------------------------------------------------------

    [Fact]
    public void Les_recompenses_nommees_de_l_exploration_passent_par_la_forge_sans_casser_leurs_bornes()
    {
        // Les quatre pièces nommées de l'exploration : améliorables à +10, serties à plein de la meilleure pierre qui leur va, gravées si leur
        // place porte des effets ; l'instance reste valide et le bonus reste borné (au plus +30 % du bonus de base par l'amélioration).
        string[] named = { "item.boussole_des_seuillards", "item.bague_du_pisteur", "item.cape_du_cartographe", "item.collier_des_sept_couronnes" };
        foreach (string id in named)
        {
            ItemDefinition item = Items.Item(id);
            Assert.True(Items.Forgeable(item), id);
            Assert.Equal(1, Items.Sockets(item, ItemQuality.Normal));   // rare, très rare ou épique : un emplacement
            Assert.Equal(item.Slot is "relic" or "ring" or "neck", Items.TakesRune(item));
            GemDefinition gem = Items.Forge.Gems.Where(g => g.FitsKind(item.Slot)).OrderByDescending(g => g.Item, StringComparer.Ordinal).First();
            var forged = new ItemStack(id, 1, null, ItemQuality.Normal, null, null, Items.Forge.MaxLevel, new[] { gem.Item },
                Items.TakesRune(item) ? "item.rune_de_seve" : null);
            Assert.Null(Items.CheckInstance(forged));
            Assert.Same(forged, Items.Settle(forged, out IReadOnlyList<string> notes));
            Assert.Empty(notes);
            GearBonus up = Items.UpgradeBonus(item, Items.Forge.MaxLevel);
            Assert.True(up.MaxHealth * 100 <= item.Bonus.MaxHealth * 30 + 100 && up.MagicResistance * 100 <= item.Bonus.MagicResistance * 30 + 100, id);
            // Une gemme de trop, ou une rune sur une cape, sont refusées par le validateur unique des instances.
            Assert.NotNull(Items.CheckInstance(forged.WithGems(new[] { gem.Item, gem.Item })));
            if (!Items.TakesRune(item)) Assert.NotNull(Items.CheckInstance(forged.WithRune("item.rune_de_seve")));
        }
        // Les matériaux de forge que l'exploration donne déjà (éclat de Seuil, minerai de fer) sont bien ceux des paliers et des aides.
        string exploration = File.ReadAllText(Path.Combine(DataDirectory, "world", "exploration.json"));
        foreach (string material in new[] { "item.eclat_de_seuil", "item.minerai_de_fer" })
        {
            Assert.Contains("\"" + material + "\"", exploration, StringComparison.Ordinal);
            Assert.Contains(Items.Forge.Levels.SelectMany(l => l.Materials), m => m.Item == material);
        }
        Assert.Contains(Items.Forge.Aids, a => a.Item == "item.eclat_de_seuil");
    }

    // --- Équilibrage ---------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Puissance_bornee_un_plus_10_serti_vaut_quelques_niveaux_d_objet_pas_plus()
    {
        // Arme typique du chapitre 4 (marteau des hautes pierres, 70) : +10 et deux grenats taillés (chef-d'œuvre rare… ici très rare : 1 + 1)
        // donnent 70 + 14 (chef-d'œuvre) + 21 + 10 = 115, soit +64 % ; l'arme légendaire nue en a 86. La forge est un long effort de fin de
        // jeu : au plus +30 % du bonus de base par l'amélioration, deux ou trois pierres par pièce.
        ItemStack hammer = new ItemStack("item.marteau_des_hautes_pierres", 1, null, ItemQuality.Masterwork, "bastion", null, 10,
            new[] { "item.grenat_taille", "item.grenat_taille" });
        Assert.Null(Items.CheckInstance(hammer));
        Assert.Equal(115, Items.BonusOf(hammer).PhysicalPower);
        foreach (ItemDefinition item in Items.Items.Where(i => Items.Forgeable(i) && i.Bonus.PhysicalPower >= 30))
            Assert.True(Items.UpgradeBonus(item, 10).PhysicalPower * 100 <= item.Bonus.PhysicalPower * 30 + 100, item.Id);
    }

    // --- Quête de l'arme légendaire --------------------------------------------------------------------------------------------------

    [Fact]
    public void Quete_du_Serment_de_Galeran_dans_l_histoire()
    {
        StoryBook book = Book(AtForge.Value);
        Quest q = book.Quests.Single(x => x.Id == "quest.v320.serment_de_galeran");
        Assert.Equal(new[] { "ysarn", "ossuaire", "epave", "cristaux", "acier", "fragments", "acier_livre", "seuil", "retour" }, q.Steps.Select(s => s.Id));
        Assert.Equal(new[] { "fact.gardien_de_l_ossuaire.vaincu", "fact.echo_de_l_epave.vaincu", "fact.gardien_des_cristaux.vaincu" },
            q.Steps.Where(s => s.Objective.Kind == ObjectiveKind.Fact).Select(s => s.Objective.Id));
        Assert.Contains(q.Effects, e => e.Kind == EffectKind.GiveItem && e.Id == "item.veille_aube");
        Assert.True(MiniJsonSchema.Load(Path.Combine(AppContext.BaseDirectory, "data", "schemas", "items.schema.json"))
            .IsValid(JsonDocument.Parse(File.ReadAllText(ItemJsonReader.PathIn(DataDirectory))).RootElement));
        Assert.Equal(3, q.Steps.SelectMany(s => s.Effects).Count(e => e.Kind == EffectKind.GiveItem && e.Id == "item.fragment_du_serment"));
        Assert.True(Texts.Has("text.v320.quest.serment.name"));
        // Les morceaux et l'arme ne se vendent pas (objets liés, sans valeur).
        Assert.False(ShippedMerchants.TryGetValue("item.fragment_du_serment", out _));
        Assert.False(ShippedMerchants.TryGetValue("item.veille_aube", out _));
    }

    [Fact]
    public void Quete_du_Serment_jouee_de_bout_en_bout()
    {
        // Le Bastion de niveau 22 avec les trois chefs déjà vaincus et trois lingots d'acier d'aube.
        long xp = Progression.XpToLevel[21];
        SavedCharacter hero = Smith(0, null, 0, new ItemStack("item.acier_d_aube", 3)).WithXp(xp).WithStory(new SavedStory(new[]
            { "fact.gardien_de_l_ossuaire.vaincu", "fact.echo_de_l_epave.vaincu", "fact.gardien_des_cristaux.vaincu", "fact.met.maelle", "fact.met.ysarn" },
            new Dictionary<string, QuestProgress> { ["quest.apprentie_de_maelle"] = new QuestProgress(QuestProgress.Done) }));
        WorldSession w = Play(Zone(-20, -2), hero);
        Assert.Equal(DialogueRefusal.None, w.Talk("npc.maelle", out DialogueView? offer));
        Assert.Equal(DialogueRefusal.None, w.Choose(0, out _, out _));   // « Je vais chercher les morceaux du Serment. »
        Assert.True(w.Narrative!.IsActive("quest.v320.serment_de_galeran"));
    }
}
