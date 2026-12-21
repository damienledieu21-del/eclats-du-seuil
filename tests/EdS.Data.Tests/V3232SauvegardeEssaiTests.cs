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
        // V3.23.21 : les deux places sont prises (Gaspard, Cendre) : aucun ne s'engage, le motif le dit ; une place libérée, tous s'engagent
        // (rang E et bourse).
        Assert.All(offers, o => Assert.StartsWith("Tes places sont prises (Gaspard, Cendre)", o.Refusal, StringComparison.Ordinal));
        adventure.World.SetCompanionsForTest(new SavedCompanions(troop.Slots, troop.Recruited, troop.Active.Take(1), troop.Former));
        Assert.All(adventure.Mercenaries(), o => Assert.Null(o.Refusal));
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

    [Fact]
    public void Reputation_des_quetes_et_des_choix_rejoues_et_objets_de_quete_gardes()
    {
        AdventureSession adventure = Loaded(Bourg.Value, out _);
        WorldSession w = adventure.World;
        // Mâchefer livré au capitaine (choix chez Thibaut) : garde +80, plus les quêtes finies (principales, secondaires).
        // V3.23.8 (revue Codex de la PR #382) : le choix « aider Colin le déserteur » est rejoué aussi (bandits +50, garde −25) : 80 − 25.
        Assert.Equal(55, w.Narrative!.Reputation("guard"));
        Assert.Equal(10, w.Narrative.Reputation("bandits"));
        Assert.True(w.Narrative.Reputation("villagers") > 0);
        Assert.False(w.Narrative.Knows("fact.ch4.chef.abattu"));   // le choix « abattu » n'est pas rejoué
        // Objets laissés par les quêtes finies : équipement du chapitre 1, anneau de cuivre, deux livres de contes ; pas ce qui a été livré.
        IReadOnlyList<(string Item, int Count)> quest = EssaiSave.QuestItems(w.Narrative.Book);
        Assert.Contains(("item.gambison", 1), quest);
        Assert.Contains(("item.anneau_de_cuivre", 2), quest);   // V3.23.8 : une seconde, avec les quêtes secondaires des chapitres 1 à 4
        Assert.Contains(("item.livre_de_contes", 2), quest);
        Assert.DoesNotContain(quest, q => q.Item is "item.chat_de_rosalie" or "item.lettre_de_rosalie" or "item.lettre_de_thibaut" or "item.peau_de_loup");
        Inventory bag = w.Inventory;
        foreach ((string item, int count) in quest)
            Assert.True(bag.Count(item) + bag.Bags.Count(b => b == item) + bag.Places().Count(p => bag.WornAt(p) == item) >= count, item);
        Assert.True(bag.Capacity - bag.Stacks.Count >= 7, $"{bag.Stacks.Count} places sur {bag.Capacity}");   // de la place pour les butins (V3.23.8 : 7, avec les récompenses des quêtes secondaires des chapitres 1 à 4 ; 16 avant)
    }

    [Theory]
    [InlineData("village")]
    [InlineData("lac")]
    public void Heure_du_monde_et_resume_des_lieux_du_dehors(string lieu)
    {
        EssaiSaveResult result = EssaiSave.Build(Data, Scenarios, lieu);
        WorldTime time = new WorldClock(50).At(result.Save.WorldTick);
        Assert.Equal((EssaiSave.WorldDay, true), (time.Day, time.Minute >= EssaiSave.WorldMinute && time.Minute < 6 * 60));
        Assert.Contains(result.Summary, l => l.StartsWith("Niveau : 25", StringComparison.Ordinal));
        Assert.Contains(result.Summary, l => l.StartsWith($"Heure du monde : jour {EssaiSave.WorldDay}, 05 h 50", StringComparison.Ordinal));
        Assert.Contains(result.Summary, l => l.Contains(EssaiSave.PlaceOf(lieu).SafePoint, StringComparison.Ordinal));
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
        Assert.False(File.Exists(path + ".tmp"));
        Assert.Equal(1, EssaiSave.Run(new[] { TempFile("v.json"), "--lieu", "eclipse", "--data", Data, "--scenarios", Scenarios }, TextWriter.Null, error));   // V3.24.7 : « lune » existe désormais
        Assert.Equal(1, EssaiSave.Run(Array.Empty<string>(), TextWriter.Null, TextWriter.Null));
        // --lieu sans valeur (en fin de ligne, ou suivi d'une autre option) : refusé.
        Assert.Equal(1, EssaiSave.Run(new[] { TempFile("v.json"), "--lieu" }, TextWriter.Null, TextWriter.Null));
        Assert.Equal(1, EssaiSave.Run(new[] { TempFile("v.json"), "--lieu", "--ecraser" }, TextWriter.Null, TextWriter.Null));
    }

    [Fact]
    public void Ne_remplace_jamais_un_fichier_existant_sans_ecraser()
    {
        string path = TempFile("vallons.json");
        File.WriteAllText(path, "ma vraie partie");
        var error = new StringWriter();
        Assert.Equal(1, EssaiSave.Run(new[] { path, "--data", Data, "--scenarios", Scenarios }, TextWriter.Null, error));
        Assert.Equal("ma vraie partie", File.ReadAllText(path));
        Assert.False(File.Exists(path + ".bak"));
        Assert.Contains("--ecraser", error.ToString(), StringComparison.Ordinal);
        // La copie de secours seule suffit à refuser.
        string other = TempFile("vallons.json");
        File.WriteAllText(other + ".bak", "copie");
        Assert.Equal(1, EssaiSave.Run(new[] { other, "--data", Data, "--scenarios", Scenarios }, TextWriter.Null, TextWriter.Null));
        Assert.False(File.Exists(other));
        // --ecraser : remplacées toutes les deux, sans fichier temporaire laissé.
        Assert.Equal(0, EssaiSave.Run(new[] { path, "--ecraser", "--data", Data, "--scenarios", Scenarios }, TextWriter.Null, TextWriter.Null));
        Assert.Equal(Bourg.Value.Text, File.ReadAllText(path));
        Assert.Equal(Bourg.Value.Text, File.ReadAllText(path + ".bak"));
        Assert.False(File.Exists(path + ".tmp") || File.Exists(path + ".bak.tmp"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Copie_de_secours_impossible_le_principal_reste_tel_quel(bool overwrite)
    {
        // Revue Codex de la PR #374 : « vallons.json.bak » est un dossier ; la commande échoue (code 1) sans avoir touché au principal.
        string path = TempFile("vallons.json");
        if (overwrite) File.WriteAllText(path, "ma vraie partie");
        Directory.CreateDirectory(path + ".bak");
        var args = new List<string> { path, "--data", Data, "--scenarios", Scenarios };
        if (overwrite) args.Add("--ecraser");
        var error = new StringWriter();
        Assert.Equal(1, EssaiSave.Run(args, TextWriter.Null, error));
        Assert.Contains("impossible", error.ToString(), StringComparison.Ordinal);
        if (overwrite) Assert.Equal("ma vraie partie", File.ReadAllText(path));
        else Assert.False(File.Exists(path));
        Assert.True(Directory.Exists(path + ".bak"));
        Assert.DoesNotContain(Directory.GetFiles(Path.GetDirectoryName(path)!), f => f.EndsWith(".tmp", StringComparison.Ordinal));
        // Temporaire de la copie inaccessible (« .bak.tmp » est un dossier) : rien n'est remplacé non plus.
        string other = TempFile("vallons.json");
        File.WriteAllText(other, "autre partie");
        Directory.CreateDirectory(other + ".bak.tmp");
        Assert.Equal(1, EssaiSave.Run(new[] { other, "--ecraser", "--data", Data, "--scenarios", Scenarios }, TextWriter.Null, TextWriter.Null));
        Assert.Equal("autre partie", File.ReadAllText(other));
        Assert.False(File.Exists(other + ".bak") || File.Exists(other + ".tmp") || File.Exists(other + EssaiSave.KeptSuffix));
    }

    [Fact]
    public void Erreurs_de_donnees_et_d_ecriture_donnent_un_message_et_le_code_1()
    {
        var error = new StringWriter();
        // Dossier de données absent : la commande dit d'où la lancer.
        Assert.Equal(1, EssaiSave.Run(new[] { TempFile("v.json"), "--data", Path.Combine(Path.GetTempPath(), "eds_v3232_absent_" + Guid.NewGuid().ToString("N")) }, TextWriter.Null, error));
        Assert.Contains("--data", error.ToString(), StringComparison.Ordinal);
        // Dossier de données vide : données refusées, sans exception.
        string empty = Path.GetDirectoryName(TempFile("x"))!;
        error = new StringWriter();
        Assert.Equal(1, EssaiSave.Run(new[] { TempFile("v.json"), "--data", empty, "--scenarios", Scenarios }, TextWriter.Null, error));
        Assert.Contains("--data", error.ToString(), StringComparison.Ordinal);
        // Sortie impossible à écrire (son dossier est un fichier) : erreur d'écriture, code 1.
        string blocker = TempFile("fichier");
        File.WriteAllText(blocker, "x");
        error = new StringWriter();
        Assert.Equal(1, EssaiSave.Run(new[] { Path.Combine(blocker, "v.json"), "--data", Data, "--scenarios", Scenarios }, TextWriter.Null, error));
        Assert.Contains("impossible", error.ToString(), StringComparison.Ordinal);
        // --solitaire avec un chemin de sortie : refusé avec un message.
        error = new StringWriter();
        Assert.Equal(1, EssaiSave.Run(new[] { "--solitaire", TempFile("v.json"), "--data", Data, "--scenarios", Scenarios }, TextWriter.Null, error));
        Assert.Contains("--solitaire", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Heure_de_Paris_cas_limites_des_changements_d_heure()
    {
        // Heure en double (25 octobre 2026, 2 h 30 passe deux fois) : premier passage, heure d'été (0 h 30 UTC).
        Assert.Equal(new DateTimeOffset(2026, 10, 25, 0, 30, 0, TimeSpan.Zero).ToUnixTimeSeconds(), EssaiSave.ParisToUtc(new DateTime(2026, 10, 25, 2, 30, 0)));
        // Juste après : 3 h 30, heure d'hiver.
        Assert.Equal(new DateTimeOffset(2026, 10, 25, 2, 30, 0, TimeSpan.Zero).ToUnixTimeSeconds(), EssaiSave.ParisToUtc(new DateTime(2026, 10, 25, 3, 30, 0)));
        // Heure inexistante (28 mars 2027, de 2 h à 3 h) : décalée d'une heure, comme l'horloge : 2 h 30 devient 3 h 30 d'été (1 h 30 UTC).
        long gap = EssaiSave.ParisToUtc(new DateTime(2027, 3, 28, 2, 30, 0));
        Assert.Equal(new DateTimeOffset(2027, 3, 28, 1, 30, 0, TimeSpan.Zero).ToUnixTimeSeconds(), gap);
        Assert.Equal("dimanche 28 mars 2027, 03 h 30", EssaiSave.ParisText(gap * 1000));
        Assert.Equal(new DateTimeOffset(2027, 3, 28, 0, 30, 0, TimeSpan.Zero).ToUnixTimeSeconds(), EssaiSave.ParisToUtc(new DateTime(2027, 3, 28, 1, 30, 0)));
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
        IReadOnlyList<(long SignsMs, long AppearMs, bool Ongoing)> next = EssaiSave.NextWorldBoss(boss, from, 5);
        Assert.Equal(5, next.Count);
        // Une venue déjà commencée (10 min après ses signes) est rendue d'abord, marquée en cours.
        IReadOnlyList<(long SignsMs, long AppearMs, bool Ongoing)> during = EssaiSave.NextWorldBoss(boss, next[1].SignsMs / 1000 + 600, 1);
        Assert.Equal((next[1].SignsMs, true), (during[0].SignsMs, during[0].Ongoing));
        foreach ((long signs, long appear, bool ongoing) in next)
        {
            Assert.True(signs + WorldBossSchedule.LongestMs(boss) > from * 1000);
            Assert.Equal(signs <= from * 1000, ongoing);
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
