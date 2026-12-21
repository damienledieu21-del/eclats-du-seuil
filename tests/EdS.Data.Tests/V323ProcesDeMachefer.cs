using System.Text.Json.Nodes;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23 (suite de Mâchefer livré) : « Le procès de Mâchefer ». Mâchefer, livré au capitaine au chapitre 4, attend son procès dans la cage de
/// la garde (PNJ présent sous conditions, histoire en schéma 18) ; il ne parle qu'à l'Éveillé : un marché (la cache de la bande et la lettre
/// des Rassembleurs contre l'exil) ou non ; Thibaut et la cache, la bourse des fermes rendue à maître Josse, la lettre au capitaine, puis le
/// verdict : l'exil (parole tenue), la carrière malgré le marché, ou la carrière sans marché. Le reflet de Mâchefer, dans l'Envers, s'en
/// souvient (répliques du capitaine).
/// </summary>
public partial class V257QuetesTests
{
    private const string Proces = "quest.v323.proces_de_machefer";
    private const string T = "text.v323.machefer.";

    private static Partie Livre(int level = 18) => new(HeroAt(level,
        new[] { "fact.met.capitaine", "fact.ch4.chef.livre", "fact.ch4.chef.decide", "fact.ch4.capitaine.chef", "fact.met.thibaut", "fact.met.doyen" },
        new[] { "quest.tour_et_camp", "quest.tour_silencieuse", "quest.premier_contrat", "quest.v257.sous_les_paves" }));

    [Fact]
    public void Mechefer_n_est_dans_la_cage_que_livre_et_jusqu_au_verdict()
    {
        StoryBook book = Story.Value;
        Npc machefer = book.Npc("npc.machefer");
        Assert.Equal(2, machefer.Present.Count);
        // Abattu au chapitre 4 : pas de cage, pas de procès.
        var abattu = new Partie(HeroAt(20, new[] { "fact.ch4.chef.abattu", "fact.ch4.chef.decide" }, new[] { "quest.tour_et_camp" }));
        abattu.Open("zone.vallons");
        Assert.True(abattu.W.NpcAway(machefer));
        Assert.NotEqual(DialogueRefusal.None, abattu.W.Talk("npc.machefer", out _));
        // Livré : dans la cage.
        Partie p = Livre();
        p.Open("zone.vallons");
        Assert.False(p.W.NpcAway(machefer));
        Assert.Equal("v323_cage", p.NodeOf("npc.machefer"));
    }

    [Theory]
    [InlineData("exil")]
    [InlineData("parjure")]
    [InlineData("carriere")]
    public void Le_proces_de_Machefer_de_bout_en_bout(string verdict)
    {
        Partie p = Livre();
        Assert.Equal("v323_offre", p.NodeOf("npc.capitaine"));
        p.Talk("npc.capitaine", "v323_offre", T + "capitaine.offre.accepter");
        Assert.Equal("geole", p.Step(Proces));
        bool deal = verdict != "carriere";
        p.Talk("npc.machefer", "v323_marche", T + "marche.qui", deal ? T + "marche.accepter" : T + "marche.refuser");
        Assert.Equal(deal, p.W.Narrative!.Knows("fact.v323.machefer.marche"));
        Assert.Equal(!deal, p.W.Narrative.Knows("fact.v323.machefer.sans_marche"));
        Assert.Equal("cache", p.Step(Proces));
        Assert.Equal(deal ? "v323_attente_marche" : "v323_attente_refus", p.NodeOf("npc.machefer"));
        // Thibaut et la pierre fendue : la bourse, la lettre, la découverte.
        DialogueView cache = p.View("npc.thibaut");
        Assert.Equal("v323_cache", cache.Node);
        Assert.Equal(deal, Says(cache, T + "thibaut.cache"));
        p.Ticks();   // lui parler suffit (objectif « talk »)
        Assert.Equal("bourse", p.Step(Proces));
        Assert.Equal(1, p.W.Inventory.Count("item.v323.bourse_des_fermes"));
        Assert.Equal(1, p.W.Inventory.Count("item.v323.lettre_au_sceau"));
        Assert.Contains("discovery.v323.cache_de_machefer", DiscoveriesOf(p));
        long villagers = p.W.Narrative.Reputation("villagers");
        Assert.Equal("v323_bourse", p.NodeOf("npc.doyen"));
        Assert.Equal(DialogueRefusal.None, Deliver(p.W, "npc.doyen"));
        p.W.Narrative!.Close();
        p.Ticks();
        Assert.Equal("lettre", p.Step(Proces));
        Assert.Equal(0, p.W.Inventory.Count("item.v323.bourse_des_fermes"));
        Assert.Equal(villagers + 30, p.W.Narrative.Reputation("villagers"));
        Assert.Equal("v323_lettre", p.NodeOf("npc.capitaine"));
        Assert.Equal(DialogueRefusal.None, Deliver(p.W, "npc.capitaine"));
        p.W.Narrative!.Close();
        p.Ticks();
        Assert.Equal("verdict", p.Step(Proces));
        Assert.Equal(0, p.W.Inventory.Count("item.v323.lettre_au_sceau"));
        DialogueView v = p.View("npc.capitaine");
        Assert.Equal("v323_verdict", v.Node);
        // Les réponses suivent le marché : l'exil et la carrière malgré lui avec, la carrière seule sans.
        var answers = v.Options.Select(o => o.Text).ToList();
        Assert.Equal(deal, answers.Contains(T + "verdict.exil"));
        Assert.Equal(deal, answers.Contains(T + "verdict.parjure"));
        Assert.Equal(!deal, answers.Contains(T + "verdict.carriere"));
        long guard = p.W.Narrative.Reputation("guard"), bandits = p.W.Narrative.Reputation("bandits");
        long money = p.W.Money;
        p.Talk("npc.capitaine", "v323_verdict", T + "verdict." + verdict);
        Assert.True(p.Done(Proces));
        Assert.True(p.W.Narrative.Knows("fact.v323.machefer." + verdict));
        Assert.True(p.W.Narrative.Knows("fact.v323.machefer.verdict"));
        Assert.Equal(1, p.W.Inventory.Count("item.v323.piece_d_ambre"));
        Assert.Equal(money + 500, p.W.Money);
        // La réputation suit le verdict (les factions liées bougent aussi : on ne vérifie que le sens).
        long g = p.W.Narrative.Reputation("guard"), b = p.W.Narrative.Reputation("bandits");
        if (verdict == "exil") Assert.True(b > bandits && g < guard + 20, $"{guard}→{g}, {bandits}→{b}");
        if (verdict == "parjure") Assert.True(g > guard + 20 && b < bandits, $"{guard}→{g}, {bandits}→{b}");
        if (verdict == "carriere") Assert.True(g > guard + 20 && b <= bandits, $"{guard}→{g}, {bandits}→{b}");
        // Après le verdict, la cage est vide ; le capitaine parle du reflet selon le verdict.
        p.Open("zone.vallons");
        Assert.True(p.W.NpcAway(Story.Value.Npc("npc.machefer")));
        Assert.NotEqual(DialogueRefusal.None, p.W.Talk("npc.machefer", out _));
        p.Level(25);
        DialogueView reflet = p.View("npc.capitaine");
        Assert.Equal("v257_machefer_offre", reflet.Node);
        Assert.True(Says(reflet, T + "reflet." + verdict), reflet.Text);
        Assert.False(p.W.Narrative.IsOpen(Proces));
    }

    [Fact]
    public void Le_proces_ne_s_ouvre_qu_au_niveau_18_apres_le_chapitre_4()
    {
        Partie p = Livre(17);
        Assert.NotEqual("v323_offre", p.NodeOf("npc.capitaine"));
        p.Level(18);
        Assert.Equal("v323_offre", p.NodeOf("npc.capitaine"));
    }

    [Fact]
    public void Present_des_PNJ_seulement_en_schema_18()
    {
        Assert.Equal((20, 17), (StoryValidator.CurrentSchemaVersion, StoryValidator.Schema17));   // V3.24.7 : 20 ; V3.24.6b : 19
        // En version 17, « present » est refusé avec son chemin.
        StoryLoadResult v17 = ReadWith(_ => { }, 17);
        Assert.Null(v17.Story);
        Assert.Contains(v17.Report.Errors, e => e.Path.EndsWith(".present", StringComparison.Ordinal));
        // Sans elle (ni les quêtes ajoutées depuis), la version 17 reste lue.
        StoryLoadResult ok = ReadWith(Strip, 17);
        Assert.True(ok.Story != null, ok.Report.ToString());
        // Conditions vides : refusées.
        StoryLoadResult empty = ReadWith(d => d["npcs"]!.AsArray().First(n => (string)n!["id"]! == "npc.machefer")!["present"] = new JsonArray());
        Assert.Contains(empty.Report.Errors, e => e.Path.EndsWith(".present", StringComparison.Ordinal));
    }

    private static IEnumerable<string> DiscoveriesOf(Partie p) => p.W.Narrative!.Discoveries;

    /// <summary>
    /// Relecture indépendante de la PR #369 : pendant le procès, l'attente du capitaine ne masque ni ses offres de quêtes ni l'attente du
    /// Reflet ; la bourse remise au doyen ne passe pas avant le merci du muret.
    /// </summary>
    [Fact]
    public void Proces_attente_du_capitaine_apres_ses_offres_et_bourse_apres_le_merci_du_doyen()
    {
        StoryBook book = Story.Value;
        List<string> captain = book.Dialogue("dialogue.capitaine").Entries.Select(e => e.Node).ToList();
        int wait = captain.IndexOf("v323_attente");
        foreach (string other in new[] { "v257_machefer_attente", "v257_egouts_attente", "ch4_tour", "ch1_contrat", "v257_machefer_offre", "v257_egouts_offre", "v27_capitaine_offre" })
            Assert.True(captain.IndexOf(other) < wait, other);
        Assert.True(captain.IndexOf("v323_lettre") < wait && captain.IndexOf("v323_verdict") < wait);   // ses propres étapes restent devant
        List<string> dean = book.Dialogue("dialogue.doyen").Entries.Select(e => e.Node).ToList();
        Assert.True(dean.IndexOf("v27_doyen_merci") < dean.IndexOf("v323_bourse"));
    }
}
