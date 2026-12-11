using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using EdS.Data.Zones;
using EdS.Domain.Combat;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using Xunit;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.16 (essai complet du 10 décembre 2026, tableau « créatures hostiles tout près d'un chemin ou d'une porte », question 6 restée sans
/// réponse ; tri fait comme le sanglier de Gaspard au V3.14.4) : les créatures qui gênaient un passage, une porte ou un point sûr partent
/// à plus de leur distance d'engagement, plus leur rayon d'errance, plus 2 m, de tout chemin (bord), de toute porte et de tout point sûr,
/// dans le même lieu (même niveau, mêmes quêtes), loin aussi des coins de pêche, des nœuds de récolte et des places des PNJ, à 8 m au
/// moins du bord de leur secteur, et restent joignables depuis le chemin le plus proche. Gardées comme embuscades voulues : le bandit de la
/// mine (sentinelle des bandits qui tiennent le carreau de la mine), le bandit à l'épée du lac (bandit de grand chemin, cible de la quête
/// du hameau ; le lac des Aubes n'a aucune place à l'écart des coins de pêche et des récoltes) et les loups du moulin (déjà voulus). Les
/// loups de la nuit du pré des loups restent au pré (le chemin du moulin le traverse : son nom et sa meute sont voulus), mais loin de la
/// porte du souvenir et du champ de champignons.
/// </summary>
[Trait("Category", "World")]
public class V316CreaturesPresDesCheminsTests
{
    private static readonly ZoneDefinition Vallons = Zone();

    /// <summary>
    /// Créature, place d'avant (essai du 10 décembre), place nouvelle, lieu (le dernier qui la contient), son niveau de départ, et si les
    /// chemins comptent (pas pour la meute du pré des loups, que traverse le chemin du moulin).
    /// </summary>
    public static readonly (string Id, (double X, double Z) Before, (double X, double Z) After, string Place, int Level, bool Roads)[] Moved =
    {
        ("archer3", (35, 64), (21, 76.5), "tour_de_guet", 11, true),
        ("sanglier5", (-84, -60), (-92.5, -62), "champs", 1, true),
        ("sanglier8", (100, -40), (41.5, -69), "vergers", 6, true),
        ("loup_nuit1", (-14, 22), (-10.5, 39.5), "pre_nord", 1, false),
        ("loup_nuit4", (-18, 26), (-16, 39.5), "pre_nord", 1, false),
        ("echo_abbaye3", (1660, 110), (1660, 116), "dortoir_de_l_abbaye", 20, true),
        ("echo_nuit_chute1", (560, 960), (573, 957.5), "vallee_de_la_riviere", 10, true),
    };

    /// <summary>Coins de pêche, nœuds de récolte et places des PNJ (jour et horaires) des Vallons, lus des données livrées.</summary>
    private static readonly Lazy<List<(string Id, (double X, double Z) At)>> Spots = new Lazy<List<(string, (double, double))>>(() =>
    {
        var list = new List<(string, (double, double))>();
        string world = Path.Combine(DataDirectory, "world");
        JsonNode Read(string name) => JsonNode.Parse(File.ReadAllText(Path.Combine(world, name)))!["data"]!;
        static bool Here(JsonNode n) => n["zone"] is null || (string?)n["zone"] == "zone.vallons";
        static (double, double) At(JsonNode p) => ((double)p[0]!, (double)p[1]!);
        foreach (JsonNode? spot in Read("fishing.json")["spots"]!.AsArray()) if (Here(spot!)) list.Add(("pêche " + spot!["id"], At(spot["position"]!)));
        foreach (JsonNode? node in Read("crafting.json")["nodes"]!.AsArray())
            if (Here(node!) && node!["position"] is JsonNode p) list.Add(("récolte " + node["id"], At(p)));
        foreach (JsonNode? npc in Read("story.json")["npcs"]!.AsArray())
        {
            if (Here(npc!) && npc!["position"] is JsonNode p) list.Add(("PNJ " + npc["id"], At(p)));
            foreach (JsonNode? slot in npc!["schedule"]?.AsArray() ?? new JsonArray())
                if (Here(slot!) && slot!["position"] is JsonNode q) list.Add(("PNJ " + npc["id"] + " (horaire)", At(q)));
        }
        return list;
    });

    private static (double X, double Z) M(GroundVector p) => (p.X.Raw / 1e4, p.Z.Raw / 1e4);

    private static double D((double X, double Z) a, (double X, double Z) b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));

    /// <summary>Point le plus proche de <paramref name="p"/> sur le segment [a, b].</summary>
    private static (double X, double Z) Closest((double X, double Z) p, (double X, double Z) a, (double X, double Z) b)
    {
        double dx = b.X - a.X, dz = b.Z - a.Z, l = dx * dx + dz * dz;
        double t = l == 0 ? 0 : Math.Clamp(((p.X - a.X) * dx + (p.Z - a.Z) * dz) / l, 0, 1);
        return (a.X + t * dx, a.Z + t * dz);
    }

    /// <summary>Écart au bord du chemin le plus proche (axe moins demi-largeur), le chemin et le point de son axe le plus proche.</summary>
    private static (double Edge, string Road, (double X, double Z) At) NearestRoad((double X, double Z) p)
    {
        (double, string, (double, double)) best = (double.MaxValue, "", (0, 0));
        foreach (Road r in Vallons.Roads)
            for (int i = 1; i < r.Points.Count; i++)
            {
                (double X, double Z) c = Closest(p, M(r.Points[i - 1]), M(r.Points[i]));
                double edge = D(p, c) - r.Width.Raw / 2e4;
                if (edge < best.Item1) best = (edge, r.Id, c);
            }
        return best;
    }

    private static AssailantSetup Creature(string id) => Vallons.Setup.Combatants.OfType<AssailantSetup>().Single(c => c.Id == id);

    private static double Margin(string id)
    {
        AssailantBehavior b = Creature(id).Behavior!;
        return b.AggroRange!.Value.Raw / 1e4 + (b.Wander?.Radius.Raw ?? 0) / 1e4 + 2;
    }

    [Fact]
    public void Places_nouvelles_hors_des_chemins_des_portes_et_des_points_surs()
    {
        Assert.True(Spots.Value.Count > 100);
        foreach ((string id, var _, (double X, double Z) after, string place, int level, bool roads) in Moved)
        {
            GroundVector home = Vallons.PopulationOf(id)!.Template.Placement!.Position;
            Assert.Equal(after, M(home));
            double margin = Margin(id);
            (double edge, string road, _) = NearestRoad(after);
            if (roads) Assert.True(edge > margin, $"{id} : {edge:0.0} m du bord de {road}, marge {margin:0.0}");
            foreach ((string what, (double X, double Z) at) in Spots.Value)
                Assert.True(D(after, at) > margin, $"{id} : {what} à {D(after, at):0.0} m");
            foreach (Door door in Vallons.Doors)
                Assert.True(D(after, M(door.Position)) > margin, $"{id} : porte {door.Id}");
            foreach (SafePoint s in Vallons.SafePoints)
                Assert.True(D(after, M(s.Position)) > margin, $"{id} : point sûr {s.Id}");
            // Même lieu, même niveau de départ (les quêtes qui la visent et le niveau de ses chiffres ne changent pas).
            Assert.Equal(place, Vallons.Places.Last(p => p.Min.X <= home.X && home.X <= p.Max.X && p.Min.Z <= home.Z && home.Z <= p.Max.Z).Id);
            Assert.Equal(level, Vallons.MinLevelAt(home));
        }
    }

    [Fact]
    public void Avant_elles_genaient()
    {
        // Le relevé de l'essai : chacune était à moins de sa marge d'un chemin ou d'une porte.
        foreach ((string id, (double X, double Z) before, var _, string _, int _, bool _) in Moved)
        {
            double margin = Margin(id);
            double door = Vallons.Doors.Min(d => D(before, M(d.Position)));
            Assert.True(NearestRoad(before).Edge < margin || door < margin, id);
        }
    }

    [Fact]
    public void Joignables_depuis_le_chemin_le_plus_proche()
    {
        foreach ((string id, var _, (double X, double Z) after, string _, int _, bool _) in Moved)
        {
            (double _, string road, (double X, double Z) from) = NearestRoad(after);
            // Une fenêtre autour du chemin et de la créature, avec les obstacles qui la touchent.
            double minX = Math.Min(from.X, after.X) - 40, maxX = Math.Max(from.X, after.X) + 40;
            double minZ = Math.Min(from.Z, after.Z) - 40, maxZ = Math.Max(from.Z, after.Z) + 40;
            long R(double v) => (long)Math.Round(v * 1e4);
            List<ConvexPolygon> obstacles = Vallons.Setup.Space!.Obstacles.Select(o => new ConvexPolygon(o.Points))
                .Where(o => o.MaxX >= R(minX) && o.MinX <= R(maxX) && o.MaxZ >= R(minZ) && o.MinZ <= R(maxZ)).ToList();
            var nav = new Navigator(R(minX), R(minZ), R(maxX), R(maxZ), obstacles, maxExpanded: NavSearch.MaxExpandedLimit);
            List<GroundVector>? route = nav.Route(R(0.5), R(from.X), R(from.Z), R(after.X), R(after.Z), out bool complete);
            Assert.True(route != null && complete, $"{id} : pas de chemin depuis {road}");
        }
    }

    [Fact]
    public void Embuscades_gardees()
    {
        // Le bandit de la mine reste la sentinelle du chemin de la bouche : le carreau est tenu par les bandits (lieu de niveau 18) ; le point
        // sûr de la bouche est hors de sa laisse (35 m, laisse 20 m, engagement 9 m).
        GroundVector sentinel = Vallons.PopulationOf("bandit_mine1")!.Template.Placement!.Position;
        Assert.Equal((1140, 352), M(sentinel));
        Assert.True(NearestRoad(M(sentinel)).Edge < Margin("bandit_mine1"));
        GroundVector mouth = Vallons.SafePoints.Single(s => s.Id == "bouche_de_la_mine").Position;
        Assert.True(D(M(sentinel), M(mouth)) > Vallons.PopulationOf("bandit_mine1")!.LeashRange.Raw / 1e4 + Margin("bandit_mine1"));
        // Le bandit à l'épée du lac reste bandit de grand chemin, sur le chemin du lac : la quête du hameau l'y fait chercher (« lac »), et le
        // lac des Aubes n'a aucune place à l'écart des coins de pêche (ponton de l'ouest, rive est) et des récoltes (mouches du lac).
        GroundVector lake = Vallons.PopulationOf("bandit_epee4")!.Template.Placement!.Position;
        Assert.Equal((14, -67), M(lake));
        Assert.Equal("lac", Vallons.Places.Last(p => Inside(p, lake)).Id);
        // Les loups de la nuit du pré des loups restent au pré, que traverse le chemin du moulin (nom et meute voulus).
        foreach (string wolf in new[] { "loup_nuit1", "loup_nuit2", "loup_nuit3", "loup_nuit4" })
            Assert.Contains(Vallons.Places.Where(p => p.Id == "pre_nord"), p => Inside(p, Vallons.PopulationOf(wolf)!.Template.Placement!.Position));
    }

    private static bool Inside(Place p, GroundVector at) => p.Min.X <= at.X && at.X <= p.Max.X && p.Min.Z <= at.Z && at.Z <= p.Max.Z;
}
