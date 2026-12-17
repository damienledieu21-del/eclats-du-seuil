using System.Text;
using System.Text.Json.Nodes;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.Tools.Saves;
using EdS.World;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23.13 (demande de Damien du 15 décembre 2026 : « Fait mâchefer » ; constat en jeu sur le build de main 765c817 : Mâchefer debout dans
/// l'herbe près du poste du capitaine, sans cage) : la cage de la garde autour de Mâchefer. Ses quatre côtés de barreaux sont des obstacles
/// bas de la zone des Vallons (scénario de zone 0.19.0) ; le héros n'entre pas dans la cage mais parle à Mâchefer depuis dehors (portée de
/// parole, 3 m), comme la sauvegarde d'essai « machefer » qui le pose à 2,5 m ; après le verdict du procès, la cage reste, vide, porte ouverte.
/// </summary>
[Trait("Category", "World")]
public class V32313CageTests
{
    private static readonly string Data = Path.Combine(AppContext.BaseDirectory, "data", "v0");
    private static readonly string Scenarios = Path.Combine(AppContext.BaseDirectory, "scenarios");
    private static readonly Lazy<EssaiSaveResult> Built = new(() => EssaiSave.Build(Data, Scenarios, "machefer"));

    private static AdventureSession Open(Action<JsonObject>? change = null)
    {
        string text = Built.Value.Text;
        if (change != null)
        {
            JsonObject root = JsonNode.Parse(text)!.AsObject();
            change(root);
            text = root.ToJsonString();
        }
        string folder = Path.Combine(Path.GetTempPath(), "eds_v32313_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "essai.json");
        File.WriteAllText(path, text, new UTF8Encoding(false));
        var read = EdS.Data.Json.SaveJsonReader.ReadFile(path);
        Assert.True(read.IsValid, read.Report.ToString());   // une partie refusée deviendrait une nouvelle partie
        AdventureSession a = AdventureSession.Load(Data, Scenarios, path);
        a.Advance(0.1);
        return a;
    }

    /// <summary>La partie d'essai « machefer » après le verdict (la carrière, sans marché) : procès fini, Mâchefer parti.</summary>
    private static AdventureSession AfterVerdict() => Open(root =>
    {
        JsonObject story = root["data"]!["character"]!["story"]!.AsObject();
        story["quests"]![GuardCage.Quest] = new JsonObject { ["step"] = "done", ["progress"] = 0 };
        var facts = story["facts"]!.AsArray().Select(n => (string)n!).Concat(new[] { GuardCage.VerdictFact, "fact.v323.machefer.carriere", "fact.v323.machefer.sans_marche" })
            .Distinct().OrderBy(f => f, StringComparer.Ordinal).ToList();
        story["facts"] = new JsonArray(facts.Select(f => (JsonNode)JsonValue.Create(f)!).ToArray());
        if (story["tracked"] is JsonNode tracked && (string?)tracked == GuardCage.Quest) story["tracked"] = null;
    });

    private static (double X, double Z) Where(AdventureSession a)
    {
        GroundVector p = a.World.Zone.Engine.View(a.World.CombatantId).Position!.Value;
        return (p.X.Raw / 1e4, p.Z.Raw / 1e4);
    }

    private static double ToCage(double x, double z) => Math.Sqrt((x - GuardCage.X) * (x - GuardCage.X) + (z - GuardCage.Z) * (z - GuardCage.Z));

    [Fact]
    public void Les_quatre_cotes_de_la_cage_sont_des_obstacles_bas_autour_de_la_place_de_Machefer()
    {
        AdventureSession a = Open();
        Assert.True(a.GuardCageHere);
        CombatSpace space = a.World.Definition!.Setup.Space!;
        foreach ((string id, double minX, double minZ, double maxX, double maxZ) in GuardCage.Bars)
        {
            SpaceObstacle o = Assert.Single(space.Obstacles, x => x.Id == id);
            Assert.True(o.Low);   // la vue passe entre les barreaux
            Assert.True(GuardCage.IsBar(o.Id));
            Assert.Equal(minX, o.Points.Min(p => p.X.Raw) / 1e4, 4);
            Assert.Equal(maxX, o.Points.Max(p => p.X.Raw) / 1e4, 4);
            Assert.Equal(minZ, o.Points.Min(p => p.Z.Raw) / 1e4, 4);
            Assert.Equal(maxZ, o.Points.Max(p => p.Z.Raw) / 1e4, 4);
        }
        Assert.Equal(4, space.Obstacles.Count(o => GuardCage.IsBar(o.Id)));
        // Mâchefer au milieu de la cage, avec le dégagement d'un personnage (0,5 m) jusqu'aux barreaux.
        GroundVector m = a.World.NpcPosition(a.World.Narrative!.Book.Npc(GuardCage.Npc));
        Assert.Equal((GuardCage.X, GuardCage.Z), (m.X.Raw / 1e4, m.Z.Raw / 1e4));
        Assert.True(GuardCage.Inside(GuardCage.X, GuardCage.Z));
        var walls = new ObstacleIndex(space.Obstacles.Select(o => new ConvexPolygon(o.Points)).ToArray());
        Assert.False(walls.AnyOverlapsCircle(m.X.Raw, m.Z.Raw, WorldSession.CharacterRadius.Raw));
        // Aucun autre PNJ, aucune place d'emploi du temps dans la cage ni contre ses barreaux (la place de tir de l'archer de la garde à
        // midi, le poste du capitaine) : un personnage y tient.
        foreach (EdS.Data.Story.Npc npc in a.World.Narrative.Book.Npcs.Where(n => n.Id != GuardCage.Npc && n.Zone is null))
            foreach (GroundVector p in new[] { npc.Position }.Concat(npc.Schedule.Where(s => s.Zone is null).SelectMany(s =>
                s.Rain is EdS.Data.Story.SchedulePlace rain ? new[] { s.Position, rain.Position } : new[] { s.Position })))
                if (ToCage(p.X.Raw / 1e4, p.Z.Raw / 1e4) < 6)
                {
                    Assert.False(GuardCage.Inside(p.X.Raw / 1e4, p.Z.Raw / 1e4), npc.Id);
                    Assert.False(walls.AnyOverlapsCircle(p.X.Raw, p.Z.Raw, WorldSession.CharacterRadius.Raw), npc.Id);
                }
    }

    [Fact]
    public void Depuis_dehors_on_est_toujours_a_portee_de_parole()
    {
        // Pour seize directions autour de la cage, la place franchissable la plus proche de Mâchefer (pas de 5 cm vers lui) est à moins
        // de 3 m de lui : de tous les côtés, porte comprise, on lui parle depuis l'extérieur.
        AdventureSession a = Open();
        CombatSpace space = a.World.Definition!.Setup.Space!;
        var walls = new ObstacleIndex(space.Obstacles.Select(o => new ConvexPolygon(o.Points)).ToArray());
        double range = Narrative.TalkRange.Raw / 1e4;
        for (int k = 0; k < 16; k++)
        {
            double angle = k * Math.PI / 8, dx = Math.Cos(angle), dz = Math.Sin(angle);
            double closest = double.NaN;
            for (double d = 4; d > 0; d -= 0.05)
            {
                long x = (long)Math.Round((GuardCage.X + dx * d) * 1e4), z = (long)Math.Round((GuardCage.Z + dz * d) * 1e4);
                if (walls.AnyOverlapsCircle(x, z, WorldSession.CharacterRadius.Raw)) break;
                closest = d;
            }
            Assert.InRange(closest, GuardCage.Outer + 0.5 - 0.05, range - 0.4);
        }
    }

    [Fact]
    public void Le_heros_ne_passe_pas_les_barreaux_et_parle_a_Machefer_depuis_dehors()
    {
        AdventureSession a = Open();
        GuardCageState state = a.GuardCageNow()!.Value;
        Assert.True(state.Occupied);
        Assert.False(state.DoorOpen);
        Assert.False(state.Verdict);
        // La sauvegarde d'essai pose le héros à 2,5 m, dehors, du côté de la place du village (à l'ouest).
        (double x0, double z0) = Where(a);
        Assert.Equal(2.5, ToCage(x0, z0), 2);
        Assert.False(GuardCage.Inside(x0, z0));
        // Il marche droit sur Mâchefer pendant 3 s : les barreaux l'arrêtent dehors.
        for (int i = 0; i < 60; i++)
        {
            (double x, double z) = Where(a);
            a.Combat.SetMove(GuardCage.X - x, GuardCage.Z - z);
            a.Advance(0.05);
            (x, z) = Where(a);
            Assert.False(GuardCage.Inside(x, z));
            Assert.True(ToCage(x, z) >= GuardCage.Outer + 0.5 - 0.01, $"({x} ; {z})");
        }
        a.Combat.SetMove(0, 0);
        a.Advance(0.05);
        (double x1, double z1) = Where(a);
        Assert.True(ToCage(x1, z1) < 2.0);   // il est venu contre les barreaux
        // Et lui parle à travers : le marché du procès.
        Assert.Equal(DialogueRefusal.None, a.World.Talk(GuardCage.Npc, out DialogueView? view));
        Assert.Equal("v323_marche", view!.Node);
        a.CloseDialogue();
    }

    [Fact]
    public void Apres_le_verdict_la_cage_reste_vide_porte_ouverte()
    {
        AdventureSession a = AfterVerdict();
        Assert.True(a.World.Narrative!.Knows(GuardCage.VerdictFact));
        Assert.True(a.World.Narrative.IsDone(GuardCage.Quest));
        Assert.True(a.World.NpcAway(a.World.Narrative.Book.Npc(GuardCage.Npc)));
        Assert.True(a.GuardCageHere);
        GuardCageState state = a.GuardCageNow()!.Value;
        Assert.False(state.Occupied);
        Assert.True(state.DoorOpen);
        Assert.True(state.Verdict);
        Assert.NotEqual(DialogueRefusal.None, a.World.Talk(GuardCage.Npc, out _));
        // Les barreaux restent (la cage est vide, pas démontée) : le héros n'y entre toujours pas.
        Assert.Equal(4, a.World.Definition!.Setup.Space!.Obstacles.Count(o => GuardCage.IsBar(o.Id)));
    }

    [Fact]
    public void Machefer_n_a_pas_d_emploi_du_temps_il_reste_dans_sa_cage_a_toute_heure()
    {
        AdventureSession a = Open();
        EdS.Data.Story.Npc npc = a.World.Narrative!.Book.Npc(GuardCage.Npc);
        Assert.Empty(npc.Schedule);
        Assert.Empty(npc.Festivals);
        // Sa place ne dépend d'aucune heure : quelques minutes du monde plus tard, il est toujours au milieu de la cage.
        for (int i = 0; i < 4; i++)
        {
            a.Advance(5);
            GroundVector p = a.World.NpcPosition(npc);
            Assert.True(GuardCage.Inside(p.X.Raw / 1e4, p.Z.Raw / 1e4));
            Assert.False(a.World.NpcAway(npc));
        }
    }

    /// <summary>Navigation des créatures (V2.8) sur toute la place du village, avec les obstacles de la zone (la cage comprise).</summary>
    private static Navigator Square(AdventureSession a) =>
        new Navigator(-400_000, -400_000, 200_000, 200_000, a.World.Definition!.Setup.Space!.Obstacles.Select(o => new ConvexPolygon(o.Points)).ToArray());

    /// <summary>
    /// Relecture indépendante de la PR #385 : la cage barre la ligne droite de la place du village (point sûr, −18 ; −12) au gué du moulin
    /// (3 ; −11), mais on la contourne. Une créature (navigation des créatures, emprise d'un loup) trouve un chemin complet et libre ; le
    /// héros qui va droit au gué glisse le long des barreaux et arrive.
    /// </summary>
    [Fact]
    public void De_la_place_au_gue_du_moulin_on_contourne_la_cage()
    {
        AdventureSession a = Open();
        Navigator nav = Square(a);
        long fromX = -180_000, fromZ = -120_000, toX = 30_000, toZ = -110_000;
        // Une créature : la ligne droite est barrée, le chemin contourne et arrive au gué.
        long wolf = 6_000;
        Assert.False(nav.Clear(fromX, fromZ, toX, toZ, wolf));
        Assert.Equal(NavSteer.Path, nav.Steer(wolf, fromX, fromZ, toX, toZ, out _, out _));
        List<GroundVector> route = nav.Route(wolf, fromX, fromZ, toX, toZ, out bool complete)!;
        Assert.True(complete);
        Assert.Equal(GroundVector.FromRaw(toX, toZ), route[^1]);
        long ax = fromX, az = fromZ;
        foreach (GroundVector p in route)
        {
            Assert.True(nav.Clear(ax, az, p.X.Raw, p.Z.Raw, wolf), $"segment jusqu'à {p} dans un mur");
            (ax, az) = (p.X.Raw, p.Z.Raw);
        }

        // Le héros : d'abord au point sûr de la place (à l'ouest, rien ne barre), puis droit vers le gué : il bute sur les barreaux, glisse
        // le long de la cage (sans jamais y entrer) et arrive.
        Assert.True(Walk(a, new[] { GroundVector.FromRaw(fromX, fromZ) }, 20));
        Assert.True(Walk(a, new[] { GroundVector.FromRaw(toX, toZ) }, 20), $"héros resté en {Where(a)}");
    }

    /// <summary>Le héros suit les points de passage (pas de 50 ms), au plus <paramref name="seconds"/> s ; vrai s'il atteint le dernier à 0,3 m.</summary>
    private static bool Walk(AdventureSession a, IReadOnlyList<GroundVector> points, double seconds)
    {
        int next = 0;
        for (int i = 0; i < seconds * 20; i++)
        {
            (double x, double z) = Where(a);
            Assert.False(GuardCage.Inside(x, z));
            double px = points[next].X.Raw / 1e4, pz = points[next].Z.Raw / 1e4, d = Math.Sqrt((px - x) * (px - x) + (pz - z) * (pz - z));
            if (d <= 0.3)
            {
                if (++next == points.Count)
                {
                    a.Combat.SetMove(0, 0);
                    a.Advance(0.05);
                    return true;
                }
                continue;
            }
            a.Combat.SetMove(px - x, pz - z);
            a.Advance(0.05);
        }
        a.Combat.SetMove(0, 0);
        a.Advance(0.05);
        return false;
    }

    /// <summary>
    /// Revue Codex de la PR #385 (P2) : une partie sauvegardée avant la cage (sauvegarde v40 ou v41, place exacte de reprise de la V3.23.11)
    /// avec le héros là où est maintenant la cage reprenait dans la cage fermée (la place ne touche aucun obstacle : seule l'emprise était
    /// regardée). Une place enfermée ne vaut pas : la partie reprend au point sûr (la place du village), dehors.
    /// </summary>
    [Theory]
    [InlineData(-5.0, -11.0)]   // au centre, la place de Mâchefer
    [InlineData(-4.4, -11.5)]   // dans un coin, à 0,6 m et plus des barreaux
    public void Une_ancienne_place_de_reprise_dans_la_cage_ramene_au_point_sur(double x, double z)
    {
        AdventureSession a = Open(root =>
        {
            JsonObject resume = root["data"]!["resume"]!.AsObject();
            resume["position"] = new JsonObject { ["at"] = new JsonArray(x, z), ["facing"] = new JsonArray(1, 0) };
        });
        (double hx, double hz) = Where(a);
        Assert.False(GuardCage.Inside(hx, hz), $"repris dans la cage en ({hx} ; {hz})");
        Assert.True(ToCage(hx, hz) > 8, $"pas au point sûr : ({hx} ; {hz})");   // la place du village (−18 ; −12), à 13 m
        // La même place, juste hors de la cage (celle de la sauvegarde d'essai), vaut toujours : reprise exacte.
        (double ox, double oz) = Where(Open());
        Assert.Equal((GuardCage.X - 2.5, GuardCage.Z), (ox, oz));
    }

    [Fact]
    public void Place_de_depart_de_l_essai_regarde_Machefer_par_dessus_les_barreaux()
    {
        EssaiPlace place = EssaiSave.Places.Single(p => p.Id == "machefer");
        Assert.Equal(1.5, EssaiSave.ApproachView(place));
        Assert.True(EssaiSave.ApproachView(place) > GuardCage.Outer);   // la vue s'arrête avant les barreaux
        Assert.Equal(1.0, EssaiSave.ApproachView(EssaiSave.Places.Single(p => p.Id == "chenil")));
    }
}
