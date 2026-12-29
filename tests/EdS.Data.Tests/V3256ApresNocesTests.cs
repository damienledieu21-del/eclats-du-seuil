using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using EdS.Data.Chronicle;
using EdS.Data.Collections;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.Data.Validation;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.Tools.Saves;
using EdS.World;
using Xunit;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;
using static EdS.Data.Tests.V3254NocesTests;

namespace EdS.Data.Tests;

/// <summary>
/// V3.25.6, l'après-noces (docs/PLAN_MARIAGE.md, sections 7 et 8) : horaires des mariés une fois mariés, répliques des habitants, banc et fers sur la place,
/// Chronique, titre, meuble et hauts faits, avertissement de course héroïque, lieux d'essai.
/// </summary>
[Trait("Category", "World")]
public sealed class V3256ApresNocesTests : IDisposable
{
    private const string P = "text.v3256.", F = "fact.v325.noces.", Married = F + "maries", Feast = EssaiSave.WeddingFeast;
    private const string Him = "npc.capitaine", Her = "npc.maitresse_guilde", Mathurin = "npc.aubergiste", Anselme = "npc.pretre";
    private const string Wedding = "exploit.v3256.des_noces_au_bourg", Hands = "exploit.v3256.les_sept_mains", Title = "title.v3256.temoin_des_noces", Bench = "item.meuble_banc_des_noces";
    private static readonly string[] Pieces = { "piece_montee", "alliances", "bancs", "fers", "elixirs", "poissons", "lanternes" };
    private static readonly string Scenarios = Path.Combine(AppContext.BaseDirectory, "scenarios");

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v3256_" + Guid.NewGuid().ToString("N"));

    public V3256ApresNocesTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private static readonly Lazy<StoryBook> Shipped = new(() => V11TestData.Book(V3252TestData.Zone.Value));
    private static StoryBook Story => Shipped.Value;

    /// <summary>Marié depuis longtemps : la quête finie, la noce au jour <paramref name="day"/>.</summary>
    private static SavedCharacter Wed(long day = 8, string witness = "thibaut", params string[] more) =>
        Hero(facts: Prepared.Concat(new[] { F + "temoin." + witness, Married, F + "mot.solennel", F + "adieu" }).Concat(more),
            quests: new Dictionary<string, QuestProgress> { [EssaiSave.WeddingQuest] = new QuestProgress(QuestProgress.Done) }, held: Held(day));

    /// <summary>Tout prêt, pas encore mariés.</summary>
    private static SavedCharacter Waiting() => Hero(facts: Prepared.Append(F + "temoin.thibaut"), step: "jour", held: Held(40));

    /// <summary>Une histoire assez avancée pour que chacun ait son accueil ordinaire.</summary>
    private static SavedCharacter Later(SavedCharacter hero)
    {
        var quests = hero.Story.Quests.ToDictionary(q => q.Key, q => q.Value);
        foreach (string q in Story.Quests.Select(q => q.Id).Where(q => !quests.ContainsKey(q))) quests[q] = new QuestProgress(QuestProgress.Done);
        return hero.WithStory(new SavedStory(hero.Story.Facts.Append("fact.ch1.boulanger.puits").Concat(Folk.Select(f => "fact.met." + f.Npc.Substring(4))).Distinct(), quests, guild: hero.Story.Guild, festivals: hero.Story.Festivals.ToDictionary(f => f.Key, f => f.Value)));
    }

    // --- Horaires -----------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Leurs_heures_ne_changent_qu_une_fois_maries_le_midi_et_le_soir_seulement()
    {
        SavedCharacter wed = Wed(), before = Waiting();
        foreach (int minute in Enumerable.Range(0, 48).Select(i => i * 30))
        {
            WorldSession then = At(21, minute, before), now = At(21, minute, wed);
            (string?, string?) Where(WorldSession w, string npc) => (w.NpcZone(Story.Npc(npc)), w.NpcActivity(Story.Npc(npc)));
            bool noon = minute >= 750 && minute < 840, evening = minute >= 1230 && minute < 1290;
            Assert.Equal(evening ? ("zone.guilde", "feu") : Where(then, Him), Where(now, Him));   // la nuit, toujours son poste
            Assert.Equal(noon ? ("zone.auberge", "taverne") : Where(then, Her), Where(now, Her));
            if (minute == 2 * 60) Assert.Equal("poste", now.NpcActivity(Story.Npc(Him)));
            if (minute == 21 * 60) Assert.Equal(("zone.auberge", "chope"), Where(then, Him));
            if (minute == 13 * 60) Assert.Equal(("zone.guilde", "tableau"), Where(then, Her));
            if (minute != 13 * 60 && minute != 21 * 60) continue;
            // À table et au feu : ensemble, jamais l'un sur l'autre.
            GroundVector a = now.NpcPosition(Story.Npc(Him)), b = now.NpcPosition(Story.Npc(Her));
            Assert.Equal(now.NpcZone(Story.Npc(Him)), now.NpcZone(Story.Npc(Her)));
            Assert.InRange(EchoppesTestData.Distance((a.X.Raw / 1e4, a.Z.Raw / 1e4), (b.X.Raw / 1e4, b.Z.Raw / 1e4)), 1.2, 3);
        }
    }

    [Fact]
    public void La_guilde_la_suit_a_table_ses_services_ne_changent_pas()
    {
        foreach (int minute in new[] { 11 * 60, 13 * 60, 21 * 60, 23 * 60 })
        {
            Game g = new Game(_folder, Wed()).At(Her, 21, minute);
            Assert.Equal(GuildRefusal.None, g.A.World.CanUseGuild());
            Assert.NotEmpty(g.A.World.Board());
        }
    }

    // --- Répliques ----------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Les_maries_disent_leur_vie_d_apres()
    {
        void Says(string npc, int minute, string text) => Assert.Equal(P + text, new Game(_folder, Later(Wed())).At(npc, 21, minute).Open(npc).Text);
        Says(Him, 13 * 60, "capitaine.midi");
        Says(Him, 21 * 60, "capitaine.soir");
        Says(Her, 13 * 60, "brunehilde.midi");
        Says(Her, 19 * 60 + 30, "brunehilde.feu");
        Says(Her, 21 * 60, "brunehilde.feu.lui");
        Says(Mathurin, 13 * 60, "mathurin.table");
        // Avant la noce, rien de tout cela.
        foreach ((string npc, int minute) in new[] { (Him, 13 * 60), (Her, 19 * 60 + 30), (Mathurin, 13 * 60) })
            Assert.DoesNotContain("v3256", new Game(_folder, Waiting()).At(npc, 21, minute).Open(npc).Text, StringComparison.Ordinal);
    }

    [Fact]
    public void La_Nuit_Rouge_elle_s_inquiete_et_il_garde_son_poste()
    {
        Dialogue his = Story.Dialogue("dialogue.capitaine"), hers = Story.Dialogue("dialogue.maitresse_guilde");
        foreach (string node in new[] { "ch4_accueil", "ch4_tour_apres" })
        {
            DialogueLine first = his.Node(node).Lines[0];
            Assert.Equal(P + "capitaine.rouge", first.Text);
            Assert.StartsWith(V11TestData.Texts.Get(his.Node(node).Lines[1].Text), V11TestData.Texts.Get(first.Text), StringComparison.Ordinal);   // sa réplique d'avant, une phrase de plus
        }
        foreach (string node in new[] { "accueil", "membre", "veteran" }) Assert.Equal(P + "brunehilde.rouge", hers.Node(node).Lines[0].Text);
        Assert.All(his.Nodes.Concat(hers.Nodes).SelectMany(n => n.Lines).Where(l => l.Text.StartsWith(P, StringComparison.Ordinal)),
            l => Assert.Contains(l.Conditions, c => c.Kind == ConditionKind.Fact && c.Id == Married));
        // Elle reste à la guilde, porte ouverte : la guilde ne ferme pas.
        string moon = File.ReadAllText(Path.Combine(DataDirectory, "world", "moon.json"));
        foreach (string npc in new[] { Her, Him }) Assert.DoesNotContain("\"" + npc + "\"", moon, StringComparison.Ordinal);
    }

    private static readonly (string Npc, string Key)[] Folk =
    {
        ("npc.thibaut", "thibaut"), ("npc.archer_garde", "aldric"), ("npc.habitant", "rosalie"), ("npc.veuve", "mahaut"), (Mathurin, "mathurin"), ("npc.boulanger", "firmin"),
        ("npc.odile", "odile"), ("npc.maelle", "maelle"), ("npc.lison", "lison"), ("npc.intendant_guilde", "aubin"), ("npc.archiviste", "ysaline"), (Anselme, "anselme"),
    };

    [Theory]
    [InlineData("aldric")]
    [InlineData("thibaut")]
    public void Douze_habitants_repondent_et_leur_accueil_ne_change_pas(string witness)
    {
        foreach ((string npc, string key) in Folk)
        {
            DialogueView before = new Game(_folder, Later(Waiting())).At(npc, 21, 10 * 60).Open(npc);
            Game g = new Game(_folder, Later(Wed(witness: witness))).At(npc, 21, 10 * 60);
            DialogueView view = g.Open(npc);
            if (npc != Anselme) Assert.Equal((before.Node, before.Text), (view.Node, view.Text));   // le même accueil (frère Anselme, avant, attend le jour)
            Assert.DoesNotContain(before.Options, o => o.Text.StartsWith(P, StringComparison.Ordinal));
            if (npc != Anselme) Assert.Equal(before.Options.Select(o => o.Text), view.Options.Where(o => !o.Text.StartsWith(P, StringComparison.Ordinal)).Select(o => o.Text));   // rien de perdu
            Assert.True(view.Options.Any(o => o.Text == P + "depuis"), npc + " : " + view.Node);
            Assert.Equal(DialogueRefusal.None, g.A.World.Choose(view.Options.Single(o => o.Text == P + "depuis").Index, out DialogueView? next, out _));
            Assert.Equal(P + ((key == "aldric" || key == "thibaut") && key == witness ? key + ".temoin" : key), next!.Text);
            Assert.Equal(P + "partir", Assert.Single(next.Options).Text);
        }
    }

    /// <summary>
    /// Relecture indépendante de la PR #438 : personne ne raconte l'après pendant la fête elle-même, quelles que soient les quêtes du joueur ; Mathurin
    /// y propose encore ses peaux, puis retrouve la réponse le lendemain.
    /// </summary>
    [Fact]
    public void Pendant_la_fete_personne_ne_raconte_l_apres()
    {
        SavedCharacter toasted = Wed(Day.Value, "thibaut", F + "fete.toast");
        foreach (SavedCharacter hero in new[] { toasted, Later(toasted) })
            foreach (int minute in new[] { 17 * 60, 22 * 60 })
                foreach ((string npc, string _) in Folk)
                    Assert.DoesNotContain(new Game(_folder, hero).At(npc, Day.Value, minute).Open(npc).Options, o => o.Text == P + "depuis");
        DialogueView feast = new Game(_folder, toasted).At(Mathurin, Day.Value, 17 * 60).Open(Mathurin);
        Assert.Equal("v3256_accueil_fete", feast.Node);
        Assert.Contains(feast.Options, o => o.Text == "text.aubergiste.accueil.accepter");
        DialogueView after = new Game(_folder, toasted).At(Mathurin, Day.Value + 1, 10 * 60).Open(Mathurin);
        Assert.Equal("accueil", after.Node);
        Assert.Contains(after.Options, o => o.Text == P + "depuis");
        // Le même accueil, à cette réponse près.
        Dialogue d = Story.Dialogue("dialogue.aubergiste");
        DialogueNode usual = d.Node("accueil"), party = d.Node("v3256_accueil_fete");
        Assert.Equal(usual.Choices.Where(c => c.Text != P + "depuis").Select(c => (c.Text, c.Next)), party.Choices.Select(c => (c.Text, c.Next)));
        Assert.Equal((usual.Text, string.Join("|", usual.Lines.Select(l => l.Text))), (party.Text, string.Join("|", party.Lines.Select(l => l.Text))));
    }

    /// <summary>Aucune entrée nouvelle, donc rien de caché : les réponses s'ajoutent, sans effet, à des accueils qui gardent les leurs ; bornes tenues.</summary>
    [Fact]
    public void Aucune_entree_nouvelle_aucune_reponse_a_effet_bornes_tenues()
    {
        Assert.DoesNotContain(Story.Dialogues.SelectMany(d => d.Entries), e => e.Node == "v3256_noces");
        Assert.Equal((31, 32), (Story.Dialogue("dialogue.capitaine").Entries.Count, Story.Dialogue("dialogue.gaspard").Entries.Count));
        var asks = Story.Dialogues.SelectMany(d => d.Nodes.SelectMany(n => n.Choices.Select(c => (d, n, c)))).Where(x => x.c.Text.StartsWith(P, StringComparison.Ordinal)).ToList();
        Assert.Equal(12, asks.Where(x => x.c.Text == P + "depuis").Select(x => x.d.Id).Distinct().Count());
        Assert.All(asks, x => Assert.Empty(x.c.Effects));
        Assert.All(asks.Where(x => x.n.Id != "v3256_noces"), x =>
        {
            Assert.Equal(Married, Assert.Single(x.c.Conditions).Id);
            Assert.InRange(x.n.Choices.Count, 1, 8);
        });
        // Une réplique d'après ne se pose que sur un accueil sans offre ni étape de quête, ni concours.
        foreach (Dialogue d in Story.Dialogues)
            foreach (DialogueNode n in d.Nodes.Where(n => n.Id != "v3256_noces" && n.Lines.Any(l => l.Text.StartsWith(P, StringComparison.Ordinal))))
                Assert.DoesNotContain(d.Entries.Where(e => e.Node == n.Id).SelectMany(e => e.Conditions),
                    c => c.Kind is ConditionKind.QuestNotStarted or ConditionKind.QuestActive or ConditionKind.QuestAt or ConditionKind.QuestReward or ConditionKind.ContestOpen);
    }

    // --- Avertissement de course héroïque -----------------------------------------------------------------------------------------------------

    [Fact]
    public void Course_heroique_en_cours_le_joueur_est_prevenu_jamais_empeche()
    {
        SavedCharacter hero = Hero(facts: Prepared.Append(F + "temoin.thibaut"), step: "jour", held: Held(20), pieces: true);
        SavedCharacter running = hero.WithHeroic(SavedHeroic.Empty.WithRun(new SavedHeroicRun("chapelle", "sans_soins", 40)));
        const int vows = 14 * 60 + 20;
        Game g = new Game(_folder, hero).At(Anselme, Day.Value, vows);
        DialogueView plain = g.Open(Anselme);
        Assert.Equal("v3254_voeux", plain.Node);
        Assert.False(g.A.CeremonyDuringRun);
        Assert.Equal(g.A.Text(plain.Text), g.A.DialogueText);

        g = new Game(_folder, running).At(Anselme, Day.Value, vows);
        DialogueView warned = g.Open(Anselme);
        Assert.True(g.A.CeremonyDuringRun);
        Assert.Equal(g.A.Text(plain.Text) + "\n" + g.A.Text(AdventureSession.CeremonyRunText), g.A.DialogueText);
        Assert.True(g.A.DialogueTextTaller);
        Assert.Equal(plain.Options.Select(o => o.Text), warned.Options.Select(o => o.Text));   // les mêmes réponses
        long ticks = g.A.World.HeroicTicks;
        Assert.Equal(DialogueRefusal.None, g.A.World.Choose(warned.Options.Single(o => o.Text == "text.v3254.voeux.ouvrir.oui").Index, out DialogueView? next, out _));
        Assert.Equal("v3254_cortege", next!.Node);   // la cérémonie commence
        Assert.False(g.A.CeremonyDuringRun);         // dit une fois, pas à chaque réplique
        g.A.Advance(1);
        Assert.True(g.A.World.HeroicTicks > ticks);  // et le chrono continue
        Assert.Equal("chapelle", g.A.World.HeroicRun!.Dungeon);
        // À une autre heure, ou devant un autre : pas un mot.
        g = new Game(_folder, running).At(Anselme, Day.Value, 11 * 60);
        g.Open(Anselme);
        Assert.False(g.A.CeremonyDuringRun);
        g = new Game(_folder, running).At(Him, Day.Value, vows);
        g.Open(Him);
        Assert.False(g.A.CeremonyDuringRun);
    }

    // --- Place, Chronique ---------------------------------------------------------------------------------------------------------------------

    private static ChronicleLoadResult Read(Action<JsonObject> edit)
    {
        JsonObject root = JsonNode.Parse(File.ReadAllText(ChronicleJsonReader.PathIn(DataDirectory)))!.AsObject();
        edit(root);
        return ChronicleJsonReader.Read(root.ToJsonString(), new[] { V3242TestData.Vallons() }, V11TestData.Texts, Story, V317CollectionsTests.Catalog);
    }

    [Fact]
    public void Le_banc_et_les_fers_attendent_la_fin_de_la_fete_puis_restent()
    {
        ChronicleBook book = Read(_ => { }).Book!;
        string[] Shown(string? festival, params string[] facts) => ChronicleRules.MarksShown(book, "zone.vallons", facts.Contains, _ => false, festival).Select(m => m.Id).ToArray();
        Assert.Empty(Shown(null, F + "fers"));                          // pas mariés : rien
        Assert.Empty(Shown(Feast, Married, F + "fers"));                // la fête a son propre décor
        Assert.Equal(new[] { "banc_des_noces" }, Shown(null, Married));
        Assert.Equal(new[] { "banc_des_noces", "fers_de_la_guilde" }, Shown(null, Married, F + "fers"));
        Assert.Equal(new[] { "banc_des_noces" }, Shown("festival.marche", Married));   // une autre fête ne les cache pas
        Assert.Equal((ChronicleMarkLook.WeddingBench, ChronicleMarkLook.Horseshoes), (book.Marks[^2].Look, book.Marks[^1].Look));
        // En jeu : le soir de la noce, puis le lendemain.
        long day = Day.Value;
        int Here(long d)
        {
            Game g = new Game(_folder, Wed(day, "thibaut", F + "fers")).At("npc.veuve", d, 18 * 60);
            Assert.Equal(d == day, g.A.World.Festival?.Id == Feast);
            return g.A.ChronicleMarks.Count(m => m.Id is "banc_des_noces" or "fers_de_la_guilde");
        }
        Assert.Equal((0, 2, 2), (Here(day), Here(day + 1), Here(day + 200)));
    }

    [Fact]
    public void Le_banc_a_sa_place_loin_des_murs_des_portes_des_etals_et_des_gens()
    {
        ChronicleBook book = Read(_ => { }).Book!;
        ChronicleMark bench = book.Marks.Single(m => m.Id == "banc_des_noces");
        (double X, double Z) at = (bench.At.X.Raw / 1e4, bench.At.Z.Raw / 1e4);
        Assert.True(EchoppesTestData.ObstacleDistance(at) >= 1.2, "murs : " + EchoppesTestData.ObstacleDistance(at));
        foreach ((string npc, double x, double z) in EchoppesTestData.NpcPlaces()) Assert.True(EchoppesTestData.Distance(at, (x, z)) >= 1.5, npc);
        foreach (Festival f in Story.Festivals)
            foreach (FestivalGuest g in f.Guests) Assert.True(EchoppesTestData.Distance(at, (g.Position.X.Raw / 1e4, g.Position.Z.Raw / 1e4)) >= 1.2, f.Id + " / " + g.Npc);
        foreach (var d in EchoppesTestData.Vallons.Value.Doors) Assert.True(EchoppesTestData.Distance(at, (d.Position.X.Raw / 1e4, d.Position.Z.Raw / 1e4)) >= 3, d.Id);
        foreach (var s in EchoppesTestData.Book.Value.Stalls) Assert.True(EchoppesTestData.Distance(at, (s.At.X.Raw / 1e4, s.At.Z.Raw / 1e4)) >= 3, s.Id);
        Assert.True(EchoppesTestData.Distance(at, (book.Board.At.X.Raw / 1e4, book.Board.At.Z.Raw / 1e4)) >= 3);
        // Les fers : contre la façade, au-dessus de la porte de la guilde.
        ChronicleMark iron = book.Marks.Single(m => m.Id == "fers_de_la_guilde");
        Assert.Contains(EchoppesTestData.Vallons.Value.Doors, d => d.Position.X == iron.At.X && Math.Abs(d.Position.Z.Raw - iron.At.Z.Raw) < 10_000);
        Assert.Equal((WeddingLooks.GuildX, WeddingLooks.GuildZ), (iron.At.X.Raw / 1e4, iron.At.Z.Raw / 1e4));   // là où ils étaient le jour des noces
    }

    [Fact]
    public void Chronique_version_3_les_versions_d_avant_se_lisent_encore()
    {
        ChronicleBook book = Read(_ => { }).Book!;
        Assert.Equal((3, 3, "0.4.0-provisoire"), (book.SchemaVersion, ChronicleValidator.CurrentSchemaVersion, book.ContentVersion));
        Assert.Equal((Married, P + "chronique.noces"), (book.Entry("noces")!.Fact, book.Entry("noces")!.Text));
        MiniJsonSchema schema = MiniJsonSchema.Load(Path.Combine(AppContext.BaseDirectory, "data", "schemas", "chronicle.schema.json"));
        bool Schema(Action<JsonObject> edit)
        {
            JsonObject root = JsonNode.Parse(File.ReadAllText(ChronicleJsonReader.PathIn(DataDirectory)))!.AsObject();
            edit(root);
            return schema.IsValid(JsonDocument.Parse(root.ToJsonString()).RootElement);
        }
        static JsonArray Marks(JsonObject r) => r["data"]!["marks"]!.AsArray();
        static void Old(JsonObject r)
        {
            r["schemaVersion"] = 2;
            Marks(r).RemoveAt(Marks(r).Count - 1);
            Marks(r).RemoveAt(Marks(r).Count - 1);
        }
        void Refused(Action<JsonObject> edit, string path, ValidationCode code, bool schemaToo = true)
        {
            ChronicleLoadResult r = Read(edit);
            Assert.True(!r.IsValid && r.Report.Errors.Any(e => e.Path == path && e.Code == code), path + " : " + r.Report);
            if (schemaToo) Assert.False(Schema(edit), path);
        }
        Assert.True(Schema(_ => { }));
        Assert.True(Schema(Old));
        Assert.Equal((2, 3), (Read(Old).Book!.SchemaVersion, Read(Old).Book!.Marks.Count));
        Refused(r => { Old(r); Marks(r)[0]!["look"] = "wedding_bench"; }, "$.data.marks[0].look", ValidationCode.InvalidValue);
        Refused(r => { Old(r); Marks(r)[0]!["notFestival"] = Feast; }, "$.data.marks[0].notFestival", ValidationCode.UnknownField);
        Refused(r => Marks(r)[3]!["notFestival"] = "noces", "$.data.marks[3].notFestival", ValidationCode.InvalidValue);
        Refused(r => Marks(r)[3]!["notFestival"] = "festival.inconnue", "$.data.marks[3].notFestival", ValidationCode.UnknownReference, false);
        Refused(r => Marks(r)[3]!["look"] = "statue", "$.data.marks[3].look", ValidationCode.InvalidValue);
        Assert.False(Read(r => r["schemaVersion"] = 4).IsValid);
        Assert.False(Schema(r => r["schemaVersion"] = 4));
    }

    // --- Récompenses --------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Titre_meuble_et_hauts_faits_sans_aucune_puissance()
    {
        CollectionsBook c = V317CollectionsTests.Catalog;
        Exploit wedding = c.ExploitById(Wedding)!, hands = c.ExploitById(Hands)!;
        Assert.Equal((Title, null, 0, Bench), (wedding.Reward!.Title, wedding.Reward.Look, wedding.Reward.Slots, wedding.Reward.Piece));
        Assert.Null(hands.Reward);   // des points, rien d'autre
        Assert.Equal((25, 25, true, true), (wedding.Points, hands.Points, wedding.Hidden, hands.Hidden));
        Assert.Equal("Témoin des noces", V11TestData.Texts.Get(c.Title(Title)!.Name));
        Assert.True(ItemsCatalog.TryGetItem(Bench, out var item));
        Assert.Equal(("Banc des noces", 1), (item!.Name, item.Stack));
        Assert.Null(item.Slot);
        JsonObject home = JsonNode.Parse(File.ReadAllText(HomeJsonReader.PathIn(DataDirectory)))!.AsObject();
        JsonObject piece = home["data"]!["furniture"]!.AsArray().Select(f => f!.AsObject()).Single(f => (string?)f["item"] == Bench);
        Assert.Equal("decor", piece["use"]!.GetValue<string>());
        Assert.Equal(LotCModels.ForItem("item.meuble_banc"), LotCModels.ForItem(Bench));   // le modèle du banc, déjà dans le jeu
        Assert.DoesNotContain(Bench, File.ReadAllText(Path.Combine(DataDirectory, "world", "merchants.json")), StringComparison.Ordinal);   // il ne s'achète pas
    }

    [Fact]
    public void Mariage_celebre_le_titre_le_banc_et_la_chronique_une_seule_fois()
    {
        Game g = new Game(_folder, Wed()).At("npc.veuve", 21, 10 * 60);
        g.A.Advance(3);
        for (int i = 0; i < 2; i++)
        {
            WorldSession w = g.A.World;
            Assert.Contains(Wedding, w.CollectionsState.Exploits);
            Assert.DoesNotContain(Hands, w.CollectionsState.Exploits);
            Assert.Contains(Title, w.CollectionTitles);
            Assert.Equal(1, w.Inventory.Count(Bench));
            Assert.Single(g.Keep().Chronicle.Entries, e => e.Id == "noces");
            g.At("npc.veuve", 22, 10 * 60);   // rechargée : rien ne double
            g.A.Advance(3);
        }
        // Sans mariage : rien.
        g = new Game(_folder, Waiting()).At("npc.veuve", 21, 10 * 60);
        g.A.Advance(3);
        Assert.DoesNotContain(Wedding, g.A.World.CollectionsState.Exploits);
        Assert.Equal(0, g.A.World.Inventory.Count(Bench));
        Assert.DoesNotContain(g.Keep().Chronicle.Entries, e => e.Id == "noces");
    }

    [Fact]
    public void Sac_plein_le_banc_attend_sans_rien_perdre_ni_doubler()
    {
        ItemStack[] full = Enumerable.Range(0, ItemsCatalog.InventorySize).Select(_ => new ItemStack("item.gambison", 1)).ToArray();
        Game g = new Game(_folder, Wed().WithItems(full, new Dictionary<string, string>())).At("npc.veuve", 21, 10 * 60);
        g.A.Advance(3);
        WorldSession w = g.A.World;
        Assert.DoesNotContain(Wedding, w.CollectionsState.Exploits);
        Assert.DoesNotContain(Title, w.CollectionTitles);
        Assert.Equal(InventoryRefusal.None, w.Inventory.RemoveAt(0, out _));
        for (int i = 0; i < WorldSession.CollectionsCheckTicks; i++) w.Step();   // une place : tout arrive ensemble
        Assert.Contains(Wedding, w.CollectionsState.Exploits);
        Assert.Contains(Title, w.CollectionTitles);
        Assert.Equal(1, w.Inventory.Count(Bench));
    }

    [Fact]
    public void Les_sept_mains_il_faut_les_sept()
    {
        Assert.Equal(Pieces.Select(p => F + p + ".main"), V317CollectionsTests.Catalog.ExploitById(Hands)!.When.Facts);
        foreach (int made in new[] { 6, 7 })
        {
            string[] facts = Pieces.Select(p => F + p).Concat(Pieces.Take(made).Select(p => F + p + ".main")).Except(Prepared).ToArray();
            Game g = new Game(_folder, Wed(8, "aldric", facts)).At("npc.veuve", 21, 10 * 60);
            g.A.Advance(3);
            Assert.Equal(made == 7, g.A.World.CollectionsState.Exploits.Contains(Hands));
        }
    }

    // --- Textes, lieux d'essai ----------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Textes_courts_dans_le_style_du_jeu_et_tous_employes()
    {
        string data = string.Concat(new[] { "story", "chronicle", "collections" }.Select(f => File.ReadAllText(Path.Combine(DataDirectory, "world", f + ".json"))));
        string[] forbidden = { "ok", "super", "cool", "stress", "timing", "bug", "mec", "en fait", "kilomètre", "minute", "seconde" };
        List<string> keys = V11TestData.Texts.Entries.Keys.Where(k => k.StartsWith(P, StringComparison.Ordinal)).ToList();
        Assert.Equal(34, keys.Count);
        foreach (string key in keys)
        {
            string text = V11TestData.Texts.Get(key);
            if (key != AdventureSession.CeremonyRunText) Assert.Contains("\"" + key + "\"", data, StringComparison.Ordinal);
            Assert.InRange(text.Length, 5, 260);
            Assert.DoesNotContain("...", text, StringComparison.Ordinal);
            Assert.DoesNotContain("’", text, StringComparison.Ordinal);
            Assert.Equal(text.Count(c => c == '«'), text.Count(c => c == '»'));
            string words = " " + new string(text.ToLowerInvariant().Select(c => char.IsLetter(c) ? c : ' ').ToArray()) + " ";
            Assert.All(forbidden, w => Assert.DoesNotContain(" " + w + " ", words, StringComparison.Ordinal));
        }
    }

    [Theory]
    [InlineData(EssaiSave.WeddingRunPlace, Anselme, "text.v3254.voeux.ouvrir")]
    [InlineData(EssaiSave.WeddingMorrowPlace, Her, P + "brunehilde.midi")]
    public void Chaque_scene_a_son_lieu_d_essai(string place, string npc, string text)
    {
        string path = Path.Combine(_folder, place + ".json");
        File.WriteAllText(path, EssaiSave.Build(DataDirectory, Scenarios, place).Text, new UTF8Encoding(false));
        AdventureSession a = AdventureSession.Load(DataDirectory, Scenarios, path);
        a.Advance(0.1);
        Assert.Equal(npc, a.NpcInReach?.Id);
        Assert.Equal(DialogueRefusal.None, a.World.Talk(npc, out DialogueView? view));
        Assert.Equal(text, view!.Text);
        Assert.Contains(place, EssaiSave.Usage, StringComparison.Ordinal);
        if (place == EssaiSave.WeddingRunPlace) { Assert.True(a.CeremonyDuringRun); return; }
        a.World.Narrative!.Close();
        a.Advance(3);
        Assert.Contains(Title, a.World.CollectionTitles);
        Assert.Equal(1, a.World.Inventory.Count(Bench));
        Assert.Equal("taverne", a.World.NpcActivity(Story.Npc(Him)));
        Assert.True(a.World.Narrative!.IsDone(EssaiSave.WeddingQuest));
    }
}
