using System.Text.Json.Nodes;
using EdS.Data.Zones;
using EdS.Simulation.Engine;
using EdS.World;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.11.1 (choix A2 de Damien, 9 décembre 2026) : pour le voyage rapide, seuls les ennemis engagés et ceux à moins de 5 m comptent. La
/// halte, les talents et le reste gardent la règle des 12 m (<see cref="WorldSession.InCombat"/>). Le personnage arrive à la place du
/// village (-18, -12) ; le bourg est découvert.
/// </summary>
[Trait("Category", "World")]
public sealed class V3111VoyageTests
{
    private static readonly string[] Bourg = { "zone.vallons/safe/place_du_bourg" };

    /// <summary>Le sanglier posé à <paramref name="x"/>, <paramref name="z"/> ; <paramref name="calm"/> : il ne remarque personne.</summary>
    private static (WorldSession World, ZoneDefinition Zone) WithBoar(double x, double z, bool calm)
    {
        ZoneDefinition zone = Zone(-18, -12, s =>
        {
            JsonObject boar = s["data"]!["combatants"]!.AsArray().Single(c => (string)c!["id"]! == "sanglier")!.AsObject();
            boar["position"] = new JsonArray(x, z);
            if (calm) Assert.IsType<JsonObject>(boar["behavior"])["aggroRange"] = 1;   // relecture indépendante : réglage vérifié
        });
        WorldSession w = Play(zone, Hero(), consumed: Bourg);
        // Relecture indépendante de la PR #338 : 2 s de jeu, pour qu'un sanglier qui devait remarquer le personnage l'ait fait.
        if (calm)
        {
            for (int i = 0; i < 40; i++) w.Step();
            Assert.False(w.Zone.Engine.View("sanglier").Engaged);
        }
        return (w, zone);
    }

    [Fact]
    public void Un_ennemi_calme_a_8_m_n_empeche_plus_le_voyage()
    {
        (WorldSession w, ZoneDefinition zone) = WithBoar(-10, -12, calm: true);
        Assert.False(w.InCombatForTravel);
        Assert.Equal(TravelRefusal.None, w.CanTravel(zone, "place_du_bourg"));
        Assert.True(w.InCombat);   // la halte et les talents gardent les 12 m
    }

    [Fact]
    public void Un_ennemi_calme_a_4_m_empeche_le_voyage()
    {
        (WorldSession w, ZoneDefinition zone) = WithBoar(-14, -12, calm: true);
        Assert.True(w.InCombatForTravel);
        Assert.Equal(TravelRefusal.InCombat, w.CanTravel(zone, "place_du_bourg"));
    }

    [Fact]
    public void Un_ennemi_engage_a_8_m_empeche_le_voyage()
    {
        (WorldSession w, ZoneDefinition zone) = WithBoar(-10, -12, calm: false);
        bool engaged = false;
        for (int i = 0; i < 200 && !engaged; i++)
        {
            CombatantView boar = w.Zone.Engine.View("sanglier");
            engaged = boar.Engaged && boar.CurrentTarget == "bastion";
            if (!engaged) w.Step();
        }
        Assert.True(engaged);
        Assert.True(w.InCombatForTravel);
        Assert.Equal(TravelRefusal.InCombat, w.CanTravel(zone, "place_du_bourg"));
    }

    [Fact]
    public void Sans_ennemi_proche_les_deux_regles_sont_d_accord()
    {
        WorldSession w = Play(Zone(), Hero(), consumed: Bourg);
        Assert.False(w.InCombat);
        Assert.False(w.InCombatForTravel);
    }
}
