using System.Text.Json.Nodes;
using EdS.Data.Collections;
using EdS.Data.Homes;
using EdS.Data.Items;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Validation;
using EdS.Data.Zones;
using EdS.Runtime;
using EdS.World;
using Xunit;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.24.9 (décision de Damien du 20 décembre 2026) : l'album complet du mode photo (les 22 cartes postales de V3.24.3) donne un titre et un
/// meuble « Cadre des Vallons » pour la maison. Aucune puissance. Formats : catalogue des collections en version 4 (la grandeur
/// <c>postcards</c> et le meuble <c>piece</c> d'une récompense de haut fait ; les versions 1 à 3 encore lues, sans eux). La sauvegarde ne
/// change pas (v46) : l'album est déjà gardé (<c>character.exploration.postcards</c>), le haut fait et le titre se déduisent, le meuble est
/// remis avec le haut fait en entier ou pas du tout.
/// </summary>
[Trait("Category", "World")]
public class V3249AlbumCompletTests
{
    private const string ExploitId = "exploit.v3249_album_complet", TitleId = "title.v3249.album_complet", Piece = "item.meuble_cadre_des_vallons";

    private static CollectionsBook Catalog => V317CollectionsTests.Catalog;

    private static JsonObject Shipped() => JsonNode.Parse(File.ReadAllText(CollectionsJsonReader.PathIn(DataDirectory)))!.AsObject();

    private static CollectionsLoadResult Read(JsonObject root) => CollectionsJsonReader.Read(root.ToJsonString(), Texts, ItemsCatalog);

    // --- 1. Catalogue ---------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Le_haut_fait_l_exige_toutes_les_cartes_et_donne_un_titre_et_un_meuble_sans_puissance()
    {
        Assert.Equal((5, 3, 4), (CollectionsValidator.CurrentSchemaVersion, CollectionsValidator.ArenaMetricsSince, CollectionsValidator.PostcardsSince));
        Exploit e = Catalog.ExploitById(ExploitId)!;
        Assert.Equal(("exploration", 50, false), (e.Category, e.Points, e.Hidden));
        Assert.Equal(CollectionMetric.Postcards, e.When.Metric);
        Assert.Equal(Postcards.All.Count, e.When.AtLeast);   // toutes les cartes du catalogue, pas un nombre rond
        Assert.Equal(22, Postcards.All.Count);
        Assert.Equal((TitleId, null, 0, Piece), (e.Reward!.Title, e.Reward.Look, e.Reward.Slots, e.Reward.Piece));   // ni apparence ni place de personnage
        Assert.NotNull(Catalog.Title(TitleId));
        Assert.Equal("postcards", CollectionsValidator.MetricName(CollectionMetric.Postcards));
        Assert.Contains(Texts.Get(e.Name), "Album complet", StringComparison.Ordinal);
        Assert.Equal("Collectionneur de paysages", Texts.Get(Catalog.Title(TitleId)!.Name));
        // Le meuble : un objet du catalogue, unique, et une pièce de la maison à poser (décor).
        Assert.True(ItemsCatalog.TryGetItem(Piece, out ItemDefinition? item));
        Assert.Equal(("Cadre des Vallons", 1), (item!.Name, item.Stack));
        Assert.Null(item.Slot);   // pas un équipement : aucune puissance
        JsonObject home = JsonNode.Parse(File.ReadAllText(HomeJsonReader.PathIn(DataDirectory)))!.AsObject();
        JsonObject piece = home["data"]!["furniture"]!.AsArray().Select(f => f!.AsObject()).Single(f => (string?)f["item"] == Piece);
        Assert.Equal(("meuble_cadre_des_vallons", "decor"), (piece["id"]!.GetValue<string>(), piece["use"]!.GetValue<string>()));
        Assert.Equal(LotCModels.ForItem("item.trophee_brisaille"), LotCModels.ForItem(Piece));   // repli à l'écran : le socle des trophées ; V3.24.10 : son propre modèle d'abord (V32410CadreVallonsTests)
        Assert.False(LotCModels.Find("C_IN1_G0_03")!.Linked);   // le tableau des contrats de la guilde n'est pas détourné
        Assert.DoesNotContain(Catalog.Trophies, t => t.Piece == Piece);
        Assert.Equal(3, Catalog.Exploits.Count(x => x.Reward?.Piece != null));   // avec l'enseigne du maître artisan (V3.24.6d) et le banc des noces (V3.25.6), les seuls hauts faits qui remettent un meuble
        // Aucun format de sauvegarde ne change.
        Assert.Equal(48, SaveValidator.CurrentSchemaVersion);
    }

    [Fact]
    public void Version_3_encore_lue_sans_l_album_et_refus_precis_en_version_3()
    {
        JsonObject root = Shipped();
        root["schemaVersion"] = 3;
        CollectionsLoadResult refused = Read(root);
        Assert.Null(refused.Book);
        JsonArray exploits = root["data"]!["exploits"]!.AsArray();
        int at = exploits.Select((x, i) => (x, i)).First(t => (string)t.x!["id"]! == ExploitId).i;
        Assert.Contains(refused.Report.Errors, e => e.Path == $"$.data.exploits[{at}].when.metric" && e.Code == ValidationCode.UnknownReference);
        Assert.Contains(refused.Report.Errors, e => e.Path == $"$.data.exploits[{at}].reward.piece" && e.Code == ValidationCode.UnknownField);
        exploits.RemoveAt(at);
        JsonArray titles = root["data"]!["titles"]!.AsArray();
        foreach (JsonNode? t in titles.Where(t => (string)t!["id"]! == TitleId).ToList()) titles.Remove(t);
        WithoutMasterStalls(root);   // V3.24.6d : la version 5
        CollectionsLoadResult v3 = Read(root);
        Assert.True(v3.Book != null, v3.Report.ToString());
        Assert.Equal(3, v3.Book!.SchemaVersion);
    }

    /// <summary>V3.24.6d : sans le haut fait et le titre du maître artisan (version 5), ni ceux des noces (V3.25.6 : un meuble, version 4), pour relire le catalogue livré dans une version d'avant.</summary>
    internal static void WithoutMasterStalls(JsonObject root)
    {
        foreach ((string list, string id) in new[] { ("exploits", "exploit.v3246d_maitre_artisan"), ("titles", "title.v3246d.maitre_artisan"),
                     ("exploits", "exploit.v3256.des_noces_au_bourg"), ("titles", "title.v3256.temoin_des_noces") })
        {
            JsonArray a = root["data"]![list]!.AsArray();
            a.Remove(a.Single(x => (string)x!["id"]! == id));
        }
    }

    [Fact]
    public void Refus_du_meuble_avec_chemin_precis()
    {
        // Un meuble ne se donne pas avec un palier de points.
        JsonObject root = Shipped();
        root["data"]!["tiers"]![0]!["reward"]!["piece"] = Piece;
        Assert.Contains(Read(root).Report.Errors, e => e.Path == "$.data.tiers[0].reward.piece" && e.Code == ValidationCode.InvalidValue);
        // Un objet inconnu.
        root = Shipped();
        int at = root["data"]!["exploits"]!.AsArray().Select((x, i) => (x, i)).First(t => (string)t.x!["id"]! == ExploitId).i;
        root["data"]!["exploits"]![at]!["reward"]!["piece"] = "item.nulle_part";
        Assert.Contains(Read(root).Report.Errors, e => e.Path == $"$.data.exploits[{at}].reward.piece" && e.Code == ValidationCode.UnknownReference);
        // Le même meuble remis par deux hauts faits.
        root = Shipped();
        JsonArray exploits = root["data"]!["exploits"]!.AsArray();
        exploits[0]!["reward"] = new JsonObject { ["piece"] = Piece };
        Assert.Contains(Read(root).Report.Errors, e => e.Code == ValidationCode.DuplicateId && e.Path.EndsWith(".reward.piece", StringComparison.Ordinal));
        // Un objet du catalogue des objets qui n'est pas un meuble de la maison : refusé quand on donne le catalogue de la maison.
        HomeBook home = MaisonContenuTests.Shipped.Value;
        Assert.Contains(home.Furniture, f => f.Item == Piece);
        Assert.True(CollectionsJsonReader.Read(Shipped().ToJsonString(), Texts, ItemsCatalog, home: home).Report.IsValid);
        root = Shipped();
        root["data"]!["exploits"]![at]!["reward"]!["piece"] = "item.epee_du_novice";
        Assert.True(ItemsCatalog.TryGetItem("item.epee_du_novice", out _));
        Assert.True(Read(root).Report.IsValid);   // sans le catalogue de la maison : seul le catalogue des objets est contrôlé
        CollectionsLoadResult notFurniture = CollectionsJsonReader.Read(root.ToJsonString(), Texts, ItemsCatalog, home: home);
        Assert.Contains(notFurniture.Report.Errors, e => e.Path == $"$.data.exploits[{at}].reward.piece" && e.Code == ValidationCode.UnknownReference);
        // Un meuble mal formé (hors du modèle des objets).
        root = Shipped();
        root["data"]!["exploits"]![at]!["reward"]!["piece"] = 12;
        Assert.False(Read(root).Report.IsValid);
    }

    [Fact]
    public void Schema_json_a_jour()
    {
        MiniJsonSchema schema = MiniJsonSchema.Load(Path.Combine(AppContext.BaseDirectory, "data", "schemas", "collections.schema.json"));
        Assert.True(schema.IsValid(JsonDocument(Shipped())));
        JsonObject bad = Shipped();
        bad["data"]!["tiers"]![0]!["reward"]!["piece"] = Piece;
        Assert.False(schema.IsValid(JsonDocument(bad)));   // le palier de points n'a pas de meuble
        bad = Shipped();
        bad["schemaVersion"] = CollectionsValidator.CurrentSchemaVersion + 1;
        Assert.False(schema.IsValid(JsonDocument(bad)));
    }

    private static System.Text.Json.JsonElement JsonDocument(JsonObject o) => System.Text.Json.JsonDocument.Parse(o.ToJsonString()).RootElement;

    // --- 2. Dans la partie ----------------------------------------------------------------------------------------------------------

    private static SavedCharacter Hero(int cards, params string[] extra)
    {
        SavedCharacter hero = PlayerCharacters.Create("bastion", "class.bastion", Progression);
        SavedExploration e = hero.Exploration;
        foreach (string card in Postcards.All.Take(cards).Select(s => s.Id).Concat(extra)) e = e.WithPostcard(card);
        return hero.WithExploration(e);
    }

    private static WorldSession Calm(SavedCharacter hero)
    {
        ZoneDefinition zone = Zone(-1090, -40);
        var w = new WorldSession(new WorldSave("zone.vallons", 0, 0, new[] { PlayerCharacters.PlacesKey }, hero), zone, ShippedData, Progression, ItemsCatalog, Book(zone));
        w.UseCollections(Catalog);
        return w;
    }

    private static void Tick(WorldSession w, int checks = 3)
    {
        for (int i = 0; i < checks * WorldSession.CollectionsCheckTicks; i++) w.Step();
    }

    [Fact]
    public void Vingt_et_une_cartes_ne_suffisent_pas_et_une_carte_inconnue_ne_compte_pas()
    {
        WorldSession w = Calm(Hero(21, "carte_inconnue"));
        Assert.Equal(21, w.Metric(CollectionMetric.Postcards));   // l'identifiant d'un autre catalogue est gardé mais ne compte pas
        Tick(w);
        Assert.DoesNotContain(ExploitId, w.CollectionsState.Exploits);
        Assert.Equal(0, w.Inventory.Count(Piece));
        Assert.DoesNotContain(TitleId, w.CollectionTitles);
    }

    [Fact]
    public void Les_vingt_deux_cartes_donnent_le_haut_fait_le_titre_et_le_meuble_une_seule_fois()
    {
        WorldSession w = Calm(Hero(22));
        Assert.Equal(22, w.Metric(CollectionMetric.Postcards));
        Tick(w);
        Assert.Contains(ExploitId, w.CollectionsState.Exploits);
        Assert.Contains(TitleId, w.CollectionTitles);
        Assert.Equal(1, w.Inventory.Count(Piece));
        IReadOnlyList<CollectionEvent> events = w.DrainCollectionEvents();
        Assert.Single(events, e => e.Kind == CollectionEventKind.ExploitUnlocked && e.Id == ExploitId && e.Value == 50 && e.Extra == Piece);
        Assert.Single(events, e => e.Kind == CollectionEventKind.TitleEarned && e.Id == TitleId);
        // Rien de plus aux vérifications suivantes, même après avoir rangé le meuble ailleurs que dans le sac.
        Assert.Equal(InventoryRefusal.None, w.Inventory.Remove(Piece, 1));
        Tick(w, 5);
        Assert.Equal(0, w.Inventory.Count(Piece));
        Assert.Empty(w.DrainCollectionEvents());
    }

    [Fact]
    public void Sac_plein_le_haut_fait_attend_sans_rien_perdre_ni_doubler()
    {
        ItemStack[] full = Enumerable.Range(0, ItemsCatalog.InventorySize).Select(_ => new ItemStack("item.gambison", 1)).ToArray();
        WorldSession w = Calm(Hero(22).WithItems(full, new Dictionary<string, string>()));
        Tick(w);
        Assert.DoesNotContain(ExploitId, w.CollectionsState.Exploits);   // pas inscrit : il attend son meuble
        Assert.DoesNotContain(TitleId, w.CollectionTitles);
        Assert.Single(w.DrainCollectionEvents(), e => e.Kind == CollectionEventKind.ExploitPieceWaiting && e.Id == ExploitId);   // annoncé une fois
        Tick(w, 3);
        Assert.DoesNotContain(w.DrainCollectionEvents(), e => e.Kind == CollectionEventKind.ExploitPieceWaiting);
        // Une place se libère : tout arrive ensemble.
        Assert.Equal(InventoryRefusal.None, w.Inventory.RemoveAt(0, out _));
        Tick(w, 2);
        Assert.Contains(ExploitId, w.CollectionsState.Exploits);
        Assert.Contains(TitleId, w.CollectionTitles);
        Assert.Equal(1, w.Inventory.Count(Piece));
        Assert.Single(w.DrainCollectionEvents(), e => e.Kind == CollectionEventKind.ExploitUnlocked && e.Id == ExploitId);
    }

    [Fact]
    public void Les_messages_du_jeu_existent_et_se_remplissent()
    {
        foreach (string key in new[] { "text.ui.v3249.collections.piece", "text.ui.v3249.collections.piece_waiting", "text.v3249.exploit.album_complet.name",
                     "text.v3249.exploit.album_complet.text", "text.v3249.titre.album_complet" })
            Assert.True(Texts.Has(key), key);
        Assert.Contains("{0}", Texts.Get("text.ui.v3249.collections.piece"), StringComparison.Ordinal);
        Assert.Equal("0.90.0-provisoire", Texts.ContentVersion);
        Assert.Equal("0.16.0-provisoire", Catalog.ContentVersion);   // V3.24.7 : 0.14.0 (Nuit Rouge) ; V3.24.8 : 0.13.0 (Échos qui racontent)
        // Le texte du haut fait dit le vrai nombre de cartes.
        Assert.Contains(Postcards.All.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), Texts.Get("text.v3249.exploit.album_complet.text"), StringComparison.Ordinal);
        Assert.True(JournalLayout.Lines(Texts.Get("text.v3249.exploit.album_complet.text"), 16, 600) <= 3);
    }
}
