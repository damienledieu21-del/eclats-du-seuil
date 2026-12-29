using System.Text;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Stalls;
using EdS.Data.Story;
using EdS.Runtime;
using EdS.Tools.Saves;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;
using P = EdS.Runtime.StallMesh.P;

namespace EdS.Data.Tests;

/// <summary>
/// V3.25.5 (« Des noces au Bourg », docs/PLAN_MARIAGE.md) : le décor et la mise en scène des noces, sans Unity : quand la noce se montre et quand elle disparaît,
/// ce que montrent les pièces livrées, la cérémonie jouée réplique par réplique, des places libres et un passage pour le héros, des maillages sains dans leur
/// budget, les habitants du décor qui laissent la place, la musique.
/// </summary>
[Trait("Category", "World")]
public sealed class V3255DecorNocesTests : IDisposable
{
    private const string F = WeddingLooks.Fact, Anselme = WeddingLooks.Priest, Him = WeddingLooks.Groom, Her = WeddingLooks.Bride, Aldric = WeddingLooks.Aldric, Thibaut = WeddingLooks.Thibaut;
    private static readonly string Scenarios = Path.Combine(AppContext.BaseDirectory, "scenarios");
    private static readonly Func<double, double, double> Flat = (_, _) => 0, Slope = (x, z) => 2 + 0.05 * Math.Sin(x) + 0.04 * Math.Cos(z);
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v3255_" + Guid.NewGuid().ToString("N"));

    public V3255DecorNocesTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private string Saved(string place)
    {
        string path = Path.Combine(_folder, place + ".json");
        if (!File.Exists(path)) File.WriteAllText(path, EssaiSave.Build(DataDirectory, Scenarios, place).Text, new UTF8Encoding(false));
        return path;
    }

    private AdventureSession Open(string place)
    {
        AdventureSession a = AdventureSession.Load(DataDirectory, Scenarios, Saved(place));
        a.Advance(0.05);
        return a;
    }

    /// <summary>Le même lieu d'essai, repris <paramref name="minutes"/> minutes du monde plus tard (la partie rechargée).</summary>
    private AdventureSession Later(string place, int minutes)
    {
        WorldSave s = SaveJsonReader.ReadFile(Saved(place)).Save!;
        long tick = s.WorldTick + (EssaiSave.TickAt(1, minutes % 1440) - EssaiSave.TickAt(1, 0)) + minutes / 1440 * (EssaiSave.TickAt(2, 0) - EssaiSave.TickAt(1, 0));
        string path = Path.Combine(_folder, Guid.NewGuid().ToString("N") + ".json");
        SaveStore.Write(path, new WorldSave(s.Zone, tick, 0, new[] { PlayerCharacters.PlacesKey }, s.Character!).WithResume(s.Resume));
        AdventureSession a = AdventureSession.Load(DataDirectory, Scenarios, path);
        a.Advance(0.05);
        return a;
    }

    private static WeddingScene Scene(string? node, bool bell, params string[] facts) =>
        new(WeddingLooks.MomentOf(facts.Contains("maries"), node), node ?? "", f => facts.Contains(f.StartsWith(F, StringComparison.Ordinal) ? f.Substring(F.Length) : f), bell, false);

    private static readonly string[] All = { "bancs", "bancs.main", "piece_montee", "piece_montee.main", "fers", "poissons", "elixirs", "lanternes", "temoin.aldric" };

    // --- Quand -----------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void La_noce_ne_se_montre_que_son_jour_de_dix_heures_a_minuit()
    {
        foreach (string place in new[] { EssaiSave.WeddingOfferPlace, EssaiSave.WeddingPriestPlace, EssaiSave.WeddingAldricPlace, EssaiSave.WeddingProvostPlace, EssaiSave.WeddingReadyPlace })
            Assert.Null(Open(place).WeddingNow);
        Assert.Equal(WeddingMoment.Morning, Open(EssaiSave.WeddingMorningPlace).WeddingNow!.Moment);
        Assert.Equal(WeddingMoment.Party, Open(EssaiSave.WeddingFeastPlace).WeddingNow!.Moment);
        Assert.Equal(WeddingMoment.Party, Later(EssaiSave.WeddingFarewellPlace, 110).WeddingNow!.Moment);   // 23 h 50
        Assert.Null(Later(EssaiSave.WeddingFarewellPlace, 125).WeddingNow);                                    // 0 h 05, le lendemain
        Assert.Null(Later(EssaiSave.WeddingFeastPlace, 1440).WeddingNow);
        Assert.Null(Later(EssaiSave.WeddingFeastPlace, 1440).WeddingPoseOf(Him, 0));
    }

    [Fact]
    public void Le_jour_manque_tout_disparait_et_revient_au_jour_suivant()
    {
        bool gone = false, back = false;
        for (int day = 1; day <= 12 && !back; day++)
        {
            AdventureSession a = Later(EssaiSave.WeddingMorningPlace, day * 1440);
            bool today = a.World.OccasionDay(WeddingLooks.Feast) == a.World.Zone.Time.Day && !a.World.RedNightHere;
            Assert.Equal(today, a.WeddingNow != null);
            gone |= !today;
            back = gone && today;
        }
        Assert.True(gone && back, "la noce remise n'est pas partie, ou pas revenue");
    }

    // --- Ce qui a été livré ---------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Les_pieces_livrees_se_voient_et_ce_qui_manque_ne_s_affiche_pas()
    {
        WeddingScene rich = Open(EssaiSave.WeddingVowsPlace).WeddingNow!, plain = Open(EssaiSave.WeddingOtherVowsPlace).WeddingNow!;
        Assert.True(rich is { Benches: true, Cake: true, CakeByHand: true, Horseshoes: true, Elixirs: true, CopperLanterns: true, Fish: 6, Witness: Thibaut });
        Assert.True(plain is { Benches: true, Cake: true, CakeByHand: false, Horseshoes: false, Elixirs: false, CopperLanterns: false, Fish: 0, Witness: Aldric });
        Assert.Equal(5, Open(EssaiSave.WeddingFeastPlace).WeddingNow!.Fish);   // « J'en ai compté cinq. »

        int Decor(params string[] facts) => WeddingBuild.Decor(Scene(null, true, facts), false, false, Flat).TriangleCount;
        int Table(params string[] facts) => WeddingBuild.Table(Scene(null, true, facts), Flat).TriangleCount;
        int bare = Decor(), table = Table();
        foreach (string piece in new[] { "bancs", "fers", "lanternes" }) Assert.True(Decor(piece) > bare, piece);
        Assert.True(Decor("bancs", "bancs.main") > Decor("bancs"));
        foreach (string piece in new[] { "piece_montee", "poissons", "elixirs" })
        {
            Assert.True(Table(piece) > table, piece);
            Assert.Equal(bare, Decor(piece));
        }
        Assert.True(Table("piece_montee", "piece_montee.main") > Table("piece_montee"));
        Assert.True(Table("piece_montee", "fete.gateau") < Table("piece_montee"));   // « Il n'en reste rien. »
        Assert.True(WeddingBuild.Decor(Scene(null, false), false, false, Flat).TriangleCount > bare);   // la marmite, sans cloche
        // Rien n'est refait si rien ne change ; le banquet ne refait pas le décor.
        Assert.Equal(Scene(null, true, All).DecorKey, Scene(null, true, All.Append("maries").ToArray()).DecorKey);
        AdventureSession same = Open(EssaiSave.WeddingFeastPlace);
        Assert.Same(same.WeddingNow, same.WeddingNow);
    }

    // --- La cérémonie ---------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Les_repliques_de_la_mise_en_scene_existent_dans_l_histoire()
    {
        StoryBook story = V11TestData.Book(V3252TestData.Zone.Value);
        Dialogue d = story.Dialogue(story.Npc(Anselme).Dialogue);
        foreach (string node in new[] { WeddingLooks.EntranceNode, WeddingLooks.ArmNode, WeddingLooks.WaitNode, WeddingLooks.PlacesNode, WeddingLooks.SpeechNode, WeddingLooks.RingsNode, WeddingLooks.HisNode,
            WeddingLooks.HersNode, WeddingLooks.WordNode, WeddingLooks.AfterPrefix + "emu", WeddingLooks.AfterPrefix + "drole", WeddingLooks.AfterPrefix + "solennel", WeddingLooks.EndNode })
        {
            Assert.Contains(d.Nodes, n => n.Id == node);
            Assert.True(new WeddingScene(WeddingLooks.MomentOf(false, node), node, _ => false, true, false).Ceremony, node);
        }
        Assert.Contains(story.Festivals, f => f.Id == WeddingLooks.Feast && f.Occasion!.Done == WeddingLooks.Married);
        Assert.Contains(story.Quests, q => q.Id == WeddingLooks.BellQuest);
        foreach (string npc in new[] { Anselme, Him, Her, Aldric, Thibaut, WeddingLooks.Lison, WeddingLooks.Baker, WeddingLooks.Innkeeper }) Assert.NotNull(story.Festival(WeddingLooks.Feast).Guest(npc));
        Assert.Equal(4, story.Festival(WeddingLooks.Feast).Guests.Where(g => g.Activity == WeddingLooks.DanceActivity).Select(g => g.Npc).Distinct().Count());
    }

    [Theory]
    [InlineData(EssaiSave.WeddingVowsPlace, Thibaut)]
    [InlineData(EssaiSave.WeddingOtherVowsPlace, Aldric)]
    public void La_ceremonie_se_voit_replique_par_replique(string place, string witness)
    {
        AdventureSession a = Open(place);
        Narrative n = a.World.Narrative!;
        WeddingPose Pose(string npc, double shown = -1121.4) => a.WeddingPoseOf(npc, shown) ?? throw new Xunit.Sdk.XunitException(npc + " n'est pas là");
        void Next(int choice)
        {
            Assert.Equal(DialogueRefusal.None, a.World.Choose(n.Open!.Options[choice].Index, out _, out _));
        }
        Assert.Equal(-1121.4, Pose(Her).X, 3);
        Assert.False(Pose(Him).Firm);
        Assert.Equal(DialogueRefusal.None, a.World.Talk(Anselme, out _));
        Assert.Equal(WeddingMoment.Morning, a.WeddingNow!.Moment);   // « Je commence ? » : pas encore
        Next(0);
        Assert.Equal(WeddingMoment.Entrance, a.WeddingNow!.Moment);
        Assert.Equal(WeddingLooks.TurnX, Pose(Her).X, 3);
        Assert.Equal(WeddingGaze.Bride, Pose(Him).Gaze);
        Assert.Equal(WeddingGaze.Bride, Pose("npc.odile").Gaze);
        Next(0);
        Assert.Equal(WeddingMoment.Walk, a.WeddingNow!.Moment);
        Assert.Equal(WeddingLooks.TurnX, Pose(Her, -1115).X, 3);       // le tournant d'abord : jamais à travers l'étal de l'officine
        Assert.Equal(WeddingLooks.BrideX, Pose(Her, WeddingLooks.TurnX).X, 3);
        Next(0);
        Assert.Equal(WeddingLooks.PlacesNode, a.WeddingNow!.Node);
        Assert.True(Math.Abs(Pose(Thibaut).X - WeddingLooks.EmptySeats[1].X) < 0.01, "Thibaut ne va pas au banc");
        Next(0);
        FestivalGuest standing = V11TestData.Book(V3252TestData.Zone.Value).Festival(WeddingLooks.Feast).Guest(witness, f => f == F + "temoin." + (witness == Aldric ? "aldric" : "thibaut"))!;
        Assert.Equal(standing.Position.X.Raw / 10000.0, Pose(witness).X, 3);
        Assert.InRange(Pose(witness).X - Pose(Him).X, 0.8, 2.2);        // à côté du marié
        string closed = n.OpenNode!;
        while (n.OpenNode != WeddingLooks.EndNode)
        {
            Assert.Equal(WeddingMoment.Vows, a.WeddingNow!.Moment);
            Assert.True(a.WeddingNow!.Quiet);
            Next(0);
            Assert.NotEqual(closed, n.OpenNode);
            closed = n.OpenNode!;
        }
        // Mariés dans l'histoire, mais personne n'a encore bougé : le baiser, devant frère Anselme.
        Assert.True(n.Knows(WeddingLooks.Married));
        Assert.Equal(WeddingMoment.Kiss, a.WeddingNow!.Moment);
        Assert.InRange(Pose(Him).X - Pose(Her).X, 0.4, 0.7);
        Assert.Equal(Pose(Him).Z, Pose(Her).Z, 6);
        Assert.InRange(Pose(Anselme).X, -1104.5, -1104.3);
        Assert.True(Pose(Aldric).EyesDown);
        Assert.Equal(VillagerActivity.Wave, Pose("npc.odile").Play);
        Next(0);
        Assert.Equal(WeddingMoment.Party, a.WeddingNow!.Moment);
        Assert.Equal(-1093.2, Pose(Her).X, 3);
        foreach (string dancer in new[] { "npc.habitant", WeddingLooks.Lison, "npc.maelle" }) Assert.Equal(VillagerActivity.Dance, Pose(dancer).Play);
        Assert.Null(Pose(Aldric).Play);   // il garde encore le buffet
        Assert.Null(a.WeddingPoseOf("npc.renart", 0));
    }

    [Fact]
    public void Interrompue_elle_retourne_devant_la_guilde_par_le_meme_chemin()
    {
        AdventureSession a = Open(EssaiSave.WeddingVowsPlace);
        Narrative n = a.World.Narrative!;
        a.World.Talk(Anselme, out _);
        for (int i = 0; i < 4; i++) a.World.Choose(n.Open!.Options[0].Index, out _, out _);
        Assert.Equal(WeddingMoment.Vows, a.WeddingNow!.Moment);
        n.Close();
        Assert.Equal(WeddingMoment.Morning, a.WeddingNow!.Moment);
        Assert.Equal(WeddingLooks.TurnX, a.WeddingPoseOf(Her, WeddingLooks.BrideX)!.Value.X, 3);
        Assert.Equal(-1121.4, a.WeddingPoseOf(Her, WeddingLooks.TurnX)!.Value.X, 3);
    }

    [Fact]
    public void Le_plan_court_tourne_vers_sa_cible_sans_la_depasser_et_s_arrete()
    {
        foreach ((double from, double to) in new[] { (10.0, 100.0), (170.0, -170.0), (-90.0, -91.0), (0.0, 180.0) })
        {
            double yaw = from, left = Math.Abs(Locomotion.Wrap(to - from));
            for (int i = 0; i < 600; i++)
            {
                double step = WeddingLooks.ShotStep(yaw, to, 1 / 60.0);
                Assert.True(Math.Abs(step) <= WeddingLooks.ShotSpeed / 60 + 1e-9);
                yaw += step;
                double now = Math.Abs(Locomotion.Wrap(to - yaw));
                Assert.True(now <= left + 1e-9);
                left = now;
            }
            Assert.True(left < 1.6, from + " → " + to);
        }
        Assert.Equal(0, WeddingLooks.ShotStep(0, 90, 0));
        Assert.Null(WeddingLooks.Shot("accueil"));
        Assert.Equal(WeddingGaze.Couple, WeddingLooks.Shot(WeddingLooks.EndNode));
    }

    // --- Des places libres ---------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Rien_dans_un_obstacle_sur_un_etal_devant_une_porte_ni_sur_quelqu_un()
    {
        AdventureSession a = Open(EssaiSave.WeddingMorningPlace);
        AdventureMap map = a.RegionMap!.Whole;
        var walls = map.Obstacles.Select(o => (o.Id, Points: (IReadOnlyList<(double X, double Z)>)o.Points.Select(q => (q.X.Raw / 10000.0, q.Z.Raw / 10000.0)).ToList())).ToList();
        // Tous ceux qui se tiennent là ce jour-là : les invités, les autres PNJ à toute heure, les points sûrs ; pas les invités des autres fêtes.
        StoryBook story = V11TestData.Book(V3252TestData.Zone.Value);
        var elsewhere = story.Festivals.Where(f => f.Id != WeddingLooks.Feast).SelectMany(f => f.Guests).Select(g => (g.Position.X.Raw / 10000.0, g.Position.Z.Raw / 10000.0)).ToHashSet();
        elsewhere.ExceptWith(story.Festival(WeddingLooks.Feast).Guests.Select(g => (g.Position.X.Raw / 10000.0, g.Position.Z.Raw / 10000.0)));
        IReadOnlyList<(double X, double Z)> around = a.FeastAvoid().Where(q => !elsewhere.Contains(q)).ToList();
        Assert.True(around.Count > 200);
        var wrong = new List<string>();
        foreach (WeddingPiece p in WeddingLooks.Pieces(false))
        {
            foreach ((double x, double z) in Rim(p))
            {
                foreach ((string id, IReadOnlyList<(double X, double Z)> points) in walls)
                    if (StyleRules.InsideDistance(x, z, points) > -0.15) wrong.Add($"{p.Id} dans {id}");
                foreach (ArtisanStall s in a.StallsBook!.Stalls)
                    if (InStall(s, x, z, 0.3)) wrong.Add($"{p.Id} sur l'étal {s.Id}");
            }
            foreach (MapDoor d in map.Doors)
                if (p.Distance(d.X, d.Z) < 1.5) wrong.Add($"{p.Id} devant la porte {d.Building}");
            foreach ((double x, double z) in around)
                if (p.Distance(x, z) < 0.22) wrong.Add($"{p.Id} sur la place d'un PNJ ({x} ; {z}) à {p.Distance(x, z):0.00}");
            if (p.Distance(a.ChronicleBook!.Board.At.X.Raw / 10000.0, a.ChronicleBook.Board.At.Z.Raw / 10000.0) < 1.1) wrong.Add(p.Id + " contre le panneau de la chronique");
            foreach (WeddingPiece q in WeddingLooks.Pieces(false))
                if (q.Id != p.Id && Rim(q).Any(r => p.Distance(r.X, r.Z) < 0.02)) wrong.Add($"{p.Id} dans {q.Id}");
        }
        Assert.True(wrong.Count == 0, string.Join("\n", wrong.Distinct()));
        // Les places des mariés pendant les vœux, hors de tout, et l'arche bien plus large qu'eux.
        foreach ((double x, double z) in new[] { (WeddingLooks.BrideX, WeddingLooks.AltarZ), (WeddingLooks.GroomX, WeddingLooks.AltarZ), (WeddingLooks.TurnX, WeddingLooks.TurnZ) })
            Assert.All(WeddingLooks.Pieces(false), p => Assert.True(p.Distance(x, z) > 0.45, p.Id));
        // « Trente-deux places assises. J'ai recompté : trente-deux. »
        Assert.Equal(32, WeddingLooks.Benches.Count * WeddingLooks.SeatsPerBench);
        Assert.Equal(2, WeddingLooks.EmptySeats.Count);
        Assert.All(WeddingLooks.EmptySeats, s => Assert.Equal(0, WeddingLooks.Benches[0].Distance(s.X, s.Z), 6));
    }

    private static IEnumerable<(double X, double Z)> Rim(WeddingPiece p)
    {
        double a = p.Yaw * Math.PI / 180;
        for (int i = 0; i <= 8; i++)
            for (int j = 0; j <= 4; j++)
            {
                double u = (i / 8.0 - 0.5) * p.Width, v = (j / 4.0 - 0.5) * p.Depth;
                yield return (p.X + u * Math.Cos(a) + v * Math.Sin(a), p.Z - u * Math.Sin(a) + v * Math.Cos(a));
            }
    }

    private static bool InStall(ArtisanStall s, double x, double z, double margin)
    {
        double dx = x - s.At.X.Raw / 10000.0, dz = z - s.At.Z.Raw / 10000.0, fx = s.Facing.X.Raw / 10000.0, fz = s.Facing.Z.Raw / 10000.0;
        return Math.Abs(dx * fx + dz * fz) < 1.1 + margin && Math.Abs(dx * fz - dz * fx) < 1.5 + margin;
    }

    [Fact]
    public void Le_heros_passe_partout_entre_les_invites_et_le_decor()
    {
        AdventureSession a = Open(EssaiSave.WeddingMorningPlace);
        AdventureMap map = a.RegionMap!.Whole;
        IReadOnlyList<FestivalGuest> guests = V11TestData.Book(V3252TestData.Zone.Value).Festival(WeddingLooks.Feast).Guests;
        var walls = map.Obstacles.Select(o => (IReadOnlyList<(double X, double Z)>)o.Points.Select(q => (q.X.Raw / 10000.0, q.Z.Raw / 10000.0)).ToList())
            .Where(p => p.Any(q => q.X > -1135 && q.X < -1070 && q.Z > -65 && q.Z < -10)).ToList();
        IReadOnlyList<WeddingPiece> pieces = WeddingLooks.Pieces(false);
        foreach (bool married in new[] { false, true })
        {
            var people = guests.GroupBy(g => g.Npc).Select(g => married ? g.First(x => x.When.Allows(f => f == WeddingLooks.Married)) : g.First(x => x.When.Allows(_ => false)))
                .Select(g => (X: g.Position.X.Raw / 10000.0, Z: g.Position.Z.Raw / 10000.0)).ToList();
            // Un corps de 0,35 m de rayon, qui laisse 0,1 m aux objets et ne traverse personne.
            bool Free(double x, double z) => walls.All(w => StyleRules.InsideDistance(x, z, w) < -0.35) && pieces.All(p => p.Distance(x, z) > 0.45)
                && people.All(q => (q.X - x) * (q.X - x) + (q.Z - z) * (q.Z - z) > 0.7 * 0.7) && !a.StallsBook!.Stalls.Any(s => InStall(s, x, z, 0.35));
            const double step = 0.1, x0 = -1128, z0 = -56;
            int w = 470, h = 380;
            var seen = new bool[w, h];
            var queue = new Queue<(int, int)>();
            (int I, int J) Cell(double x, double z) => ((int)Math.Round((x - x0) / step), (int)Math.Round((z - z0) / step));
            void Push(int i, int j)
            {
                if (i < 0 || j < 0 || i >= w || j >= h || seen[i, j] || !Free(x0 + i * step, z0 + j * step)) return;
                seen[i, j] = true;
                queue.Enqueue((i, j));
            }
            (int si, int sj) = Cell(-1125, -36);   // de la rue des boutiques, à l'ouest
            Push(si, sj);
            while (queue.Count > 0)
            {
                (int i, int j) = queue.Dequeue();
                Push(i + 1, j);
                Push(i - 1, j);
                Push(i, j + 1);
                Push(i, j - 1);
            }
            bool Reached(double x, double z, double within)
            {
                for (int i = 0; i < w; i++)
                    for (int j = 0; j < h; j++)
                        if (seen[i, j] && Math.Abs(x0 + i * step - x) <= within && Math.Abs(z0 + j * step - z) <= within) return true;
                return false;
            }
            Assert.True(Reached(-1082, -36, 0.2), "la rue du marché, à l'est, n'est plus accessible");
            Assert.True(Reached(-1093, -58 + 3, 0.6), "le sentier de l'herboristerie est bouché");
            foreach (MapDoor d in map.Doors.Where(d => d.X > -1127 && d.X < -1082 && d.Z > -56 && d.Z < -20)) Assert.True(Reached(d.X, d.Z, 1.0), "porte bouchée : " + d.Building);
            foreach ((double x, double z) in people) Assert.True(Reached(x, z, 1.6), $"personne ne peut parler à l'invité en ({x} ; {z})");
        }
    }

    // --- Des maillages sains --------------------------------------------------------------------------------------------------------------------

    private static void Sound(StallMesh m, string what, int most)
    {
        Assert.False(m.Empty, what);
        Assert.InRange(m.TriangleCount, 1, most);
        foreach (P p in m.Points) Assert.True(double.IsFinite(p.X + p.Y + p.Z), what);
        foreach (P n in m.Normals) Assert.InRange(n.Length, 0.999, 1.001);
        foreach ((double u, double v) in m.Uvs) Assert.True(u is >= 0 and <= 1 && v is >= 0 and <= 1, what);
        int against = 0;
        for (int i = 0; i < m.Triangles.Count; i += 3)
        {
            int a = m.Triangles[i], b = m.Triangles[i + 1], c = m.Triangles[i + 2];
            P n = P.Cross(m.Points[b] - m.Points[a], m.Points[c] - m.Points[a]);
            if (P.Dot(n, m.Normals[a] + m.Normals[b] + m.Normals[c]) < 0) against++;
        }
        Assert.True(against <= m.TriangleCount / 100, $"{what} : {against} faces à l'envers");
    }

    [Fact]
    public void Trois_maillages_sains_dans_leur_budget_et_toujours_les_memes()
    {
        foreach (string[] facts in new[] { Array.Empty<string>(), All, new[] { "bancs", "piece_montee", "poissons" } })
            foreach (bool bell in new[] { false, true })
            {
                WeddingScene s = Scene(null, bell, facts);
                Sound(WeddingBuild.Decor(s, true, true, Slope), "décor", WeddingBuild.MostDecor);
                Sound(WeddingBuild.Table(s, Slope), "banquet", WeddingBuild.MostTable);
                Sound(WeddingBuild.Glow(s, Slope), "lueurs", WeddingBuild.MostGlow);
            }
        Sound(WeddingBuild.Sash(true), "écharpe blanche", 700);
        Sound(WeddingBuild.Sash(false), "écharpe rouge", 700);
        Sound(WeddingBuild.Bouquet(), "bouquet", 700);
        Sound(WeddingBuild.Crown(), "couronne", 700);
        Sound(WeddingBuild.Favour(), "fleur du témoin", 700);
        Sound(WeddingBuild.KeptBench(), "banc des noces", 900);   // V3.25.6 : ce qui reste le lendemain
        Sound(WeddingBuild.KeptHorseshoes(), "fers de la guilde", 1500);
        StallMesh one = WeddingBuild.Decor(Scene(null, true, All), false, false, Slope), two = WeddingBuild.Decor(Scene(null, true, All), false, false, Slope);
        Assert.Equal(one.Points.Select(p => (p.X, p.Y, p.Z)), two.Points.Select(p => (p.X, p.Y, p.Z)));
        Assert.True(WeddingBuild.LowestGarland(Slope) > 2.3, "une guirlande trop basse");
        // Posé sur le sol affiché : rien ne flotte ni ne s'enfonce.
        double low = one.Points.Min(p => p.Y - Slope(p.X + WeddingLooks.CenterX, p.Z + WeddingLooks.CenterZ));
        Assert.InRange(low, -0.12, 0.02);
    }

    [Fact]
    public void Le_dais_couvre_tout_le_banquet_et_les_modeles_des_fetes_existent()
    {
        StallBox table = StallBox.Of(WeddingBuild.Table(Scene(null, true, All), Flat));
        var cover = WeddingLooks.Cover.Points;
        foreach (double x in new[] { table.MinX, table.MaxX })
            foreach (double z in new[] { table.MinZ, table.MaxZ }) Assert.True(StyleRules.InsideDistance(x + WeddingLooks.CenterX, z + WeddingLooks.CenterZ, cover) > 0.1);
        Assert.True(table.MaxY < WeddingLooks.DaisEave, "le gâteau crève la toile");
        Assert.True(SnowfallLooks.Roofed(WeddingLooks.Cover.Id));
        string root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "EdS.sln"))) root = Directory.GetParent(root)!.FullName;
        foreach (string code in new[] { WeddingLooks.ArchModel, WeddingLooks.BannerModel, WeddingLooks.PoleModel })
            Assert.True(File.Exists(Path.Combine(root, "unity", "Assets", "EdS", "Modeles", "Fetes", code, code + ".fbx")), code);
    }

    [Fact]
    public void Unity_branche_la_noce_et_defait_tout_apres_elle()
    {
        string root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "EdS.sln"))) root = Directory.GetParent(root)!.FullName;
        string Read(string file) => File.ReadAllText(Path.Combine(root, "unity", "Assets", "EdS", "Game", file));
        string game = Read("EdsGame.cs"), markers = Read("WorldMarkers.cs"), view = Read("WeddingView.cs"), guests = Read("WorldMarkers.Wedding.cs"), residents = Read("SpaceView.Residents.cs");
        foreach (string wired in new[] { "_wedding.Sync(a, _markers, _arena.Player, _photo.Active ? null : _camera, GameDelta);", "_wedding?.Destroy();", "wedding != null && wedding.Ceremony" })
            Assert.Contains(wired, game, StringComparison.Ordinal);
        // Ni l'étal de fête ordinaire ni les caisses de la place sous le banquet.
        Assert.Equal(3, markers.Split("FestiveDecor(adventure);").Length);
        Assert.Contains("bool usual = adventure.WeddingNow == null;", markers, StringComparison.Ordinal);
        foreach (string wired in new[] { "WeddingChanged(adventure)", "WeddingGuest(adventure, m);", "WeddingWalk(adventure, m, at.x);", "WeddingPlay(m, moving)", "Undress(m);" })
            Assert.Contains(wired, markers, StringComparison.Ordinal);
        // La noce finie : décor, lumières, sons, matières et tenues détruits.
        Assert.Contains("if (_scene != null) Forget();", view, StringComparison.Ordinal);
        foreach (string gone in new[] { "Clear(ref _decor)", "Clear(ref _table)", "Clear(ref _glow)", "Destroy(_models)", "Destroy(light.gameObject)", "Destroy(_petals.gameObject)", "Destroy(_voice.gameObject)", "Destroy(_glass)", "Destroy(_stuff)" })
            Assert.Contains(gone, view, StringComparison.Ordinal);
        Assert.Contains("Undress(m);", guests, StringComparison.Ordinal);
        Assert.Contains("WeddingLooks.ResidentCap(cap, _lifeWedding.Elixirs)", residents, StringComparison.Ordinal);
        Assert.Equal(3, residents.Split("VillageLife.At(_life, ").Length);   // le corps se crée et se place avec la même journée
        Assert.Contains("camera.PlayerTurned", view, StringComparison.Ordinal);
    }

    // --- Le monde autour --------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Les_habitants_du_decor_laissent_la_place_et_dansent_apres_les_voeux()
    {
        AdventureMap map = Open(EssaiSave.WeddingMorningPlace).RegionMap!.Whole;
        VillageWorld life = Life(map);
        IReadOnlyList<WeddingPiece> pieces = WeddingLooks.Pieces(false);
        int moved = 0;
        // Toutes leurs places dehors, de 10 h à minuit, à toute saison, sous la pluie ou non : fête, marché, jeux, chapelle, terrasse…
        foreach (Resident r in life.Residents)
            foreach (WardrobeSeason season in new[] { WardrobeSeason.Winter, WardrobeSeason.Summer })
                foreach (bool rain in new[] { false, true })
                    foreach (int minute in Enumerable.Range(0, 28).Select(i => 600 + 30 * i))
                    {
                        LifeSpot usual = VillageLife.Target(r, minute, new VillageContext(season, rain, true, false)), spot = VillageLife.Target(r, minute, new VillageContext(season, rain, true, false, wedding: WeddingCrowd.Ball));
                        if (spot.Indoors) continue;
                        if (spot.X != usual.X && spot.Place == LifePlace.Feast) moved++;
                        foreach (WeddingPiece p in pieces)
                            if (p.Distance(spot.X, spot.Z) <= 0.2) Assert.Fail($"{r.Id} dans {p.Id} ({spot.Place}, {spot.X:0.0} ; {spot.Z:0.0})");
                    }
        Assert.True(moved > 100);
        // Les habitants cèdent la place, jamais tous.
        foreach (DeviceTier tier in Enum.GetValues<DeviceTier>())
        {
            int cap = VillageLife.Cap(tier, false);
            Assert.InRange(WeddingLooks.ResidentCap(cap, false), 1, cap - 1);
            Assert.InRange(WeddingLooks.ResidentCap(cap, true), WeddingLooks.ResidentCap(cap, false), cap);
        }
        WeddingScene before = Scene(null, true, All), ball = Scene(null, true, "maries"), lively = Scene(null, true, "maries", "elixirs");
        VillagerActivity Play(WeddingScene scene, LifePlace place, VillagerActivity activity) => WeddingLooks.ResidentAt(scene.Crowd, new LifeSpot(-1085, -35, 0, place, activity, false)).Activity;
        Assert.Equal(VillagerActivity.Look, Play(before, LifePlace.Feast, VillagerActivity.Dance));
        Assert.Equal(VillagerActivity.Talk, Play(ball, LifePlace.Feast, VillagerActivity.Talk));
        Assert.Equal(VillagerActivity.Dance, Play(lively, LifePlace.Feast, VillagerActivity.Talk));
        Assert.Equal(VillagerActivity.Drink, Play(lively, LifePlace.Tavern, VillagerActivity.Drink));
        // Avec les élixirs, le bal dure jusqu'à minuit.
        Resident dancer = life.Residents.First(r => !r.Child && !r.Elder);
        int Out(bool late) => Enumerable.Range(18 * 60, 6 * 60).Count(m => VillageLife.Target(dancer, m, new VillageContext(WardrobeSeason.Summer, false, true, false, wedding: late ? WeddingCrowd.LivelyBall : WeddingCrowd.Ball)).Place == LifePlace.Feast);
        Assert.Equal(23, Out(true) - Out(false));
    }

    private static VillageWorld Life(AdventureMap map) => VillageLife.World(map, map.AreaFields(map.Roads), VillageLife.RegionAvoid(map));

    [Fact]
    public void Un_habitant_apparait_et_marche_hors_de_la_noce_sans_saut()
    {
        AdventureMap map = Open(EssaiSave.WeddingMorningPlace).RegionMap!.Whole;
        VillageWorld life = Life(map);
        IReadOnlyList<WeddingPiece> pieces = WeddingLooks.Pieces(false);
        (double X, double Z)[] couple = { (WeddingLooks.BrideX, WeddingLooks.AltarZ), (WeddingLooks.GroomX, WeddingLooks.AltarZ), (WeddingLooks.ArchX, -38.8) };
        var usual = new VillageContext(WardrobeSeason.Summer, false, true, false);
        var noce = new VillageContext(WardrobeSeason.Summer, false, true, false, wedding: WeddingCrowd.Before);
        int walking = 0, before = 0;
        foreach (Resident r in life.Residents)
        {
            LifePose? last = null;
            for (double minute = 14 * 60; minute < 24 * 60; minute += 0.25)
            {
                // Là où son corps se crée (la pose du moment, jamais une autre) est là où il marche et se tient ensuite.
                LifePose pose = VillageLife.At(life, r, minute, noce);
                if (last is LifePose from && !pose.Hidden && !from.Hidden)
                {
                    double step = Math.Sqrt((pose.X - from.X) * (pose.X - from.X) + (pose.Z - from.Z) * (pose.Z - from.Z));
                    Assert.True(step < 0.25 * VillageContext.DefaultPace * 1.3 * 2.4, $"{r.Id} saute de {step:0.0} m à {minute}");
                }
                last = pose;
                if (pose.Hidden || pose.X < -1112 || pose.X > -1084 || pose.Z < -48 || pose.Z > -28) continue;
                if (pose.Moving) walking++;
                foreach (WeddingPiece p in pieces)
                    if (p.Distance(pose.X, pose.Z) < 0.1) Assert.Fail($"{r.Id} traverse {p.Id} à {minute} ({pose.X:0.0} ; {pose.Z:0.0})");
                foreach ((double x, double z) in couple) Assert.True(Math.Abs(pose.X - x) + Math.Abs(pose.Z - z) > 2, $"{r.Id} passe entre les mariés à {minute}");
            }
            LifePose at = VillageLife.At(life, r, 18 * 60 + 45, usual);
            if (!at.Hidden && pieces.Any(p => p.Distance(at.X, at.Z) < 0.2)) before++;
        }
        Assert.True(walking > 200, "personne ne marche sur la place");
        Assert.True(before > 0, "sans la noce, ces places se tiendraient dans le décor : le test ne prouverait rien");
    }

    [Fact]
    public void La_foule_et_le_decor_ne_clignotent_pas_a_la_limite()
    {
        foreach ((double reach, Func<double, bool, bool> near) in new (double, Func<double, bool, bool>)[]
                 { (WeddingLooks.CrowdReach, (d, on) => WeddingLooks.CrowdNear(WeddingLooks.CenterX + d, WeddingLooks.CenterZ, on)), (WeddingLooks.Reach, (d, on) => WeddingLooks.InReach(WeddingLooks.CenterX + d, WeddingLooks.CenterZ, on)) })
        {
            bool on = false;
            int changes = 0;
            for (int i = 0; i < 400; i++)
            {
                bool now = near(reach + 2 * Math.Sin(i * 0.7), on);   // on piétine autour de la limite
                if (now != on) changes++;
                on = now;
            }
            Assert.Equal(1, changes);
            Assert.False(near(reach + WeddingLooks.ReachMargin + 0.1, true));
        }
    }

    [Fact]
    public void Le_plan_court_s_arrete_des_que_le_joueur_tourne_la_vue_meme_un_peu()
    {
        var shot = new WeddingShot();
        shot.Start(WeddingLooks.EntranceNode);
        Assert.Equal(WeddingGaze.Bride, shot.Target);
        Assert.True(shot.Step(1 / 60.0, false, 0, 90) > 0);
        Assert.Equal(0, shot.Step(1 / 60.0, true, 1.8, 90));   // les touches : 1,8° par image
        Assert.Null(shot.Target);
        Assert.Equal(0, shot.Step(1 / 60.0, false, 1.8, 90));   // il ne reprend pas
        shot.Start(WeddingLooks.EndNode);
        double given = 0;
        for (int i = 0; i < 300; i++) given += shot.Step(1 / 60.0, false, 0, 180);
        Assert.Null(shot.Target);   // deux secondes au plus, même sans arriver
        Assert.InRange(given, 1, WeddingLooks.ShotSeconds * WeddingLooks.ShotSpeed + 1);
        shot.Start("accueil");
        Assert.Null(shot.Target);
    }

    [Fact]
    public void La_tenue_attend_que_le_corps_soit_pose()
    {
        Assert.False(WeddingLooks.ReadyToDress(0, false));   // jamais animé : les bras en croix
        Assert.True(WeddingLooks.ReadyToDress(0.5, false));
        Assert.False(WeddingLooks.ReadyToDress(0.5, true));
        Assert.True(WeddingLooks.ReadyToDress(4, true));     // elle ne marche pas nue-tête sans fin
        // La mariée change de but en passant le tournant, à l'aller comme au retour : jamais sans changer de côté.
        AdventureSession a = Open(EssaiSave.WeddingVowsPlace);
        Narrative n = a.World.Narrative!;
        void Same()
        {
            foreach (IGrouping<int, double> side in Enumerable.Range(0, 200).Select(i => -1122 + 0.1 * i).GroupBy(WeddingLooks.SideOfTurn))
                Assert.Single(side.Select(x => a.WeddingPoseOf(Her, x)!.Value).Distinct());
        }
        Same();
        a.World.Talk(Anselme, out _);
        while (n.OpenNode != WeddingLooks.EndNode)
        {
            a.World.Choose(n.Open!.Options[0].Index, out _, out _);
            Same();
        }
    }

    [Theory]
    [InlineData(EssaiSave.WeddingOfferPlace)]
    [InlineData(EssaiSave.WeddingAldricPlace)]
    [InlineData(EssaiSave.WeddingMorningPlace)]
    [InlineData(EssaiSave.WeddingFeastPlace)]
    public void La_noce_se_lit_a_chaque_image_sans_rien_creer(string place)
    {
        AdventureSession a = Open(place);
        WeddingScene? scene = a.WeddingNow;
        for (int i = 0; i < 100; i++) scene = a.WeddingNow;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 2000; i++)
            if (!ReferenceEquals(scene, a.WeddingNow)) Assert.Fail("la noce a changé");
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 256);
    }

    [Fact]
    public void La_musique_attend_les_voeux_puis_le_banquet_et_le_bal()
    {
        AmbiencePlace Places(AdventureSession a) => a.Mood().Places & (AmbiencePlace.Festival | AmbiencePlace.Feast);
        Assert.Equal((AmbiencePlace)0, Places(Open(EssaiSave.WeddingMorningPlace)));
        Assert.Equal(AmbiencePlace.Festival | AmbiencePlace.Feast, Places(Open(EssaiSave.WeddingFeastPlace)));    // 17 h
        Assert.Equal(AmbiencePlace.Festival, Places(Open(EssaiSave.WeddingFarewellPlace)));                          // 22 h
    }

    [Fact]
    public void La_marmite_de_Lison_sonne_court_et_sans_claquement()
    {
        float[] pot = WeddingLooks.PotStrike();
        Assert.Equal(pot, WeddingLooks.PotStrike());
        Assert.All(pot, v => Assert.InRange(v, -0.81f, 0.81f));
        Assert.Contains(pot, v => Math.Abs(v) > 0.7f);
        Assert.True(Math.Abs(pot[0]) < 0.01f && Math.Abs(pot[pot.Length - 1]) < 0.01f);
        Assert.Throws<ArgumentOutOfRangeException>(() => WeddingLooks.PotStrike(10));
    }
}
