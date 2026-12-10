using EdS.Data.Zones;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.14.5 : corrections de l'essai complet du 10 décembre 2026 (<c>docs/ESSAI_COMPLET_2026-12-10.md</c>), décisions de Damien du même soir.
/// </summary>
[Trait("Category", "World")]
public class V3145EssaiCompletTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v3145_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private static (double X, double Z) Pos(AdventureSession a, string? id = null)
    {
        GroundVector p = a.World.Zone.Engine.View(id ?? a.World.CombatantId).Position!.Value;
        return (p.X.Raw / (double)Fixed.One.Raw, p.Z.Raw / (double)Fixed.One.Raw);
    }

    private static void Walk(AdventureSession a, (double X, double Z) to)
    {
        for (double t = 0; t < 30 && !a.MustContinue; t += 0.1)
        {
            (double x, double z) = Pos(a);
            if (Math.Sqrt((to.X - x) * (to.X - x) + (to.Z - z) * (to.Z - z)) < 0.6) break;
            a.Combat.SetMove(to.X - x, to.Z - z);
            a.Advance(0.1);
        }
        a.Combat.SetMove(0, 0);
        a.Advance(0.1);
    }

    /// <summary>Frappe la vie en cours du loup <paramref name="population"/> jusqu'à sa mort ; rend son identité.</summary>
    private static string Kill(AdventureSession a, string population)
    {
        string wolf = a.World.CurrentCreature(population);
        for (double t = 0; t < 60 && !a.World.Zone.Engine.View(wolf).IsDead; t += 0.1)
        {
            Assert.False(a.MustContinue);
            (double x, double z) = Pos(a);
            (double wx, double wz) = Pos(a, wolf);
            try { a.Combat.SelectTarget(wolf); } catch (ArgumentException) { }
            if (Math.Sqrt((wx - x) * (wx - x) + (wz - z) * (wz - z)) > 1.6) a.Combat.SetMove(wx - x, wz - z);
            else
            {
                a.Combat.SetMove(0, 0);
                if (!a.Combat.UseSlot(0)) a.Combat.UseSlot(1);
            }
            a.Advance(0.1);
        }
        Assert.True(a.World.Zone.Engine.View(wolf).IsDead);
        return wolf;
    }

    /// <summary>Avance jusqu'au retour de la vie suivante du loup (au plus <paramref name="seconds"/>) ; rend son identité.</summary>
    private static string NextLife(AdventureSession a, string population, string dead, double seconds)
    {
        for (double t = 0; t < seconds; t += 0.5)
        {
            string current = a.World.CurrentCreature(population);
            if (current != dead && a.World.Zone.Engine.View(current) is { IsPresent: true, IsDead: false }) return current;
            a.Advance(0.5);
        }
        throw new Xunit.Sdk.XunitException($"{population} n'est pas revenu en {seconds} s.");
    }

    /// <summary>
    /// Défaut 1 (décision de Damien : « rendu normal ») : pendant le réveil, le loup du moulin revient 5 s après sa mort avec son rendu
    /// ordinaire (pas un écho bleu pâle presque invisible) ; une fois le réveil passé, une bête revenue après sa mort redevient un écho.
    /// </summary>
    [Fact]
    public void Le_loup_du_reveil_revient_sans_rendu_d_echo()
    {
        AdventureSession a = AdventureSession.Load(DataDirectory, Path.Combine(AppContext.BaseDirectory, "scenarios"), Path.Combine(_folder, "partie.json"));
        a.Advance(0.05);
        Walk(a, (-8.5, 2));
        Assert.True(a.Interact());
        a.CloseDialogue();
        a.Advance(0.2);   // l'étape « parler à Odile » se valide au tick suivant
        Assert.True(a.World.Narrative!.WantsPractice("strike"));
        Walk(a, (-9, 8));
        Walk(a, (-7, 14));

        string first = Kill(a, "loup1");
        Assert.True(a.World.Narrative!.WantsPractice("guard") || a.World.Narrative!.WantsPractice("parry") || a.World.Narrative!.WantsPractice("strike"));
        Walk(a, (-9, 8));   // hors de sa place (une place occupée retarde le retour)
        string hurried = NextLife(a, "loup1", first, 10);   // revenu pressé (5 s)
        Assert.Equal("loup1_v2", hurried);
        Assert.False(a.World.ReturnedFromDeath(hurried));
        Assert.Equal(EchoKind.None, EchoLooks.Of(hurried, afterDeath: a.World.ReturnedFromDeath(hurried)));

        // Réveil passé (« Je sais me battre ») : le délai ordinaire revient, et la vie suivante est un écho.
        Walk(a, (-8.5, 4));
        Assert.True(a.Interact());
        int skip = a.DialogueAnswers.ToList().FindIndex(t => t == a.Text("text.ch1.odile.reveil.passer"));
        Assert.True(skip >= 0, string.Join(" | ", a.DialogueAnswers));
        Assert.Equal(DialogueRefusal.None, a.Choose(skip));
        a.CloseDialogue();
        Assert.False(a.World.Narrative!.WantsPractice("strike") || a.World.Narrative!.WantsPractice("guard") || a.World.Narrative!.WantsPractice("parry"));
        Walk(a, (-7, 14));
        string second = Kill(a, "loup1");
        Walk(a, (-9, 8));
        string echo = NextLife(a, "loup1", second, 400);
        Assert.True(a.World.ReturnedFromDeath(echo));
        Assert.Equal(EchoKind.Returned, EchoLooks.Of(echo, afterDeath: true));
    }

    /// <summary>
    /// Défaut 2 (décision de Damien : « rapprocher à 10 m », puis « à 7 m du lieu » pour les trois loin du chemin) : chaque point sûr qui
    /// nommait un lieu sans le montrer est à 10 m au plus de son repère, dégagé (plus de 3 m de tout obstacle), dans un lieu, hors de l'aggro
    /// des créatures (6 m de marge) et à 5 m au moins de toute porte. « Pied du fort », « Lacets du col » et « Lisière des terres grises » ne
    /// bougent pas.
    /// </summary>
    [Fact]
    public void Les_points_surs_sont_a_10_m_de_leur_lieu()
    {
        ZoneDefinition zone = GrandeCarteLieux.Vallons.Value;
        var obstacles = zone.Setup.Space!.Obstacles;
        var repere = new Dictionary<string, string[]>
        {
            ["gue_de_la_vallee"] = new[] { "riviere_vallee_gue_sud" },
            ["chateau_viticole"] = new[] { "maison_chateau_vignes" },
            ["pontons_du_lac"] = new[] { "riviere_grand_lac" },
            ["hameau_des_mineurs"] = new[] { "maison_mineur_mine_4" },
            ["place_du_marche_de_la_ville"] = new[] { "puits_ville_marche" },
            ["arbre_millenaire"] = new[] { "arbre_millenaire_foret" },
            ["pied_de_la_cascade"] = new[] { "falaise_cascade" },
            ["parvis_de_l_abbaye"] = new[] { "eboulement_ruine_facade_nord_abbaye", "eboulement_ruine_facade_sud_abbaye" },
        };
        var scenario = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "scenarios", "zones", "vallons.json")))!["data"]!["combatants"]!.AsArray();
        foreach ((string id, string[] marks) in repere)
        {
            (double x, double z) = GrandeCarteLieux.SafePoint(id);
            double d = marks.Min(m => GroundRelief.PolygonDistance(GrandeCarteLieux.Shape(obstacles.Single(o => o.Id == m)), x, z));
            Assert.True(d <= 10, $"{id} à {d:0.0} m de son repère");
            GrandeCarteLieux.SafePointClear(id);
            foreach (var c in scenario)
                if (c!["behavior"]?["aggroRange"] is System.Text.Json.Nodes.JsonNode aggro && c["position"] is System.Text.Json.Nodes.JsonArray p)
                    Assert.True(Math.Sqrt(Math.Pow((double)p[0]! - x, 2) + Math.Pow((double)p[1]! - z, 2)) >= (double)aggro + 6, $"{id} près de {c["id"]}");
            Assert.All(zone.Doors, door =>
            {
                (double dx, double dz) = GrandeCarteLieux.P(door.Position);
                Assert.True(Math.Sqrt((dx - x) * (dx - x) + (dz - z) * (dz - z)) >= 5, $"{id} sur la porte {door.Id}");
            });
        }
        // Ceux-là restent où ils étaient (cas limites, recommandation retenue par Damien).
        Assert.Equal((1170.0, 874.0), GrandeCarteLieux.SafePoint("pied_du_fort"));
        Assert.Equal((1300.0, -566.0), GrandeCarteLieux.SafePoint("lisiere_des_terres_grises"));
        Assert.Equal((1600.0, 855.0), GrandeCarteLieux.SafePoint("lacets_du_col"));
    }
}
