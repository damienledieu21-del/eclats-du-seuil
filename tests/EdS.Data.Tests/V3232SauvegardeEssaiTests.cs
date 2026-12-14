using System.Text;
using System.Text.Json.Nodes;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.WorldBosses;
using EdS.Runtime;
using EdS.Tools.Saves;
using EdS.World;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23.2 (demande de Damien du 14 décembre 2026) : la sauvegarde d'essai avancée (<c>eds essai-sauvegarde</c>), fabriquée par les vraies
/// API du jeu. Elle se relit (lecteur des sauvegardes, version courante), se réécrit à l'identique, se charge dans une aventure, contient ce
/// qu'il y a à essayer (forge poussée, Érance, compagnons, mercenaires, Fosse, procès de Mâchefer, pêche, collections) et sort la même deux fois.
/// </summary>
[Trait("Category", "World")]
public class V3232SauvegardeEssaiTests
{
    private static readonly string Data = Path.Combine(AppContext.BaseDirectory, "data", "v0");
    private static readonly string Scenarios = Path.Combine(AppContext.BaseDirectory, "scenarios");

    private static readonly Lazy<EssaiSaveResult> Bourg = new(() => EssaiSave.Build(Data, Scenarios));

    private static string TempFile(string name)
    {
        string folder = Path.Combine(Path.GetTempPath(), "eds_v3232_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return Path.Combine(folder, name);
    }

    private static AdventureSession Loaded(EssaiSaveResult result, out string path)
    {
        path = TempFile("essai.json");
        File.WriteAllText(path, result.Text, new UTF8Encoding(false));
        return AdventureSession.Load(Data, Scenarios, path);
    }

    [Fact]
    public void Relue_par_le_vrai_lecteur_en_version_courante_et_reecrite_a_l_identique()
    {
        string path = TempFile("essai.json");
        File.WriteAllText(path, Bourg.Value.Text, new UTF8Encoding(false));
        SaveLoadResult read = SaveJsonReader.ReadFile(path);
        Assert.True(read.IsValid, read.Report.ToString());
        Assert.Equal(SaveValidator.CurrentSchemaVersion, JsonNode.Parse(Bourg.Value.Text)!["schemaVersion"]!.GetValue<int>());
        Assert.Equal(Bourg.Value.Text, SaveJsonReader.Write(read.Save!));
    }

    [Fact]
    public void Chargee_dans_une_aventure_elle_garde_le_personnage_tel_quel()
    {
        AdventureSession adventure = Loaded(Bourg.Value, out string path);
        Assert.Equal(AdventureSession.ZoneId, adventure.World.Definition!.Id);
        Assert.Equal("place_du_bourg", adventure.World.LastSafePoint);
        adventure.Save();
        JsonNode before = JsonNode.Parse(Bourg.Value.Text)!["data"]!, after = JsonNode.Parse(File.ReadAllText(path))!["data"]!;
        Assert.Equal(before["character"]!.ToJsonString(), after["character"]!.ToJsonString());
        Assert.Equal(before["consumed"]!.ToJsonString(), after["consumed"]!.ToJsonString());
        Assert.Equal(before["worldTick"]!.GetValue<long>(), after["worldTick"]!.GetValue<long>());
    }

    [Fact]
    public void Deterministe_la_meme_sauvegarde_deux_fois()
    {
        Assert.Equal(Bourg.Value.Text, EssaiSave.Build(Data, Scenarios).Text);
    }

    [Fact]
    public void Bastion_au_plafond_histoire_des_chapitres_1_a_4_et_suites_ouvertes()
    {
        AdventureSession adventure = Loaded(Bourg.Value, out _);
        WorldSession w = adventure.World;
        Assert.Equal(25, w.Level);
        Assert.True(w.Character.Talents.Values.Sum() > 0);
        Assert.NotNull(w.Character.Ultimate);
        foreach (string q in new[] { "quest.traces_sous_le_moulin", "quest.bourg_d_aube", "quest.champs_et_hameau", "quest.tour_et_camp",
            "quest.v323.dressage_de_brisecanne", "quest.v323.le_louveteau", "quest.compagnons.lien_au_feu", "quest.epreuve_rang_e" })
            Assert.True(w.Narrative!.IsDone(q), q);
        Assert.True(w.Narrative!.IsActive("quest.le_seuil"));   // chapitre 5 commencé à la fin du chapitre 4
        Assert.True(w.Narrative.IsOpen("quest.v323.proces_de_machefer"));   // Mâchefer livré : son procès est à jouer
        Assert.True(w.Narrative.IsOpen("quest.v320.serment_de_galeran"));   // l'arme légendaire est à forger
        Assert.True(w.ArenaUnlocked);   // la Fosse : chef des bandits vaincu
        Assert.Equal("e", w.Narrative.GuildRankId);
        Assert.True(w.IsPassageOpen("moulin"));
        Assert.True(w.IsPassageOpen("pont_suspendu"));
        Assert.NotNull(w.Character.Mount);
    }

    [Fact]
    public void Compagnons_recrutes_et_mercenaires_a_engager()
    {
        AdventureSession adventure = Loaded(Bourg.Value, out _);
        SavedCompanions troop = adventure.World.Companions;
        Assert.Equal(2, troop.Slots);
        Assert.Equal(new[] { "companion.brisecanne", "companion.cendre", "companion.gaspard" }, troop.Recruited.Select(c => c.Id).OrderBy(x => x, StringComparer.Ordinal));
        Assert.Equal(2, troop.Active.Count);
        IReadOnlyList<MercenaryOffer> offers = adventure.Mercenaries();
        Assert.NotEmpty(offers);
        Assert.All(offers, o => Assert.Null(o.Refusal));   // rang E et bourse : tous s'engagent
        long money = adventure.World.Money;
        Assert.True(adventure.HireMercenary("companion.nahla"));
        Assert.True(adventure.World.Money < money);
    }

    [Fact]
    public void Inventaire_riche_forge_erance_peche_et_collections()
    {
        AdventureSession adventure = Loaded(Bourg.Value, out _);
        WorldSession w = adventure.World;
        Inventory bag = w.Inventory;
        ItemStack weapon = bag.WornInstanceAt("weapon")!;
        Assert.Equal(("item.lame_de_la_tour", 7, "item.rune_d_aube"), (weapon.Item, weapon.Upgrade, weapon.Rune));
        Assert.Equal(new[] { "item.grenat_taille" }, weapon.Gems);
        Assert.Equal(2, bag.Count("item.eclat_d_erance"));
        Assert.True(bag.Count("item.ver_de_terre") > 0 && bag.Count("item.mouche_de_mai") > 0);
        Assert.True(bag.Count("item.potion_de_soin") >= 10);
        foreach (string item in new[] { "item.acier_d_aube", "item.braise_du_seuil", "item.flux_de_forge", "item.minerai_de_fer", "item.jaspe_taille", "item.rune_de_braise" })
            Assert.True(bag.Count(item) > 0, item);
        Assert.Equal(EssaiSave.Bags, bag.Bags);
        Assert.True(w.Money >= 30_000);
        // Érance : les chefs de la crypte de la chapelle et de la grotte sont vaincus, leur réveil renforcé peut s'éveiller.
        Assert.Contains("zone.crypte_chapelle/boss/sacristain", Bourg.Value.Save.Consumed);
        Assert.Contains("zone.crypte_chapelle/safe/sous_la_dalle", Bourg.Value.Save.Consumed);
        // Collections pas vides : bestiaire, hauts faits gagnés par le jeu, un livre lu, des trophées.
        SavedCollections c = w.Character.Collections;
        Assert.True(c.Bestiary.Count >= 10 && c.Exploits.Count > 0 && c.Books.Count > 0, $"{c.Bestiary.Count} {c.Exploits.Count} {c.Books.Count}");
        // Heure du monde : jour du concours de pêche, juste avant son ouverture (6 h).
        WorldTime time = w.Zone.Clock.At(w.Zone.WorldTick);
        Assert.Equal(EssaiSave.WorldDay, time.Day);
        Assert.InRange(time.Minute, EssaiSave.WorldMinute, 6 * 60 - 1);
        Assert.Equal(6, EssaiSave.WorldDay % 7);
    }

    [Theory]
    [InlineData("village", "zone.vallons", "place_du_village")]
    [InlineData("lac", "zone.vallons", "pontons_du_lac")]
    [InlineData("arene", "zone.arene_du_camp", "gradins")]
    [InlineData("crypte", "zone.crypte_chapelle", "sous_la_dalle")]
    public void Chaque_lieu_reprend_a_son_point_sur(string lieu, string zone, string safePoint)
    {
        EssaiSaveResult result = EssaiSave.Build(Data, Scenarios, lieu);
        Assert.Equal(zone, result.Save.Zone);
        Assert.Equal(safePoint, result.Save.Resume!.SafePoint);
        AdventureSession adventure = Loaded(result, out _);
        Assert.Equal(zone, adventure.World.Definition!.Id);
        Assert.Equal(safePoint, adventure.World.LastSafePoint);
        // Même personnage qu'au Bourg (seul le lieu change).
        Assert.Equal(JsonNode.Parse(Bourg.Value.Text)!["data"]!["character"]!["companions"]!.ToJsonString(),
            JsonNode.Parse(result.Text)!["data"]!["character"]!["companions"]!.ToJsonString());
    }

    [Fact]
    public void Ligne_de_commande_ecrit_la_sauvegarde_et_sa_copie_identique()
    {
        string path = TempFile("vallons.json");
        var output = new StringWriter();
        var error = new StringWriter();
        Assert.Equal(0, EssaiSave.Run(new[] { path, "--data", Data, "--scenarios", Scenarios }, output, error));
        Assert.Equal(Bourg.Value.Text, File.ReadAllText(path));
        Assert.Equal(File.ReadAllBytes(path), File.ReadAllBytes(path + ".bak"));
        Assert.Contains("Niveau : 25", output.ToString(), StringComparison.Ordinal);
        Assert.Equal(1, EssaiSave.Run(new[] { path, "--lieu", "lune" }, TextWriter.Null, error));
        Assert.Equal(1, EssaiSave.Run(Array.Empty<string>(), TextWriter.Null, TextWriter.Null));
    }

    [Fact]
    public void Grand_Solitaire_prochaines_apparitions_selon_la_vraie_planification()
    {
        var output = new StringWriter();
        Assert.Equal(0, EssaiSave.Run(new[] { "--solitaire", "--depuis", "2026-12-14T20:00", "--nombre", "3", "--data", Data, "--scenarios", Scenarios },
            output, TextWriter.Null));
        Assert.Equal(3, output.ToString().Split('\n').Count(l => l.Contains("apparition", StringComparison.Ordinal) && l.StartsWith("  signes", StringComparison.Ordinal)));
        // Heure de Paris du jeu (heure d'hiver ici), sans base de fuseaux.
        long evening = EssaiSave.ParisToUtc(new DateTime(2026, 12, 14, 20, 0, 0));
        Assert.Equal(new DateTimeOffset(2026, 12, 14, 19, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds(), evening);
        Assert.Equal("lundi 14 décembre 2026, 20 h 00", EssaiSave.ParisText(evening * 1000));
        Assert.Equal(new DateTimeOffset(2026, 7, 1, 10, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds(), EssaiSave.ParisToUtc(new DateTime(2026, 7, 1, 12, 0, 0)));
        var probe = new GameProbe();
        WorldBossBook book = WorldBossJsonReader.ReadFile(WorldBossJsonReader.PathIn(Data), StoryJsonReader.ReadTextsFile(StoryJsonReader.TextsPathIn(Data)).Texts!,
            probe.Vallons, probe.Items, Scenarios, probe.Game).Book!;
        WorldBossDefinition boss = book.Bosses[0];
        long from = 1_797_000_000;
        IReadOnlyList<(long SignsMs, long AppearMs)> next = EssaiSave.NextWorldBoss(boss, from, 5);
        Assert.Equal(5, next.Count);
        foreach ((long signs, long appear) in next)
        {
            Assert.True(appear >= from * 1000);
            Assert.Equal(boss.SignsMs, appear - signs);
            WorldBossOccurrence? o = WorldBossSchedule.InWindow(boss, WorldBossSchedule.WindowOf(boss, signs));
            Assert.Equal(signs, o!.Value.SignsStartMs);
        }
    }

    /// <summary>Données du jeu lues comme la ligne de commande les lit (pour les boss du monde).</summary>
    private sealed class GameProbe
    {
        public GameProbe()
        {
            Game = GameDataLoader.Load(Data).Data!;
            Items = ItemJsonReader.ReadFile(ItemJsonReader.PathIn(Data), Game).Catalog!;
            Vallons = ZoneJsonReader.ReadLinked(Data, AdventureSession.ZoneId, Scenarios, Game, Items).Zones[0];
        }

        public GameData Game { get; }
        public EdS.Data.Items.ItemCatalog Items { get; }
        public EdS.Data.Zones.ZoneDefinition Vallons { get; }
    }
}
