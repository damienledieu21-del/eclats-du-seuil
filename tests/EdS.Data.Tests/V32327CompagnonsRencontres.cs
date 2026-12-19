using EdS.Data.Characters;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.Data.Zones;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23.27 (5) : les héros de l'histoire qui attendaient leur lieu, rencontrés et recrutés dans les Vallons sur le modèle de Gaspard :
/// Sœur Albe (après le chapitre 5 et les herbes pour la chapelle), Renart (après l'histoire de son carnet et le chapitre 5) et Nyx
/// (l'ancienne passeuse, aux hautes pierres une fois le Gardien du Seuil tombé) ; puis (réponses de Damien du 19 décembre 2026, 20 h) Virevent,
/// dressé chez Aymar le fauconnier au château viticole, et Ronce, mené chez Gontran le meneur d'ours au village des mineurs. Les règles
/// des places ne changent pas.
/// </summary>
public partial class V257QuetesTests
{
    [Fact]
    public void Soeur_Albe_propose_de_porter_la_lampe_et_rejoint_la_troupe()
    {
        var p = new Partie(HeroAt(23, new[] { "fact.met.albe", "fact.ch2.albe.rencontree", "fact.ch5.vers_la_suite" }, new[] { "quest.traces_sous_le_moulin", "quest.bourg_d_aube",
            "quest.herbes_pour_la_chapelle", "quest.champs_et_hameau", "quest.tour_et_camp", "quest.le_seuil" }));
        // « Pas encore » mène à son mot d'après le chapitre 2 (toutes ses réponses y restent) ; l'offre revient ensuite.
        p.Talk("npc.albe", "v32327_compagnon", "text.v32327.albe.compagnon.pas_encore");
        Assert.False(p.W.Narrative!.Knows("fact.v32327.compagnon.albe"));
        Assert.Equal("v32327_compagnon", p.NodeOf("npc.albe"));
        p.Talk("npc.albe", "v32327_compagnon", "text.v32327.albe.compagnon.viens");
        Assert.True(p.W.Narrative!.Knows("fact.v32327.compagnon.albe"));
        Assert.Equal("ch2_apres", p.NodeOf("npc.albe"));   // l'offre ne revient plus
        p.Open(Vallons);   // Albe est à la chapelle : la troupe se retrouve dehors
        WorldSession w = AvecLaTroupe(p);
        Assert.Equal("companion.albe", Assert.Single(w.Character.Companions.Recruited).Id);
        Assert.Contains("companion.albe", w.Character.Companions.Active);
    }

    [Fact]
    public void Albe_n_offre_rien_avant_la_fin_du_chapitre_5()
    {
        var p = new Partie(HeroAt(6, new[] { "fact.met.albe", "fact.ch2.albe.rencontree" }, new[] { "quest.traces_sous_le_moulin", "quest.bourg_d_aube" }));
        Assert.Equal("ch2_herbes", p.NodeOf("npc.albe"));   // l'offre des herbes passe avant tout
        // Chapitre 2 fini et herbes livrées : son mot d'après le chapitre 2 (et ses reprises des chapitres suivants) reste devant.
        var later = new Partie(HeroAt(8, new[] { "fact.met.albe", "fact.ch2.albe.rencontree" },
            new[] { "quest.traces_sous_le_moulin", "quest.bourg_d_aube", "quest.herbes_pour_la_chapelle" }));
        Assert.Equal("ch2_apres", later.NodeOf("npc.albe"));
    }

    [Fact]
    public void Renart_garde_nos_arrieres_apres_l_histoire_de_son_carnet()
    {
        foreach ((string fact, string after) in new[] { ("fact.ch4.carnet.cache", "ch4_apres_cache"), ("fact.ch4.carnet.lu", "ch4_apres_lu") })
        {
            var p = new Partie(HeroAt(23, new[] { "fact.met.renart", "fact.ch2.renart.aveu", fact, "fact.ch5.vers_la_suite" }, new[] { "quest.traces_sous_le_moulin", "quest.bourg_d_aube",
                "quest.champs_et_hameau", "quest.tour_et_camp", "quest.marchand_qui_en_savait_trop", "quest.le_seuil" }));
            if (fact == "fact.ch4.carnet.cache")
            {
                // Avant la fin du chapitre 5 : son mot d'après le carnet, comme avant.
                var before = new Partie(HeroAt(16, new[] { "fact.met.renart", "fact.ch2.renart.aveu", fact },
                    new[] { "quest.traces_sous_le_moulin", "quest.bourg_d_aube", "quest.champs_et_hameau", "quest.marchand_qui_en_savait_trop" }));
                Assert.Equal(after, before.NodeOf("npc.renart"));
            }
            p.Talk("npc.renart", "v32327_compagnon", "text.v32327.renart.compagnon.pas_encore");
            Assert.Equal("v32327_compagnon", p.NodeOf("npc.renart"));
            p.Talk("npc.renart", "v32327_compagnon", "text.v32327.renart.compagnon.viens");
            Assert.Equal(after, p.NodeOf("npc.renart"));
            WorldSession w = AvecLaTroupe(p);
            Assert.Equal("companion.renart", Assert.Single(w.Character.Companions.Recruited).Id);
        }
    }

    [Fact]
    public void Nyx_aux_hautes_pierres_une_fois_le_Gardien_du_Seuil_tombe()
    {
        Npc nyx = Story.Value.Npc("npc.nyx");
        // Avant la fin du chapitre 5, elle n'est pas là.
        var before = new Partie(HeroAt(21, null, new[] { "quest.traces_sous_le_moulin" }));
        before.Open(Vallons);
        Assert.False(before.W.NpcHere(nyx));
        var p = new Partie(HeroAt(21, null, new[] { "quest.traces_sous_le_moulin", "quest.le_seuil" }));
        p.Talk("npc.nyx", "rencontre", "text.v32327.nyx.rencontre.nuit", "text.v32327.nyx.nuit.viens");
        Assert.True(p.W.Narrative!.Knows("fact.v32327.compagnon.nyx"));
        Assert.Equal("accueil", p.NodeOf("npc.nyx"));
        WorldSession w = AvecLaTroupe(p);
        Assert.Equal("companion.nyx", Assert.Single(w.Character.Companions.Recruited).Id);
        // Elle se tient aux hautes pierres, près du Seuil (son histoire : une nuit perdue près des Pierres du Seuil).
        Place stones = Zone().Places.Single(x => x.Id == "hautes_pierres");
        Assert.True(stones.Contains(nyx.Position));
    }

    [Theory]
    [InlineData("npc.fauconnier", "fauconnier", "quest.v32327.dressage_de_virevent", 13, "vignes_du_chateau", "domaine_du_chateau", "companion.virevent", "domaine_du_chateau")]
    [InlineData("npc.meneur_d_ours", "meneur", "quest.v32327.les_sacoches_de_ronce", 18, "carreau_de_la_mine", "gradins_de_la_carriere", "companion.ronce", "village_des_mineurs")]
    public void Virevent_et_Ronce_dresses_puis_dans_la_troupe(string npc, string key, string quest, int level, string first, string second, string companion, string home)
    {
        Npc keeper = Story.Value.Npc(npc);
        Assert.True(Zone().Places.Single(x => x.Id == home).Contains(keeper.Position));   // au château viticole, au village des mineurs
        // Sous son niveau : pas d'offre.
        Assert.Equal("accueil", new Partie(HeroAt(level - 1, null, new[] { "quest.traces_sous_le_moulin" })).NodeOf(npc));
        var p = new Partie(HeroAt(level, null, new[] { "quest.traces_sous_le_moulin" }));
        p.Talk(npc, $"v32327_{key}_offre", $"text.v32327.{key}.offre.plus_tard");
        Assert.Contains("QuestStarted " + quest, string.Join("\n", p.Talk(npc, $"v32327_{key}_offre", $"text.v32327.{key}.offre.accepter")));
        Assert.Equal($"v32327_{key}_attente", p.NodeOf(npc));
        // Entre les rangs des vignes (la grille de Partie.Reach tombe sur les rangs) : au nœud de vendange de l'ouest.
        if (first == "vignes_du_chateau") { p.Open(Vallons, (-1435, -698.25)); p.Ticks(); }
        else p.Reach(Vallons, first);
        Assert.NotEqual("envol", p.Step(quest));
        p.Reach(Vallons, second);
        Assert.Equal("retour", p.Step(quest));
        p.Talk(npc, $"v32327_{key}_retour", $"text.v32327.{key}.retour.merci");
        Assert.True(p.Done(quest));
        Assert.Equal($"v32327_{key}_apres", p.NodeOf(npc));
        WorldSession w = AvecLaTroupe(p);
        Assert.Equal(companion, Assert.Single(w.Character.Companions.Recruited).Id);
    }

    [Fact]
    public void Rencontres_des_heros_de_l_histoire_et_suite_de_la_troupe()
    {
        Assert.Equal(new[] { "companion.albe", "companion.brisecanne", "companion.cendre", "companion.gaspard", "companion.nyx", "companion.renart",
            "companion.ronce", "companion.virevent" },
            WorldSession.Meetings.Select(m => m.Companion).OrderBy(c => c, StringComparer.Ordinal));
        // Chacun de ceux qui sont aussi un PNJ suit la troupe quand il y est actif (un seul corps, comme Gaspard).
        Assert.Equal(new[] { ("companion.albe", "npc.albe"), ("companion.gaspard", "npc.gaspard"), ("companion.nyx", "npc.nyx"), ("companion.renart", "npc.renart") },
            WorldSession.CompanionNpcs.OrderBy(c => c.Companion, StringComparer.Ordinal));
        foreach ((string companion, string fact) in WorldSession.Meetings)
            Assert.True(Troupe.Value.TryGet(companion, out _), companion);
    }
}

/// <summary>
/// V3.23.27 (6) : la quête de mémoire du Grand Solitaire (« La mémoire des Trois Bornes », maître Josse) donne son apparence, que la
/// première victoire donnait « en attendant sa quête » ; une partie qui l'a déjà reçue la garde (aucun format ne change).
/// </summary>
public partial class V257QuetesTests
{
    private const string Memoire = "quest.v32327.memoire_du_solitaire";

    [Fact]
    public void Memoire_des_Trois_Bornes_donne_le_mantelet()
    {
        string[] done = { "quest.traces_sous_le_moulin", "quest.bourg_d_aube", "quest.champs_et_hameau" };
        // Sans victoire sur le Grand Solitaire : maître Josse n'en parle pas.
        Assert.NotEqual("v32327_memoire", new Partie(HeroAt(12, new[] { "fact.met.doyen" }, done)).NodeOf("npc.doyen"));
        // Apparence déjà reçue avant la V3.23.27 : la quête ne s'ouvre pas (rien n'est retiré).
        Assert.NotEqual("v32327_memoire", new Partie(HeroAt(12, new[] { "fact.met.doyen", StoryValidator.GrandSolitaireWonFact,
            StoryValidator.GrandSolitaireAppearanceKeptFact }, done)).NodeOf("npc.doyen"));
        var p = new Partie(HeroAt(12, new[] { "fact.met.doyen", StoryValidator.GrandSolitaireWonFact }, done));
        Assert.Contains("QuestStarted " + Memoire, string.Join("\n", p.Talk("npc.doyen", "v32327_memoire", "text.v32327.doyen.memoire.accepter")));
        Assert.Equal("v32327_memoire_attente", p.NodeOf("npc.doyen"));
        p.Reach(Vallons, "plaine_est");
        Assert.Equal("pierres", p.Step(Memoire));
        p.Reach(Vallons, "hautes_pierres");
        Assert.Equal("pre", p.Step(Memoire));
        p.Reach(Vallons, "pre_nord");
        Assert.Equal("retour", p.Step(Memoire));
        Assert.Equal(0, p.W.Inventory.Count("item.mantelet_des_trois_bornes"));
        p.Talk("npc.doyen", "v32327_memoire_retour", "text.v32327.doyen.memoire.retour.merci");
        Assert.True(p.Done(Memoire));
        Assert.Equal(1, p.W.Inventory.Count("item.mantelet_des_trois_bornes"));
        Assert.True(p.W.Narrative!.Knows("fact.v32327.grand_solitaire.memoire"));
        Assert.NotEqual("v32327_memoire", p.NodeOf("npc.doyen"));   // une seule fois
    }

    [Theory]
    [InlineData(false, 1, true)]   // victoire payée avant la V3.23.27 : l'apparence a été reçue, elle est gardée, la quête reste fermée
    [InlineData(true, 1, false)]   // butin de la première victoire encore dû : il sera payé selon la nouvelle règle (trophée, puis la quête)
    [InlineData(true, 2, true)]   // butin dû d'une deuxième victoire : la première, payée avant, a donné l'apparence
    public void Parties_d_avant_gardent_leur_apparence(bool owed, long won, bool kept)
    {
        SavedCharacter hero = HeroAt(12).WithEvents(new[] { new SavedEvent("zone.vallons/worldboss.grand_solitaire", won, 0, 3, EventOutcome.Won, owed: owed) });
        WorldSession w = GrandSolitaireMondeTests.Open(new WorldSave(Vallons, 0, 0, new[] { PlayerCharacters.PlacesKey }, hero));
        Assert.Equal(kept, w.Narrative!.Knows(StoryValidator.GrandSolitaireAppearanceKeptFact));
        Assert.Equal(kept, w.Narrative.Knows(StoryValidator.GrandSolitaireWonFact));
        Assert.Equal(hero.Inventory.Count, w.Save().Character!.Inventory.Count);   // rien n'est retiré
    }

    [Theory]
    [InlineData(1L)]
    [InlineData(2L)]   // relecture indépendante de la PR #400 : un butin dû payé avec Won >= 2 garde le fait appris (une seule fois)
    public void Butin_du_paye_ouvre_la_quete_de_memoire(long won)
    {
        SavedCharacter hero = HeroAt(12).WithEvents(new[] { new SavedEvent("zone.vallons/worldboss.grand_solitaire", won, 0, 3, EventOutcome.Won, owed: true) });
        WorldSession w = GrandSolitaireMondeTests.Open(new WorldSave(Vallons, 0, 0, new[] { PlayerCharacters.PlacesKey }, hero));
        // Won = 1 : la quête n'est pas encore ouverte (le butin de la première victoire attend) ; Won = 2 : la première, payée avant, l'a ouverte.
        Assert.Equal(won == 2, w.Narrative!.Knows(StoryValidator.GrandSolitaireWonFact));
        GrandSolitaireMondeTests.At(w, new DateTimeOffset(2027, 9, 1, 12, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds());
        Assert.False(w.EventRegistry.Single(e => e.Id == "zone.vallons/worldboss.grand_solitaire").Owed);   // payé
        Assert.True(w.Narrative!.Knows(StoryValidator.GrandSolitaireWonFact));
        Assert.Equal(0, w.Inventory.Count("item.mantelet_des_trois_bornes"));   // l'apparence vient de la quête
    }
}
