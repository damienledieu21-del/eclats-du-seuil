using EdS.Data.Chronicle;
using EdS.Data.Json;
using EdS.Data.Rebuilds;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.Data.Zones;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.24.2 (« Les Vallons se souviennent de toi », décision de Damien du 19 décembre 2026) : conséquences durables du procès de Mâchefer
/// dans une partie (l'exil : la tour du hameau se relève seule, un palier par jour, avec son guetteur ; jugé : la revanche de la bande, la
/// chaîne « La revanche de la bande » chez maître Josse jusqu'à Brisaille, son lieutenant), et la chronique du
/// Bourg tenue pendant le jeu (rebâtie sans jours pour une partie d'avant, datée ensuite, gardée dans la sauvegarde).
/// </summary>
public partial class V257QuetesTests
{
    private const string Revanche = "quest.v3242.revanche_de_la_bande";
    private const string Tv = "text.v3242.";

    private static readonly Lazy<RebuildBook> Rebuilds = new(() =>
        RebuildJsonReader.ReadFile(RebuildJsonReader.PathIn(DataDirectory), Zone(), ItemsCatalog, Story.Value).Book!);

    private static readonly Lazy<ChronicleBook> Chronicle = new(() =>
    {
        ChronicleLoadResult r = ChronicleJsonReader.ReadFile(ChronicleJsonReader.PathIn(DataDirectory), new[] { Zone() }, Texts, Story.Value);
        Assert.True(r.IsValid, r.Report.ToString());
        return r.Book!;
    });

    private static readonly string[] Juge = { "fact.v323.machefer.verdict", "fact.v323.machefer.parjure", "fact.v323.machefer.marche", "fact.ch4.chef.livre", "fact.met.doyen" };
    private static readonly string[] Exile = { "fact.v323.machefer.verdict", "fact.v323.machefer.exil", "fact.v323.machefer.marche", "fact.ch4.chef.livre", "fact.met.doyen" };
    private static readonly string[] ApresProces = { "quest.tour_et_camp", "quest.v323.proces_de_machefer" };

    /// <summary>Ouvre les Vallons au midi du jour <paramref name="day"/> avec les chantiers et la chronique en jeu.</summary>
    private static WorldSession Monde(SavedCharacter hero, long day)
    {
        var p = new Partie(hero, NoonOf(day));
        WorldSession w = p.Open(Vallons);
        w.UseRebuilds(Rebuilds.Value);
        w.UseChronicle(Chronicle.Value);
        for (int i = 0; i < 3; i++) w.Step();
        return w;
    }

    private static SavedCharacter Reprise(WorldSession w) => SaveJsonReader.Read(SaveJsonReader.Write(w.Save())).Save!.Character!;

    [Fact]
    public void Exil_la_tour_du_hameau_se_releve_seule_avec_son_guetteur()
    {
        Npc guetteur = Story.Value.Npc("npc.v3242.guetteur_hameau");
        // Jugé : le chantier reste fermé (ni échafaudage, ni apport).
        WorldSession juge = Monde(HeroAt(20, Juge, ApresProces), 10);
        Assert.False(juge.RebuildOpen("tour_du_hameau"));
        Assert.Null(juge.RebuildState.Of("tour_du_hameau"));
        Assert.Equal(RebuildRefusal.NotOpen, juge.GiveToRebuild("tour_du_hameau", "or", out long given, out _));
        Assert.Equal(0, given);
        Assert.True(juge.NpcAway(guetteur));
        // Exil : ouvert dès le premier tick, à vide (échafaudages), compté de ce jour.
        WorldSession w = Monde(HeroAt(20, Exile, ApresProces), 10);
        Assert.True(w.RebuildOpen("tour_du_hameau"));
        Assert.Equal(RebuildPhase.Building, w.RebuildPhaseOf("tour_du_hameau"));
        Assert.Equal((0, 10L), (w.RebuildState.Of("tour_du_hameau")!.Stage, w.RebuildState.Of("tour_du_hameau")!.Since!.Value));
        Assert.True(w.Narrative!.Knows("fact.rebuild.tour_du_hameau.started"));
        Assert.True(w.NpcAway(guetteur));
        // Le lendemain : un palier, sans rien apporter ; trois jours plus tard : la tour est debout, le guetteur y veille.
        SavedCharacter hero = Reprise(w);
        WorldSession next = Monde(hero, 11);
        Assert.Equal(1, next.RebuildState.Of("tour_du_hameau")!.Stage);
        Assert.True(next.Narrative!.Knows("fact.rebuild.tour_du_hameau.fondations"));
        WorldSession later = Monde(Reprise(next), 14);
        Assert.Equal(RebuildPhase.Rebuilt, later.RebuildPhaseOf("tour_du_hameau"));
        Assert.True(later.Narrative!.Knows("fact.rebuild.tour_du_hameau.done"));
        Assert.False(later.NpcAway(guetteur));
        // La chronique le retient, datée du jour où le hameau a fini.
        Assert.Contains(later.ChronicleState.Entries, e => e.Id == "tour_du_hameau" && e.Day == 14);
    }

    /// <summary>
    /// Relecture indépendante de la PR #403 : un chantier qui avance seul, ouvert par le dernier palier d'un autre placé plus bas dans le
    /// catalogue, s'ouvre au même tick (sans attendre le lendemain).
    /// </summary>
    [Fact]
    public void Chantier_ouvert_par_un_autre_au_meme_tick()
    {
        var root = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(RebuildJsonReader.PathIn(DataDirectory)))!.AsObject();
        root["data"]!["sites"]!.AsArray().Insert(0, System.Text.Json.Nodes.JsonNode.Parse("""
            {"id": "carriere_bis", "place": "carriere", "margin": 5, "opensWith": "fact.rebuild.tour_du_hameau.done", "selfDays": 2,
             "stages": [{"id": "deblaiement", "needs": [{"id": "or", "coins": 100}]}]}
            """));
        RebuildLoadResult read = RebuildJsonReader.Read(root.ToJsonString(), Zone(), ItemsCatalog, Story.Value);
        Assert.True(read.IsValid, read.Report.ToString());
        WorldSession Open(SavedCharacter hero, long day)
        {
            var p = new Partie(hero, NoonOf(day));
            WorldSession w = p.Open(Vallons);
            w.UseRebuilds(read.Book);
            w.Step();
            return w;
        }
        WorldSession first = Open(HeroAt(20, Exile, ApresProces), 10);
        Assert.Null(first.RebuildState.Of("carriere_bis"));
        WorldSession later = Open(Reprise(first), 14);   // la tour finit ce jour-là : le chantier qu'elle ouvre aussi, au même tick
        Assert.True(later.Narrative!.Knows("fact.rebuild.tour_du_hameau.done"));
        Assert.Equal(14L, later.RebuildState.Of("carriere_bis")!.Since!.Value);
        Assert.True(later.Narrative.Knows("fact.rebuild.carriere_bis.started"));
    }

    [Fact]
    public void Juge_la_revanche_de_la_bande_n_a_lieu_qu_apres_le_verdict_et_jusqu_a_Brisaille()
    {
        WorldEventDefinition revanche = Zone().Events.Single(e => e.Id == "revanche_de_la_bande");
        Assert.False(Monde(HeroAt(20, Array.Empty<string>(), new[] { "quest.tour_et_camp" }), 3).EventAllowed(revanche));
        Assert.False(Monde(HeroAt(20, Exile, ApresProces), 3).EventAllowed(revanche));
        WorldSession juge = Monde(HeroAt(20, Juge, ApresProces), 3);
        Assert.True(juge.EventAllowed(revanche));
        Assert.True(juge.KnowsEventFact(revanche.StrongerFact!));   // parjure : « il a dit ton nom », la bande frappe plus fort
        Assert.False(Monde(HeroAt(20, Juge.Append("fact.rare.brisaille.vaincu").ToArray(), ApresProces), 3).EventAllowed(revanche));
        // L'attaque du hameau ordinaire ne dépend d'aucun fait.
        Assert.True(juge.EventAllowed(Zone().Events.Single(e => e.Id == "attaque_hameau")));
    }

    /// <summary>
    /// Revue Codex de la PR #403 : Brisaille vaincu entre l'annonce de la revanche et son départ : l'attaque n'a pas lieu (réglée sans
    /// issue : ni assaillant, ni pillage) ; sans cela, elle part à son heure.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Brisaille_vaincu_entre_l_annonce_et_le_depart_aucune_attaque(bool vaincu)
    {
        ZoneDefinition zone = Zone();
        WorldEventDefinition revanche = zone.EventOf("revanche_de_la_bande")!;
        EventOccurrence o = WorldEventSchedule.Next(zone.Id, zone.Id, revanche, 1440)!;
        var clock = new WorldClock(50);
        WorldSession w = V25EvenementsTests.Session(zone, WorldEventSchedule.TickAt(clock, o.StartAt) - 6, HeroAt(20, Juge, ApresProces));
        var notices = new List<WorldEventNotice>();
        notices.AddRange(w.Step().Events);
        Assert.Contains(notices, n => n.Kind == WorldEventNoticeKind.Announced && n.Event == revanche.Id);
        if (vaincu) Assert.True(w.Narrative!.Learn("fact.rare.brisaille.vaincu", new List<StoryEvent>()));
        for (int i = 0; i < 20; i++) notices.AddRange(w.Step().Events);
        Assert.Equal(!vaincu, notices.Any(n => n.Kind == WorldEventNoticeKind.Started && n.Event == revanche.Id));
        if (!vaincu) return;
        Assert.DoesNotContain(w.WorldEvents, v => v.Event.Id == revanche.Id);
        SavedEvent entry = w.EventRegistry.Single(e => e.Id == "zone.vallons/revanche_de_la_bande");
        Assert.Equal((0L, 0L, o.Day, EventOutcome.None), (entry.Won, entry.Lost, entry.Last, entry.Outcome));
        Assert.False(w.Narrative!.Knows("fact.event.revanche_de_la_bande.pillee"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void La_revanche_de_la_bande_de_bout_en_bout(bool parjure)
    {
        string[] facts = parjure ? Juge : new[] { "fact.v323.machefer.verdict", "fact.v323.machefer.carriere", "fact.v323.machefer.sans_marche", "fact.ch4.chef.livre", "fact.met.doyen" };
        var p = new Partie(HeroAt(20, facts, ApresProces));
        DialogueView offre = p.View("npc.doyen");
        Assert.Equal("v3242_revanche_offre", offre.Node);
        Assert.Equal(parjure, Says(offre, Tv + "revanche.josse.offre.parjure"));
        p.Talk("npc.doyen", "v3242_revanche_offre", Tv + "revanche.josse.offre.oui");
        Assert.Equal("feux", p.Step(Revanche));
        Assert.Equal("v3242_revanche_attente", p.NodeOf("npc.doyen"));
        p.Reach(Vallons, "feux_de_la_crete");
        Assert.Equal("lieutenant", p.Step(Revanche));
        Assert.True(p.W.Narrative!.Knows("fact.v3242.revanche.piste"));   // la condition de Brisaille (rares.json)
        Assert.Contains("discovery.v3242.feux_de_la_crete", DiscoveriesOf(p));
        p.Kill("bandit_epee_rare_brisaille", "bandit", 1);
        Assert.Equal("retour", p.Step(Revanche));
        long money = p.W.Money;
        Assert.Equal("v3242_revanche_merci", p.NodeOf("npc.doyen"));
        p.Ticks();
        Assert.True(p.Done(Revanche));
        Assert.Equal(money + 600, p.W.Money);
    }

    [Fact]
    public void La_revanche_ne_s_offre_pas_apres_l_exil_ni_sous_le_niveau_18()
    {
        Assert.NotEqual("v3242_revanche_offre", new Partie(HeroAt(20, Exile, ApresProces)).NodeOf("npc.doyen"));
        Assert.False(new Partie(HeroAt(20, Exile, ApresProces)).Open(Vallons).Narrative!.IsOpen(Revanche));
        Assert.NotEqual("v3242_revanche_offre", new Partie(HeroAt(17, Juge, ApresProces)).NodeOf("npc.doyen"));
        // « Pas tout de suite » : plus d'offre en tête, mais « Autre chose à me demander ? » la retrouve.
        var p = new Partie(HeroAt(20, Juge, ApresProces));
        p.Talk("npc.doyen", "v3242_revanche_offre", Tv + "revanche.josse.offre.non");
        Assert.NotEqual("v3242_revanche_offre", p.NodeOf("npc.doyen"));
        Assert.Contains(p.W.Narrative!.Book.Dialogue("dialogue.doyen").Nodes.Single(n => n.Id == "v3238_autre").Choices, c => c.Text == "text.v3238.doyen.v3242_revanche_offre");
    }

    [Fact]
    public void Chronique_rebatie_pour_une_partie_d_avant_puis_tenue_en_jeu()
    {
        // Une partie d'avant la V3.24.2 : chef des bandits vaincu, exil prononcé, aucune chronique.
        SavedCharacter old = HeroAt(20, Exile.Append("fact.chef_des_bandits.vaincu").ToArray(), ApresProces);
        Assert.True(old.Chronicle.IsEmpty);
        WorldSession w = Monde(old, 20);
        SavedChronicle c = w.ChronicleState;
        Assert.Equal(20, c.Since);
        Assert.Contains(c.Entries, e => e.Id == "machefer_exil" && e.Day is null);
        Assert.Contains(c.Entries, e => e.Id == "chef_des_bandits" && e.Day is null);
        Assert.Contains(c.Entries, e => e.Id == "ch4_tour" && e.Day is null);
        Assert.Empty(w.DrainChronicleEntries());   // rebâtie : jamais annoncée
        // En jeu : un exploit réglé est écrit, daté, et annoncé une fois.
        Assert.True(w.Narrative!.Learn("fact.event.faille_du_seuil.refermee", new List<StoryEvent>()));
        w.Step();
        Assert.Equal(("faille_refermee", (long?)20), (w.ChronicleState.Entries[^1].Id, w.ChronicleState.Entries[^1].Day));
        Assert.Equal("faille_refermee", Assert.Single(w.DrainChronicleEntries()).Id);
        Assert.Empty(w.DrainChronicleEntries());
        // Gardée dans la sauvegarde, rien de récrit à la reprise (même un autre jour).
        SavedCharacter back = Reprise(w);
        Assert.Equal(w.ChronicleState.Entries.Select(e => (e.Id, e.Day)), back.Chronicle.Entries.Select(e => (e.Id, e.Day)));
        WorldSession again = Monde(back, 25);
        Assert.Equal(back.Chronicle.Entries.Count, again.ChronicleState.Entries.Count(e => e.Id != "tour_du_hameau"));
        Assert.DoesNotContain(again.DrainChronicleEntries(), e => e.Id != "tour_du_hameau");
    }

    [Fact]
    public void Chronique_meme_partie_meme_chronique()
    {
        SavedCharacter hero = HeroAt(20, Juge.Append("fact.chef.vaincu").ToArray(), ApresProces);
        string Run()
        {
            WorldSession w = Monde(hero, 7);
            w.Narrative!.Learn("fact.event.attaque_hameau.defendu", new List<StoryEvent>());
            w.Narrative.Learn("fact.croc_gris.vaincu", new List<StoryEvent>());
            w.Step();
            return SaveJsonReader.Write(w.Save());
        }
        Assert.Equal(Run(), Run());
    }

    [Fact]
    public void Panneau_de_la_chronique_a_portee_de_lecture()
    {
        ChronicleBoard board = Chronicle.Value.Board;
        WorldSession far = Monde(HeroAt(5), 1);
        Assert.False(far.ChronicleBoardInReach());
        var p = new Partie(HeroAt(5));
        WorldSession near = p.Open(Vallons, (board.At.X.ToDouble() + 2, board.At.Z.ToDouble()));
        near.UseChronicle(Chronicle.Value);
        Assert.True(near.ChronicleBoardInReach());
    }
}
