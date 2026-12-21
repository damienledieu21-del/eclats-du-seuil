using System.Collections.Generic;
using System.Linq;
using EdS.Data.Story;
using EdS.World;
using Xunit;

namespace EdS.Data.Tests;

/// <summary>
/// V3.24.8 : la quête secrète des Échos, « Le nom gratté », chez Ysarn (décision 6 de Damien du 19 décembre 2026 : elle ajoute une vérité
/// cachée, un épilogue, un titre et une apparence, sans changer la fin) : offerte seulement aux treize Échos retrouvés (y compris par
/// « Autre chose à me demander ? » derrière l'offre des éclats), l'épée de bois de la tombe sans nom, puis le choix : rendre le nom à la
/// pierre (l'épée y reste) ou le garder (l'épée aussi) ; récompenses une seule fois ; faits de la chronique.
/// </summary>
public partial class V257QuetesTests
{
    /// <summary>V3.24.8 : l'histoire livrée, pour les autres essais.</summary>
    internal static StoryBook ShippedStory => Story.Value;

    private const string NomGratte = "quest.v3248.le_nom_gratte", EpeeDeBois = "item.epee_de_bois_du_prince";

    [Fact]
    public void V3248_le_nom_gratte_n_est_offert_qu_aux_treize_Echos()
    {
        var sans = new Partie(HeroAt(25, new[] { "fact.met.ysarn" }, new[] { "quest.le_seuil", "quest.v257.ce_que_gardent_les_eclats" }));
        Assert.DoesNotContain("v3248", sans.NodeOf("npc.ysarn"), System.StringComparison.Ordinal);
        Assert.False(sans.W.Narrative!.IsOpen(NomGratte));
        // Les douze seulement : toujours rien.
        var douze = new Partie(HeroAt(25, new[] { "fact.met.ysarn", WorldSession.EchoesTwelveFact }, new[] { "quest.le_seuil", "quest.v257.ce_que_gardent_les_eclats" }));
        Assert.DoesNotContain("v3248", douze.NodeOf("npc.ysarn"), System.StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void V3248_le_nom_gratte_rendu_ou_garde(bool rendre)
    {
        // L'offre des éclats (V2.57) passe d'abord ; « Autre chose à me demander ? » mène à celle des Échos (offres jamais masquées).
        var p = new Partie(HeroAt(25, new[] { "fact.met.ysarn", WorldSession.EchoesTwelveFact, WorldSession.EchoesAllFact }, new[] { "quest.le_seuil" }));
        Assert.Contains($"QuestStarted {NomGratte}/tombe", p.Talk("npc.ysarn", "v257_eclats_offre", "text.v3238.autre", "text.v3238.ysarn.v3248_offre",
            "text.v3248.ysarn.offre.accepter"));
        Assert.Equal("v3248_attente", p.NodeOf("npc.ysarn"));
        Assert.Equal("tombe", p.Step(NomGratte));
        long xp = Xp(p);
        // L'épée de bois, trouvée à la tombe sans nom (le trésor : V3248EchosTests) : l'étape suivante, et la découverte de la tombe.
        Assert.Equal(EdS.World.InventoryRefusal.None, p.W.Inventory.Add(EpeeDeBois, 1));
        p.Ticks();
        Assert.Equal("choix", p.Step(NomGratte));
        Assert.Contains("discovery.v3248.tombe", p.W.Narrative!.Discoveries);
        Assert.Equal("v3248_choix", p.NodeOf("npc.ysarn"));
        long money = p.W.Money;
        if (rendre) p.Talk("npc.ysarn", "v3248_choix", "text.v3248.ysarn.choix.rendre", "text.v3248.ysarn.fin.partir");
        else p.Talk("npc.ysarn", "v3248_choix", "text.v3248.ysarn.choix.garder", "text.v3248.ysarn.fin.partir");
        IReadOnlyCollection<string> facts = p.W.Narrative!.Facts;
        Assert.Contains("fact.v3248.nom.choisi", facts);
        Assert.Equal((rendre, !rendre), (facts.Contains("fact.v3248.nom.rendu"), facts.Contains("fact.v3248.nom.garde")));
        Assert.Contains(rendre ? "discovery.v3248.epilogue_rendu" : "discovery.v3248.epilogue_garde", p.W.Narrative.Discoveries);
        Assert.Equal(rendre ? 0 : 1, p.W.Inventory.Count(EpeeDeBois));   // rendue : posée au pied de la pierre ; gardée : dans le sac
        Assert.Equal(money + 500, p.W.Money);
        // Finie une fois : la récompense ne revient pas à la zone suivante, et Ysarn ne repropose rien des Échos (l'offre des éclats, elle, reste).
        Assert.True(p.Done(NomGratte));
        Assert.Equal(xp + 2500, p.W.Character.Xp);
        long after = p.W.Money;
        p.Open(Vallons);
        Assert.Equal((true, xp + 2500, after), (p.Done(NomGratte), p.W.Character.Xp, p.W.Money));
        Assert.DoesNotContain("v3248", p.NodeOf("npc.ysarn"), System.StringComparison.Ordinal);
    }

    /// <summary>
    /// V3.24.8 (relecture indépendante) : les deux réponses du choix demandent l'épée de bois. Elle ne se perd pas (sans valeur : aucun
    /// marchand ne l'achète ; aucun geste ne jette un objet) ; rangée au coffre, Ysarn attend qu'on la rapporte (nœud « sans épée », sans
    /// choix ni récompense), puis le choix revient.
    /// </summary>
    [Fact]
    public void V3248_le_choix_demande_l_epee_de_bois_qui_ne_se_vend_pas()
    {
        var p = new Partie(HeroAt(25, new[] { "fact.met.ysarn", WorldSession.EchoesTwelveFact, WorldSession.EchoesAllFact }, new[] { "quest.le_seuil" }));
        p.Talk("npc.ysarn", "v257_eclats_offre", "text.v3238.autre", "text.v3238.ysarn.v3248_offre", "text.v3248.ysarn.offre.accepter");
        Assert.Equal(EdS.World.InventoryRefusal.None, p.W.Inventory.Add(EpeeDeBois, 1));
        p.Ticks();
        Assert.Equal("choix", p.Step(NomGratte));
        // Sans valeur : aucun marchand ne l'achète (prix de vente nul partout).
        Assert.False(V11TestData.ShippedMerchants.Values.ContainsKey(EpeeDeBois));
        var market = new Market(V11TestData.ShippedMerchants);
        Assert.All(V11TestData.ShippedMerchants.Merchants, m => Assert.Equal(0L, market.UnitPrice(m.Id, EpeeDeBois)));
        // L'épée hors du sac (au coffre) : ni « rendre » ni « garder », la quête attend, rien n'est appris ni donné.
        Assert.Equal(EdS.World.InventoryRefusal.None, p.W.Inventory.Remove(EpeeDeBois, 1));
        long xp = Xp(p), money = p.W.Money;
        DialogueView sans = p.View("npc.ysarn");
        Assert.Equal("v3248_sans_epee", sans.Node);
        Assert.Equal(new[] { "text.v3248.ysarn.sans_epee.partir", "text.v3238.autre" }, sans.Options.Select(o => o.Text));
        p.Talk("npc.ysarn", "v3248_sans_epee", "text.v3248.ysarn.sans_epee.partir");
        Assert.Equal(("choix", xp, money), (p.Step(NomGratte), Xp(p), p.W.Money));
        Assert.DoesNotContain("fact.v3248.nom.choisi", p.W.Narrative!.Facts);
        // Rapportée : le choix revient, avec ses deux réponses.
        Assert.Equal(EdS.World.InventoryRefusal.None, p.W.Inventory.Add(EpeeDeBois, 1));
        DialogueView choix = p.View("npc.ysarn");
        Assert.Equal("v3248_choix", choix.Node);
        Assert.Equal(new[] { "text.v3248.ysarn.choix.rendre", "text.v3248.ysarn.choix.garder", "text.v3238.autre" }, choix.Options.Select(o => o.Text));
    }
}
