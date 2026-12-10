using System.Text.Json.Nodes;
using EdS.Domain.Combat;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.Simulation.Engine;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.14.4 (choix A de Damien du 10 décembre 2026, 19 h, après l'essai du soir : les ruines tuaient en moins de 10 s, et la seule route
/// entre le village et Gaspard les traverse) : le sanglier quitte la route (il chargeait depuis (16 ; −6), à 6 m de la route des ruines,
/// et la reprise au camp le remettait à 13 m) pour le bord du lac des Aubes (lieu de niveau 6, comme les ruines) ; l'archer qui fait le guet garde son poste dans les ruines : il ne recule plus devant le
/// Bastion (plus de distance minimale), donc plus jusqu'à la tour ; s'il suit un joueur qui passe, sa laisse (20 m) le ramène. Combats joués par la session du jeu, avec un pilote
/// qui ne pare pas et ne boit pas (il sort seulement de la pluie de flèches annoncée).
/// </summary>
[Trait("Category", "World")]
public class V3144RuinesTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v3144_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private static readonly (double X, double Z) Home = (21, 1);

    private static (double X, double Z) Pos(AdventureSession a, string? id = null)
    {
        GroundVector p = a.World.Zone.Engine.View(id ?? a.World.CombatantId).Position!.Value;
        return (p.X.Raw / (double)Fixed.One.Raw, p.Z.Raw / (double)Fixed.One.Raw);
    }

    private static double D((double X, double Z) a, (double X, double Z) b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));

    private static IEnumerable<string> Engaged(AdventureSession a) => a.World.Zone.Engine.CombatantIds
        .Where(id => id != a.World.CombatantId && a.World.Zone.Engine.View(id) is { IsPresent: true, IsDead: false, Engaged: true });

    /// <summary>Marche par les points, sans combattre ; rend les ennemis engagés en chemin (faux si le personnage tombe ou reste bloqué).</summary>
    private static (bool Arrived, HashSet<string> Engaged) Walk(AdventureSession a, params (double X, double Z)[] points)
    {
        var engaged = new HashSet<string>(StringComparer.Ordinal);
        foreach ((double X, double Z) to in points)
        {
            for (double t = 0; ; t += 0.1)
            {
                if (t > 120 || a.MustContinue) return (false, engaged);
                (double x, double z) = Pos(a);
                if (D((x, z), to) < 0.5) break;
                a.Combat.SetMove(to.X - x, to.Z - z);
                a.Advance(0.1);
                engaged.UnionWith(Engaged(a));
            }
        }
        a.Combat.SetMove(0, 0);
        a.Advance(0.1);
        return (!a.MustContinue, engaged);
    }

    [Theory]
    [InlineData(300)]   // niveau 4, conseillé pour la meute et Croc-Gris
    [InlineData(740)]   // niveau 6, début du chapitre 2
    public void La_route_de_Gaspard_ne_croise_plus_le_sanglier(long xp)
    {
        AdventureSession a = V3143EssaiChapitre2Tests.Load(V3143EssaiChapitre2Tests.ChapterTwoSave(_folder, xp, "place_du_village"));
        (bool arrived, HashSet<string> engaged) = Walk(a, (-16, -10), (-11, -5), (-10, 1), (-8, 1), (1.8, -0.2), (7.5, 0.5), (20.5, 0.5), (22, -4),
            (26, -12), (26.5, -12.5));
        Assert.True(arrived);
        Assert.DoesNotContain(engaged, e => e.StartsWith("sanglier", StringComparison.Ordinal));
        // Le chemin du lac (au sud du camp) non plus.
        (arrived, engaged) = Walk(a, (24, -16), (24, -32), (26, -48));
        Assert.True(arrived);
        Assert.DoesNotContain(engaged, e => e.StartsWith("sanglier", StringComparison.Ordinal));
    }

    [Fact]
    public void L_archer_du_guet_se_bat_a_son_poste()
    {
        AdventureSession a = V3143EssaiChapitre2Tests.Load(V3143EssaiChapitre2Tests.ChapterTwoSave(_folder, 740, "camp_de_la_carriere"));
        Assert.Equal(6, a.World.Level);
        Assert.True(Walk(a, (24, -6), (22, -2)).Arrived);
        // Le pilote va au contact et frappe (une compétence par tick, comme les touches 1 et 2), sans parer ni boire ; il sort de la pluie.
        double farthest = 0;
        for (double t = 0; t < 90; t += 0.1)
        {
            CombatantView archer = a.World.Zone.Engine.View("archer");
            if (archer.IsDead || a.MustContinue) break;
            farthest = Math.Max(farthest, D(Pos(a, "archer"), Home));
            (double x, double z) = Pos(a);
            (double ax, double az) = Pos(a, "archer");
            try { a.Combat.SelectTarget("archer"); } catch (ArgumentException) { }   // pas encore en vue : on s'approche
            // Comme un joueur : il sort de la pluie de flèches annoncée (cercle au sol), sinon il va au contact et frappe.
            AttackZone? rain = a.Combat.Announced().Select(x => x.Zone).FirstOrDefault(zone => zone is { Shape: AttackShape.Circle } c
                && D((x, z), (c.OriginX / (double)Fixed.One.Raw, c.OriginZ / (double)Fixed.One.Raw)) < c.Reach / (double)Fixed.One.Raw + 1);
            if (rain != null) a.Combat.SetMove(x - rain.OriginX / (double)Fixed.One.Raw, z - rain.OriginZ / (double)Fixed.One.Raw);
            else if (D((x, z), (ax, az)) > 1.8) a.Combat.SetMove(ax - x, az - z);
            else
            {
                a.Combat.SetMove(0, 0);
                if (!a.Combat.UseSlot(0)) a.Combat.UseSlot(1);
            }
            a.Advance(0.1);
        }
        Assert.False(a.MustContinue, "le Bastion est tombé");
        Assert.True(a.World.Zone.Engine.View("archer").IsDead, "l'archer n'est pas tombé");
        // Il reste à son poste (avant : il reculait jusqu'à 57 m, chez les archers de la tour).
        Assert.InRange(farthest, 0, 8);
        // Mesuré : 118 PV sur 310 restent à ce pilote, qui ne pare pas (152 dans la sonde de l'essai, venue du bourg) ; avant : deux chutes
        // en moins de 10 s dans l'essai joué, l'archer intact. Plancher du test : 30 %.
        CombatantView me = a.World.Zone.Engine.View(a.World.CombatantId);
        Assert.True(me.Health * 100 >= me.MaxHealth * 30, $"{me.Health}/{me.MaxHealth}");
    }

    [Fact]
    public void Donnees_du_sanglier_et_de_l_archer()
    {
        JsonObject scenario = JsonNode.Parse(File.ReadAllText(ScenarioPath(Path.Combine("zones", "vallons"))))!.AsObject();
        JsonObject Combatant(string id) => scenario["data"]!["combatants"]!.AsArray().Single(c => (string)c!["id"]! == id)!.AsObject();
        JsonObject archer = Combatant("archer"), boar = Combatant("sanglier");
        Assert.Null(archer["behavior"]!["minRange"]);
        Assert.Equal("[21,1]", archer["position"]!.ToJsonString());
        (double X, double Z) home = ((double)boar["position"]![0]!, (double)boar["position"]![1]!);
        double aggro = (double)boar["behavior"]!["aggroRange"]!;
        // À plus de son aggro (et de 2 m de marge) des chemins autour du camp et du point sûr du camp.
        JsonObject zone = JsonNode.Parse(File.ReadAllText(Path.Combine(DataDirectory, "world", "zones", "vallons.json")))!.AsObject();
        foreach (string road in new[] { "grand_rue", "passage_des_ruines", "chemin_de_l_est", "chemin_du_lac" })
        {
            JsonArray points = zone["data"]!["roads"]!.AsArray().Single(r => (string)r!["id"]! == road)!["points"]!.AsArray();
            for (int i = 1; i < points.Count; i++)
            {
                (double X, double Z) p = ((double)points[i - 1]![0]!, (double)points[i - 1]![1]!), q = ((double)points[i]![0]!, (double)points[i]![1]!);
                Assert.True(Segment(home, p, q) > aggro + 2, road);
            }
        }
        Assert.True(D(home, (26, -15)) > aggro + 2);
        // Toujours dans un lieu de niveau 6 (le lac des Aubes) : il garde son niveau.
        JsonObject lac = zone["data"]!["places"]!.AsArray().Single(p => (string)p!["id"]! == "lac")!.AsObject();
        Assert.Equal(6, (int)lac["minLevel"]!);
        Assert.InRange(home.X, (double)lac["min"]![0]!, (double)lac["max"]![0]!);
        Assert.InRange(home.Z, (double)lac["min"]![1]!, (double)lac["max"]![1]!);
    }

    private static double Segment((double X, double Z) p, (double X, double Z) a, (double X, double Z) b)
    {
        double dx = b.X - a.X, dz = b.Z - a.Z, l = dx * dx + dz * dz;
        double t = l == 0 ? 0 : Math.Clamp(((p.X - a.X) * dx + (p.Z - a.Z) * dz) / l, 0, 1);
        return D(p, (a.X + t * dx, a.Z + t * dz));
    }
}
