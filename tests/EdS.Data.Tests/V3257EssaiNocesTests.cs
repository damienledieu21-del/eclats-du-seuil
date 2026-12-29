using System.Text;
using EdS.Data.Story;
using EdS.Runtime;
using EdS.Tools.Saves;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;
using P = EdS.Runtime.StallMesh.P;

namespace EdS.Data.Tests;

/// <summary>
/// V3.25.7 (essai des noces dans Unity, 29 décembre 2026) : la pose calme et qui la prend, les plans de la cérémonie dégagés de tout et la main rendue au joueur,
/// l'écran pendant les vœux, la jupe que les jambes ne traversent pas, la lumière du soir en espace linéaire, les compagnons à l'écart.
/// </summary>
[Trait("Category", "World")]
public sealed class V3257EssaiNocesTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v3257_" + Guid.NewGuid().ToString("N"));

    public V3257EssaiNocesTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private AdventureSession Open(string place)
    {
        string scenarios = Path.Combine(AppContext.BaseDirectory, "scenarios"), path = Path.Combine(_folder, place + ".json");
        if (!File.Exists(path)) File.WriteAllText(path, EssaiSave.Build(DataDirectory, scenarios, place).Text, new UTF8Encoding(false));
        AdventureSession a = AdventureSession.Load(DataDirectory, scenarios, path);
        a.Advance(0.05);
        return a;
    }

    // --- 2. La caméra ---------------------------------------------------------------------------------------------------------------------------

    /// <summary>La place de chacun à la réplique ouverte ; le héros n'importe où à portée de frère Anselme.</summary>
    private static FilmStage Stage(AdventureSession a, (double X, double Z) hero, double brideShown)
    {
        var stage = new FilmStage { Walls = a.WeddingWalls(a.WeddingNow!.Bell), Bench = (WeddingLooks.BenchX, WeddingLooks.BenchZ) };
        foreach (FestivalGuest g in V11TestData.Book(V3252TestData.Zone.Value).Festival(WeddingLooks.Feast).Guests.GroupBy(g => g.Npc).Select(g => g.First()))
        {
            if (!(a.WeddingPoseOf(g.Npc, brideShown) is WeddingPose p)) continue;
            if (g.Npc == WeddingLooks.Bride) stage.Bride = (p.X, p.Z);
            else if (g.Npc == WeddingLooks.Groom) stage.Groom = (p.X, p.Z);
            else if (!(a.WeddingNow!.Node == WeddingLooks.PlacesNode && g.Npc == WeddingLooks.Thibaut)) stage.People.Add((p.X, p.Z));
        }
        stage.Armed.Add(hero);
        return stage;
    }

    private static IEnumerable<(double X, double Z)> Heroes()
    {
        foreach (double r in new[] { 1.2, 2.0, 2.8 })
            for (int i = 0; i < 16; i++)
            {
                double x = EssaiSave.AnselmeX + r * Math.Sin(i * Math.PI / 8), z = EssaiSave.AnselmeZ + r * Math.Cos(i * Math.PI / 8);
                if (z > -41.6) yield return (x, z);
            }
    }

    [Theory]
    [InlineData(EssaiSave.WeddingVowsPlace)]
    [InlineData(EssaiSave.WeddingOtherVowsPlace)]
    public void Chaque_replique_a_un_plan_degage_ou_que_se_tienne_le_heros(string place)
    {
        AdventureSession a = Open(place);
        Narrative n = a.World.Narrative!;
        a.World.Talk(WeddingLooks.Priest, out _);
        var wrong = new List<string>();
        var seen = new HashSet<WeddingFrame>();
        while (n.OpenNode != WeddingLooks.EndNode)
        {
            a.World.Choose(n.Open!.Options[0].Index, out _, out _);
            bool entering = n.OpenNode == WeddingLooks.EntranceNode || n.OpenNode == WeddingLooks.ArmNode;
            foreach (double walked in entering ? new[] { 0, 0.2, 0.4, 0.6, 0.8, 1.0, 1.3, 1.6, 1.8, 2.0 } : new[] { 2.0 })
            {
                FilmStage stage = Stage(a, default, -1121.4);
                foreach ((double X, double Z) hero in Heroes())
                {
                    stage.Armed[0] = hero;
                    // Son chemin : de la guilde au tournant (0 à 1), puis jusqu'au parvis (1 à 2).
                    double t = Math.Min(1, walked), u = Math.Max(0, walked - 1);
                    stage.Bride = u <= 0 ? (-1121.4 + (WeddingLooks.TurnX + 1121.4) * t, -38.4 + (WeddingLooks.TurnZ + 38.4) * t)
                        : (WeddingLooks.TurnX + (WeddingLooks.BrideX - WeddingLooks.TurnX) * u, WeddingLooks.TurnZ + (WeddingLooks.AltarZ - WeddingLooks.TurnZ) * u);
                    if (n.OpenNode == WeddingLooks.EndNode) (stage.Bride, stage.Groom) = ((WeddingLooks.KissBrideX, WeddingLooks.AltarZ), (WeddingLooks.KissGroomX, WeddingLooks.AltarZ));
                    if (Math.Abs(hero.X - stage.Bride.X) + Math.Abs(hero.Z - stage.Bride.Z) < 0.8 || Math.Abs(hero.X - stage.Groom.X) + Math.Abs(hero.Z - stage.Groom.Z) < 0.8) continue;
                    WeddingFrame frame = WeddingFilm.FrameOf(n.OpenNode, stage.Bride.X);
                    Assert.NotEqual(WeddingFrame.None, frame);
                    seen.Add(frame);
                    if (frame == WeddingFrame.Couple && entering && u < 0.9) continue;   // elle arrive : le plan d'avant tient encore (LeastSeconds)
                    int chosen = WeddingFilm.Choose(frame, stage);
                    if (chosen < 0) wrong.Add($"{n.OpenNode} {frame} mariée {stage.Bride.X:0.0};{stage.Bride.Z:0.0} héros {hero.X:0.0};{hero.Z:0.0}");
                    else
                    {
                        FilmShot shot = WeddingFilm.Compose(frame, chosen, stage);
                        (double X, double Z) who = frame == WeddingFrame.Him ? stage.Groom : frame == WeddingFrame.Bench ? stage.Bench : stage.Bride;
                        double d = Math.Sqrt((shot.X - who.X) * (shot.X - who.X) + (shot.Z - who.Z) * (shot.Z - who.Z));
                        Assert.InRange(d, 1.4, 6.5);   // un plan rapproché, pas des toits
                        Assert.InRange(shot.Pitch, -5, 25);
                        foreach (double aspect in new[] { 4 / 3.0, 16 / 9.0, 21 / 9.0 }) Assert.InRange(shot.Project(who.X, WeddingFilm.Eyes, who.Z, aspect).Y, 0.1, WeddingFilm.FaceFloor);
                    }
                }
            }
        }
        Assert.True(wrong.Count == 0, wrong.Count + " sans plan :\n" + string.Join("\n", wrong.Take(40)));
        Assert.Equal(7, seen.Count);
    }

    [Fact]
    public void Un_mur_un_poteau_ou_quelqu_un_devant_le_visage_ecarte_le_plan()
    {
        var stage = new FilmStage { Bride = (WeddingLooks.BrideX, WeddingLooks.AltarZ), Groom = (WeddingLooks.GroomX, WeddingLooks.AltarZ) };
        for (int i = 0; i < WeddingFilm.Places(WeddingFrame.Couple); i++) Assert.True(WeddingFilm.Clear(WeddingFrame.Couple, WeddingFilm.Compose(WeddingFrame.Couple, i, stage), stage), i.ToString());
        FilmShot shot = WeddingFilm.Compose(WeddingFrame.Couple, 0, stage);
        double mx = (shot.X + WeddingLooks.BrideX) / 2, mz = (shot.Z + WeddingLooks.AltarZ) / 2;
        stage.People.Add((mx, mz));
        Assert.False(WeddingFilm.Clear(WeddingFrame.Couple, shot, stage));
        stage.People.Clear();
        FilmWall Post(double height) => new("mat", new[] { (mx - 0.1, mz - 0.1), (mx + 0.1, mz - 0.1), (mx + 0.1, mz + 0.1), (mx - 0.1, mz + 0.1) }, height);
        stage.Walls = new[] { Post(3) };
        Assert.False(WeddingFilm.Clear(WeddingFrame.Couple, shot, stage));
        stage.Walls = new[] { Post(0.5) };   // un banc : on voit par-dessus
        Assert.True(WeddingFilm.Clear(WeddingFrame.Couple, shot, stage));
        stage.Walls = Array.Empty<FilmWall>();
        stage.People.Add((shot.X + 0.5 * Math.Sin(shot.Yaw * Math.PI / 180), shot.Z + 0.5 * Math.Cos(shot.Yaw * Math.PI / 180)));   // une épaule collée à l'objectif
        Assert.False(WeddingFilm.Clear(WeddingFrame.Couple, shot, stage));
        Assert.True(WeddingFilm.Choose(WeddingFrame.Couple, stage) > 0);
    }

    [Fact]
    public void Le_film_vient_en_douceur_et_rend_la_main_des_qu_on_la_demande()
    {
        const double image = 1 / 60.0;
        var stage = new FilmStage { Bride = (WeddingLooks.BrideX, WeddingLooks.AltarZ), Groom = (WeddingLooks.GroomX, WeddingLooks.AltarZ), Bench = (-1104.65, -34.47) };
        var film = new WeddingFilm();
        double Play(double seconds, string? node, bool turned = false)
        {
            double most = 0, last = film.Weight;
            for (double t = 0; t < seconds; t += image)
            {
                film.Update(image, node, turned, stage);
                most = Math.Max(most, Math.Abs(film.Weight - last));
                last = film.Weight;
            }
            return most;
        }
        Assert.True(Play(2, WeddingLooks.SpeechNode) < 0.05);   // sans saut
        Assert.Equal(1, film.Weight, 6);
        Assert.Equal(WeddingFrame.Couple, film.Frame);
        FilmShot couple = film.Shot;
        film.Update(image, WeddingLooks.HisNode, false, stage);
        Assert.Equal(1, film.Weight, 6);   // d'un plan à l'autre : une coupe
        Assert.NotEqual(couple.X, film.Shot.X);
        // Le joueur tourne la vue : elle est à lui en un quart de seconde, et elle le reste jusqu'à la fin de la cérémonie.
        film.Update(image, WeddingLooks.HisNode, true, stage);
        Assert.True(film.Released);
        Play(WeddingFilm.HandBackSeconds, WeddingLooks.HisNode);
        Assert.Equal(0, film.Weight, 6);
        foreach (string node in new[] { WeddingLooks.HersNode, WeddingLooks.WordNode, WeddingLooks.EndNode }) Play(2, node);
        Assert.Equal(0, film.Weight, 6);
        Play(0.1, null);
        Assert.False(film.Released);   // une autre fois, le film revient
        Play(2, WeddingLooks.SpeechNode);
        Assert.Equal(1, film.Weight, 6);
        // Dialogue fermé en route : la main tout de suite.
        Play(WeddingFilm.HandBackSeconds + 2 * image, null);
        Assert.Equal(0, film.Weight, 6);
        // « Vive les mariés ! » : la vue revient en douceur.
        Play(2, WeddingLooks.EndNode);
        Assert.Equal(WeddingFrame.Kiss, film.Frame);
        Play(WeddingFilm.OutSeconds / 2, null);
        Assert.InRange(film.Weight, 0.3, 0.7);
        Play(WeddingFilm.OutSeconds, null);
        Assert.Equal(0, film.Weight, 6);
        // Aucun plan dégagé : la vue du joueur.
        stage.Walls = new[] { new FilmWall("mur", new[] { (-1115.0, -45.0), (-1095.0, -45.0), (-1095.0, -30.0), (-1115.0, -30.0) }, 9) };
        Play(2, WeddingLooks.SpeechNode);
        Assert.Equal(0, film.Weight, 6);
        // Revue Codex de la PR #440 : dégagé d'abord, puis tout se bouche pendant la même réplique : la vue du joueur, sans aller et retour si la
        // place se libère ; la réplique suivante reprend un plan.
        IReadOnlyList<FilmWall> walls = stage.Walls;
        stage.Walls = System.Array.Empty<FilmWall>();
        Play(1, null);
        Play(3, WeddingLooks.SpeechNode);
        Assert.Equal(1, film.Weight, 6);
        stage.Walls = walls;
        Play(3, WeddingLooks.SpeechNode);
        Assert.Equal(0, film.Weight, 6);
        stage.Walls = System.Array.Empty<FilmWall>();
        Play(2, WeddingLooks.SpeechNode);
        Assert.Equal(0, film.Weight, 6);
        Play(2, WeddingLooks.EndNode);
        Assert.Equal(1, film.Weight, 6);
    }

    /// <summary>L'essai du 29 décembre 2026 : le héros là où il était, plan par plan.</summary>
    [Fact]
    public void Aux_voeux_ni_bouclier_ni_montant_devant_et_les_places_vides_a_l_image()
    {
        AdventureSession a = Open(EssaiSave.WeddingVowsPlace);
        Narrative n = a.World.Narrative!;
        a.World.Talk(WeddingLooks.Priest, out _);
        var seen = new HashSet<WeddingFrame>();
        while (n.OpenNode != WeddingLooks.EndNode)
        {
            a.World.Choose(n.Open!.Options[0].Index, out _, out _);
            if (a.WeddingNow!.Moment is not (WeddingMoment.Vows or WeddingMoment.Kiss)) continue;
            FilmStage stage = Stage(a, (-1101.9, -38.8), WeddingLooks.BrideX);
            WeddingFrame frame = WeddingFilm.FrameOf(n.OpenNode, stage.Bride.X);
            seen.Add(frame);
            foreach (double aspect in new[] { 4 / 3.0, 16 / 9.0, 21 / 9.0 })
            {
                stage.Aspect = aspect;
                FilmShot shot = WeddingFilm.Compose(frame, WeddingFilm.Choose(frame, stage), stage);
                Assert.True(WeddingFilm.Clear(frame, shot, stage), n.OpenNode);   // la règle entière, pas le repli
                Assert.False(WeddingFilm.InField(shot, -1101.9, -38.8, WeddingFilm.Gear, aspect, WeddingFilm.ArmedDistance), n.OpenNode);
                int pair = WeddingLooks.AsideFor(shot, aspect);
                foreach (int slot in new[] { 0, 1 })
                {
                    (double x, double z) = WeddingLooks.AsideSpot(pair, slot);
                    Assert.False(WeddingFilm.InField(shot, x, z, WeddingFilm.Gear, aspect, double.MaxValue), $"{n.OpenNode} : un compagnon à l'image ({aspect:0.00})");
                }
                (double X, double Y, double Depth) At((double X, double Z) p, double y) => shot.Project(p.X, y, p.Z, aspect);
                if (frame == WeddingFrame.Him || frame == WeddingFrame.Couple)
                    foreach (double post in new[] { WeddingLooks.ArchX - 1.3, WeddingLooks.ArchX + 1.3 })
                    {
                        var arch = At((post, WeddingLooks.ArchZ), 1.5);
                        double her = At(stage.Bride, 1.5).X, him = At(stage.Groom, 1.5).X;
                        if (arch.Depth > 0 && her is > 0 and < 1) Assert.False(arch.X > Math.Min(her, him) && arch.X < Math.Max(her, him), "un montant entre les mariés");
                    }
                if (frame != WeddingFrame.Bench) continue;
                foreach ((double X, double Z) seat in WeddingLooks.EmptySeats)
                {
                    var s = At(seat, WeddingFilm.Seat);
                    Assert.InRange(s.X, 0.06, 0.94);
                    Assert.InRange(s.Y, 0.4, WeddingFilm.FaceFloor);
                }
                var face = At(stage.Bench, WeddingFilm.Eyes);
                Assert.InRange(face.X, 0.06, 0.94);
                Assert.InRange(face.Y, 0.1, 0.5);
                WeddingPose thibaut = a.WeddingPoseOf(WeddingLooks.Thibaut, WeddingLooks.BrideX)!.Value;
                double looks = StyleRules.FaceYaw(thibaut.X, thibaut.Z, thibaut.LookX, thibaut.LookZ), lens = StyleRules.FaceYaw(thibaut.X, thibaut.Z, shot.X, shot.Z);
                Assert.True(Math.Abs(Locomotion.Wrap(looks - lens)) < 60, "Thibaut de dos");
                Assert.True(Math.Sqrt((thibaut.X - WeddingLooks.EmptySeats[1].X) * (thibaut.X - WeddingLooks.EmptySeats[1].X) + (thibaut.Z - WeddingLooks.EmptySeats[1].Z) * (thibaut.Z - WeddingLooks.EmptySeats[1].Z)) < 1.1);
            }
            // Aux vœux, qui parle se voit de trois quarts : la tête vers l'autre, le corps ouvert vers la caméra.
            if (frame == WeddingFrame.Him || frame == WeddingFrame.Her)
            {
                FilmShot shot = WeddingFilm.Compose(frame, WeddingFilm.Choose(frame, stage), stage);
                bool his = frame == WeddingFrame.Him;
                (double X, double Z) who = his ? stage.Groom : stage.Bride, other = his ? stage.Bride : stage.Groom;
                WeddingPose p = a.WeddingPoseOf(his ? WeddingLooks.Groom : WeddingLooks.Bride, WeddingLooks.BrideX)!.Value;
                Assert.Equal(his ? WeddingGaze.Bride : WeddingGaze.Groom, p.Gaze);
                Assert.Null(p.Play);
                double lens = StyleRules.FaceYaw(who.X, who.Z, shot.X, shot.Z), head = StyleRules.FaceYaw(who.X, who.Z, other.X, other.Z);
                Assert.True(Math.Abs(Locomotion.Wrap(head - lens)) < 60, n.OpenNode + " : visage");
                Assert.True(Math.Abs(Locomotion.Wrap(head + p.Open - lens)) < 40, n.OpenNode + " : corps");
            }
            // Au discours, les deux mariés regardent frère Anselme, donc la caméra.
            if (n.OpenNode != WeddingLooks.SpeechNode) continue;
            foreach (string npc in new[] { WeddingLooks.Bride, WeddingLooks.Groom })
            {
                WeddingPose p = a.WeddingPoseOf(npc, WeddingLooks.BrideX)!.Value;
                Assert.Equal(WeddingGaze.Point, p.Gaze);
                Assert.True(Math.Abs(Locomotion.Wrap(StyleRules.FaceYaw(p.X, p.Z, p.LookX, p.LookZ) - 180)) < 35, npc + " tourne le dos au discours");
            }
        }
        Assert.Equal(5, seen.Count);
    }

    [Fact]
    public void De_loin_la_vue_passe_par_le_noir_et_revient_d_un_coup_si_on_la_demande()
    {
        const double image = 1 / 60.0;
        var stage = new FilmStage { Bride = (WeddingLooks.BrideX, WeddingLooks.AltarZ), Groom = (WeddingLooks.GroomX, WeddingLooks.AltarZ), Bench = (WeddingLooks.BenchX, WeddingLooks.BenchZ), Eye = (-1097, 9, -52) };
        var film = new WeddingFilm();
        int cuts = 0;
        double dark = 0;
        void Play(double seconds, string? node, bool turned = false)
        {
            for (double t = 0; t < seconds; t += image)
            {
                double before = film.Weight;
                film.Update(image, node, turned, stage);
                Assert.True(film.Weight is 0 or 1, "un travelling à travers les toits");
                if (film.Weight != before && !film.Released && node != null) Assert.Equal(1, film.Black, 6);   // le saut est caché
                if (film.Cut) cuts++;
                dark = Math.Max(dark, film.Black);
            }
        }
        Play(1, WeddingLooks.SpeechNode);
        Assert.Equal((1.0, 0.0, 1, 1.0), (film.Weight, film.Black, cuts, dark));
        film.Update(image, WeddingLooks.HisNode, false, stage);
        Assert.True(film.Cut);                      // d'un plan à l'autre : une coupe franche, sans noir
        Assert.Equal(0, film.Black, 6);
        film.Update(image, WeddingLooks.HisNode, true, stage);
        Assert.Equal((0.0, 0.0), (film.Weight, film.Black));   // la main tout de suite
        Play(1, null);
        Play(0.1, WeddingLooks.SpeechNode);         // le noir monte, le joueur tourne la vue : il se lève, la vue reste la sienne
        Assert.True(film.Black > 0);
        film.Update(image, WeddingLooks.SpeechNode, true, stage);
        Play(0.5, WeddingLooks.SpeechNode);
        Assert.Equal((0.0, 0.0), (film.Weight, film.Black));
        Play(1, null);
        Play(1, WeddingLooks.EndNode);
        dark = 0;
        for (double t = 0; t < 1; t += image)       // « Vive les mariés ! » : retour par le noir
        {
            film.Update(image, null, false, stage);
            dark = Math.Max(dark, film.Black);
        }
        Assert.Equal((0.0, 0.0, 1.0), (film.Weight, film.Black, dark));
        film.Update(0.1, WeddingLooks.SpeechNode, false, stage);
        film.Stop();
        Assert.Equal((0.0, 0.0), (film.Weight, film.Black));
    }

    // --- 1. La pose de repos -----------------------------------------------------------------------------------------------------------------------

    private static readonly string[] Library = HumanLooks.CanonicalNames().ToArray(), Prepared = Library.Concat(RestPose.Recipes.Select(r => r.Name)).ToArray();

    [Fact]
    public void La_pose_calme_decale_chaque_courbe_jusqu_a_sa_valeur_et_oublie_les_buts_de_pieds()
    {
        Assert.Equal(new[] { RestPose.Calm, RestPose.Hip, RestPose.Arms }, RestPose.Recipes.Select(r => r.Name));
        foreach (RestRecipe recipe in RestPose.Recipes)
        {
            Assert.Contains(recipe.Source, Library);
            Assert.True(RestPose.IsCalm(recipe.Name));
            Assert.All(recipe.Values.Keys, k => Assert.False(RestPose.Skips(k), k));
            foreach ((string muscle, double wanted) in recipe.Values)
            {
                Assert.InRange(wanted, -1, 1);
                Assert.Equal(wanted, 0.37 + RestPose.Shift(recipe, muscle, 0.37), 9);
            }
            Assert.Equal(0, RestPose.Shift(recipe, "RootT.y", 0.9));   // le bassin garde sa hauteur
            // L'orientation d'origine : un quaternion entier, pas un corps retourné.
            Assert.Equal(new[] { 0.0, 1.0, 0.0, 0.0 }, new[] { "RootQ.x", "RootQ.y", "RootQ.z", "RootQ.w" }.Select(q => recipe.Values[q]));
        }
        foreach (string goal in new[] { "LeftFootT.x", "RightFootQ.w", "LeftHandT.y", "RightHandQ.z" }) Assert.True(RestPose.Skips(goal));
        foreach (string kept in new[] { "RootT.x", "LeftHand.Index.1 Stretched", "Left Foot Up-Down", "Left Hand In-Out" }) Assert.False(RestPose.Skips(kept));
        Assert.Equal(0.35, RestPose.Recipes[0].Values["RightHand.Index.1 Stretched"]);
        Assert.False(RestPose.Recipes[2].Values.ContainsKey("Left Arm Down-Up"));   // les bras restent croisés
        Assert.False(RestPose.IsCalm(RestPose.Fight));
    }

    [Fact]
    public void Chacun_a_sa_pose_et_sans_clip_prepare_rien_ne_change()
    {
        Assert.Null(RestPose.Idles(Library, 3));
        Assert.Equal("Idle", RestPose.Settle(Library, "Idle", 3));
        Assert.Equal("Look_FoldArms", RestPose.Settle(Library, "Look_FoldArms", 3));
        var mains = Enumerable.Range(0, 100).Select(i => RestPose.Idles(Prepared, Locomotion.Seed("habitant/" + i))!).ToList();
        Assert.All(mains, m => Assert.Equal(RestPose.Arms, m[1]));
        Assert.All(mains, m => Assert.DoesNotContain("Idle", m));
        Assert.InRange(mains.Count(m => m[0] == RestPose.Hip), 20, 60);   // des voisins ne se tiennent pas pareil
        Assert.Equal(RestPose.Arms, RestPose.Settle(Prepared, "Look_FoldArms", 0));
        foreach (string busy in new[] { "Dance", "Talk", "Walk", "Gather_Plant" }) Assert.Equal(busy, RestPose.Settle(Prepared, busy, 0));
        Assert.All(RestPose.Recipes, r => Assert.False(Locomotion.IsIdleVariant(r.Name)));   // jamais au milieu de la garde d'un combattant
        // Les choix d'avant ne prennent pas les clips nouveaux : le héros et les ennemis attendent comme avant.
        Assert.Equal("Idle", StyleRules.Clip(Prepared, StyleMotion.Idle));
        foreach (VillagerActivity activity in Enum.GetValues<VillagerActivity>())
            for (int v = 0; v < 6; v++) Assert.Equal(TownModels.VillagerClip(Library, activity, v), TownModels.VillagerClip(Prepared, activity, v));
        foreach (StyleMotion motion in Enum.GetValues<StyleMotion>()) Assert.Equal(StyleRules.Clip(Library, motion), StyleRules.Clip(Prepared, motion));
    }

    [Fact]
    public void Un_garde_en_faction_reste_pret_sauf_invite_a_la_noce()
    {
        foreach (HumanOutfit o in Enum.GetValues<HumanOutfit>())
        {
            Assert.True(RestPose.Relaxed(o, true));
            Assert.Equal(o is not (HumanOutfit.Guard or HumanOutfit.Sentinel or HumanOutfit.Bandit), RestPose.Relaxed(o, false));
        }
        Assert.True(RestPose.Relaxed(null, false));
        var peace = new PeaceWatch();
        for (double t = 0; t < 3.9; t += 0.1) Assert.False(peace.Update(true, false, 0.1));
        for (int i = 0; i < 3; i++) peace.Update(true, false, 0.1);
        Assert.True(peace.Peaceful);
        Assert.False(peace.Update(true, true, 0.1));   // un combat : en garde tout de suite
        Assert.False(peace.Update(true, false, 0.1));   // et pas de va-et-vient
        for (int i = 0; i < 50; i++) Assert.False(peace.Update(false, false, 0.1));   // hors du village
        peace.Start(true);   // partie ouverte au village : calmes dès la première image
        Assert.True(peace.Update(true, false, 1 / 60.0));
        peace.Start(true);
        Assert.False(peace.Update(true, true, 1 / 60.0));
        peace.Start(false);
        Assert.False(peace.Update(true, false, 1 / 60.0));
    }

    // --- 3. L'écran pendant la cérémonie --------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Pendant_les_voeux_rien_ne_reste_a_l_ecran_et_tout_revient_apres()
    {
        var hud = new HudPresence();
        var vows = new HudSituation { Staged = true, Reading = true, AlwaysVisible = true, VitalsBusy = true, CompanionBusy = true, Alert = true, Touch = true };
        for (int i = 0; i < 30; i++) hud.Update(vows, 1 / 60f);
        Assert.True(hud.Staged);
        Assert.All(Enum.GetValues<HudElement>(), e => Assert.Equal(0f, hud[e]));   // boussole et carte comprises, même réglé « toujours visible »
        var asked = vows;
        asked.Reveal = true;   // Alt ou la pause remontrent tout
        hud.Update(asked, 1 / 60f);
        Assert.False(hud.Staged);
        Assert.All(Enum.GetValues<HudElement>(), e => Assert.Equal(1f, hud[e]));
        for (int i = 0; i < 30; i++) hud.Update(vows, 1 / 60f);
        hud.Update(new HudSituation { Fighting = true, Staged = true }, 1 / 60f);
        Assert.All(Enum.GetValues<HudElement>(), e => Assert.Equal(1f, hud[e]));
        for (int i = 0; i < 30; i++) hud.Update(vows, 1 / 60f);
        for (int i = 0; i < 600; i++) hud.Update(new HudSituation(), 1 / 60f);
        Assert.All(Enum.GetValues<HudElement>(), e => Assert.True(hud[e] >= HudPresence.Rest(e) - 1e-4f, e.ToString()));
        // Dans tout dialogue, le seul nom de qui parle ; pendant la cérémonie, aucun.
        Assert.Equal(1f, HudPresence.SpokenName(false, "npc.pretre", "npc.pretre"));
        Assert.Equal(0f, HudPresence.SpokenName(false, "npc.pretre", "npc.odile"));
        Assert.Equal(0f, HudPresence.SpokenName(true, "npc.pretre", "npc.pretre"));
    }

    [Fact]
    public void Une_etape_annoncee_pendant_la_ceremonie_se_lit_apres_elle()
    {
        var hud = new HudPresence();
        for (int i = 0; i < 1200; i++) hud.Update(new HudSituation(), 1 / 60f);
        Assert.True(hud[HudElement.QuestText] < 0.01f);
        var vows = new HudSituation { Staged = true, Reading = true };
        for (int i = 0; i < 60; i++) hud.Update(vows, 1 / 60f);
        hud.News(HudElement.QuestText);
        Assert.Equal(0f, hud[HudElement.QuestText]);   // rien ne clignote par-dessus les vœux
        for (int i = 0; i < 600; i++) hud.Update(vows, 1 / 60f);
        Assert.Equal(0f, hud[HudElement.QuestText]);
        for (int i = 0; i < 30; i++) hud.Update(new HudSituation { Reading = true }, 1 / 60f);   // encore un dialogue : il attend
        hud.Update(new HudSituation(), 1 / 60f);
        Assert.Equal(1f, hud[HudElement.QuestText]);
        for (int i = 0; i < 60; i++) hud.Update(new HudSituation(), 1 / 60f);
        Assert.Equal(1f, hud[HudElement.QuestText]);   // le temps de le lire
        for (int i = 0; i < 1200; i++) hud.Update(new HudSituation(), 1 / 60f);
        Assert.True(hud[HudElement.QuestText] < 0.01f);
    }

    [Fact]
    public void Deux_noms_qui_se_touchent_ne_se_lisent_jamais_ensemble_le_plus_proche_gagne()
    {
        var names = new LabelLayout();
        int[] Put(params (string Key, double X, double Y, double Distance, bool Always)[] tags)
        {
            names.Clear();
            int[] at = tags.Select(t => names.Add(t.Key, t.Key, t.X, t.Y, 200, 28, -t.Distance, always: t.Always)).ToArray();
            names.Solve(0, 0, 1);
            return at.Where(names.Shown).ToArray();
        }
        Assert.Equal(new[] { 1, 2 }, Put(("anselme", 0, 0, 9, false), ("cendre", 60, 10, 4, false), ("lison", 0, 40, 12, false)));
        // Deux danseurs qui passent et repassent à la même distance : pas de clignotement ; nettement plus proche, l'autre prend la place.
        Assert.Equal(new[] { 0 }, Put(("rosalie", 0, 0, 5, false), ("aldric", 20, 5, 5.5, false)));
        Assert.Equal(new[] { 0 }, Put(("rosalie", 0, 0, 5.5, false), ("aldric", 20, 5, 5, false)));
        Assert.Equal(new[] { 1 }, Put(("rosalie", 0, 0, 7, false), ("aldric", 20, 5, 5, false)));
        // Un ennemi ou un blessé se montre toujours : les autres l'évitent.
        Assert.Equal(new[] { 1 }, Put(("rosalie", 0, 0, 1, false), ("loup", 20, 5, 30, true)));
        var random = new Random(7);
        for (int round = 0; round < 200; round++)
        {
            var tags = Enumerable.Range(0, 25).Select(i => ("n" + i, random.NextDouble() * 900, random.NextDouble() * 300, random.NextDouble() * 16, false)).ToArray();
            int[] shown = Put(tags);
            Assert.NotEmpty(shown);
            foreach (int i in shown)
                foreach (int j in shown)
                    if (i < j) Assert.True(Math.Abs(tags[i].Item2 - tags[j].Item2) >= 200 || Math.Abs(tags[i].Item3 - tags[j].Item3) >= 28);
        }
        for (int i = 0; i < 3; i++) Put(("a", 0, 0, 1, false), ("b", 0, 0, 2, false));
    }

    // --- 4. La robe -------------------------------------------------------------------------------------------------------------------------------------

    /// <summary>Une jambe d'adulte : cuisse et mollet balancés (degrés, vers l'avant ; le genou se plie vers l'arrière).</summary>
    private static LegPose Leg(double x, double swing, double bend, double lift = 0)
    {
        double a = swing * Math.PI / 180, b = (swing - bend) * Math.PI / 180;
        var hip = new P(x, 0.93 + lift, 0);
        P knee = hip + new P(0, -0.43 * Math.Cos(a), 0.43 * Math.Sin(a));
        return new LegPose(hip, knee, knee + new P(x * 0.1, -0.42 * Math.Cos(b), 0.42 * Math.Sin(b)));
    }

    [Fact]
    public void Les_jambes_ne_traversent_la_jupe_ni_a_l_arret_ni_en_marche_et_les_bottes_se_voient()
    {
        var skirt = new WeddingSkirt();
        P[] points = skirt.Points;
        for (int i = 0; i <= 60; i++)
        {
            double phase = i / 60.0 * 2 * Math.PI, bob = 0.02 * Math.Cos(2 * phase);
            LegPose left = Leg(-0.09, 28 * Math.Sin(phase), 6 + 52 * Math.Max(0, Math.Cos(phase)), bob), right = Leg(0.09, -28 * Math.Sin(phase), 6 + 52 * Math.Max(0, -Math.Cos(phase)), bob);
            if (i == 60) (left, right) = (Leg(-0.16, 12, 14), Leg(0.17, -14, 10));   // l'attente d'avant, jambes écartées
            skirt.Shape(new P(0, 0.98 + bob, 0), left, right);
            foreach (LegPose leg in new[] { left, right })
                for (double t = 0.1; t <= 2; t += 0.05)
                {
                    P at = leg.At(t);
                    double flesh = t <= 1 ? WeddingSkirt.Thigh + (WeddingSkirt.Knee - WeddingSkirt.Thigh) * t : WeddingSkirt.Knee + (WeddingSkirt.Boot - WeddingSkirt.Knee) * (t - 1);
                    if (at.Y < WeddingSkirt.Hem + 0.02) continue;   // la botte, sous l'ourlet
                    for (int k = 0; k < 12; k++)
                    {
                        double a = k * Math.PI / 6;
                        var skin = new P(at.X + flesh * Math.Sin(a), at.Y, at.Z + flesh * Math.Cos(a));
                        Assert.True(skirt.Covers(skin), $"phase {i}, jambe à {t:0.00}, côté {k} : la jambe sort de la jupe");
                    }
                }
            foreach (P p in points) Assert.True(double.IsFinite(p.X + p.Y + p.Z));
            Assert.All(skirt.Normals, n => Assert.InRange(n.Length, 0.999, 1.001));
            Assert.InRange(points.Min(p => p.Y), WeddingSkirt.Hem - 1e-6, WeddingSkirt.Hem + 1e-6);
            Assert.InRange(points.Max(p => Math.Sqrt(p.X * p.X + p.Z * p.Z)), 0.25, 0.75);   // une jupe, pas une tente
        }
        Assert.Same(points, skirt.Points);   // rien de créé d'une image à l'autre
        LegPose l = Leg(-0.09, 10, 10), r = Leg(0.09, -10, 10);
        skirt.Shape(new P(0, 0.98, 0), l, r);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 50; i++) skirt.Shape(new P(0, 0.98, 0), l, r);
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 256);
        // L'endroit regarde dehors.
        int against = 0, half = skirt.Triangles.Length / 2;
        for (int j = 0; j < WeddingSkirt.Rows; j++)
            for (int i = 0; i < 6 * WeddingSkirt.Sides * 2; i += 3)
            {
                int k = j * 12 * WeddingSkirt.Sides + i;
                P a = points[skirt.Triangles[k]], n = P.Cross(points[skirt.Triangles[k + 1]] - a, points[skirt.Triangles[k + 2]] - a);
                if (n.Length > 1e-9 && P.Dot(n, skirt.Normals[skirt.Triangles[k]]) < 0) against++;
            }
        Assert.True(against < half / 3 / 50, against + " faces à l'envers");
        P front = points[0];
        Assert.True(P.Dot(skirt.Normals[WeddingSkirt.Sides + 1], new P(front.X, 0, front.Z)) > 0);
        Assert.InRange(WeddingSkirt.Hem, 0.18, 0.3);
    }

    // --- 5. La nuit -------------------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Le_verre_des_lanternes_reste_ambre_en_espace_lineaire()
    {
        (double r, double g, double b) = LampGlow.Glass(1);
        double sr = LampGlow.Shown(r * LampGlow.PaneTint.R), sg = LampGlow.Shown(g * LampGlow.PaneTint.G), sb = LampGlow.Shown(b * LampGlow.PaneTint.B);
        Assert.InRange(sr, 0.95, 1);
        Assert.InRange(sg, 0.55, 0.8);
        Assert.InRange(sb, 0.1, 0.4);
        // Ce que l'essai a montré : 2,2 fois la couleur d'avant sortait blanche.
        Assert.True(LampGlow.Shown(0.42 * 2.2) > 0.95);
        Assert.Equal((0.0, 0.0, 0.0), LampGlow.Glass(0));
        // La tache au sol réchauffe la neige bleue de la nuit sans la brûler.
        double night = 0.03;
        Assert.InRange(LampGlow.Shown(night + LampGlow.Pool * 0.8 * LampGlow.Warm.R), 0.4, 0.75);
    }

    [Fact]
    public void Halos_et_taches_de_lumiere_sous_chaque_lanterne()
    {
        WeddingScene Scene(params string[] facts) => new(WeddingMoment.Party, "", f => facts.Contains(f.Replace(WeddingLooks.Fact, "")), true, false);
        Func<double, double, double> ground = (x, z) => 2 + 0.05 * Math.Sin(x) + 0.04 * Math.Cos(z);
        WeddingScene plain = Scene(), copper = Scene("lanternes");
        Assert.True(WeddingBuild.Halos(copper, ground).Count(h => h.Strength == 1) > WeddingBuild.Halos(plain, ground).Count(h => h.Strength == 1));
        Assert.InRange(WeddingBuild.Halos(copper, ground).Count, 40, 120);
        foreach (WeddingScene s in new[] { plain, copper })
        {
            StallMesh pools = WeddingBuild.Pools(s, ground);
            Assert.InRange(pools.TriangleCount, 100, WeddingBuild.MostPools);
            Assert.InRange(WeddingBuild.Glow(s, ground).TriangleCount, 100, WeddingBuild.MostGlow);
            for (int i = 0; i < pools.Triangles.Count; i += 3)
            {
                P a = pools.Points[pools.Triangles[i]], n = P.Cross(pools.Points[pools.Triangles[i + 1]] - a, pools.Points[pools.Triangles[i + 2]] - a);
                Assert.True(n.Y >= 0, "une tache tournée vers le bas");
            }
            foreach ((double u, double v) in pools.Uvs) Assert.True(u is >= 0 and <= 1 && v is >= 0 and <= 1);
            foreach (P p in pools.Points) Assert.InRange(p.Y - ground(p.X + WeddingLooks.CenterX, p.Z + WeddingLooks.CenterZ), 0.02, 1.0);
        }
    }

    // --- 6. Compagnons et disques ---------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Les_compagnons_attendent_sur_le_cote_et_les_disques_du_parvis_s_effacent()
    {
        AdventureSession a = Open(EssaiSave.WeddingVowsPlace);
        IReadOnlyList<FilmWall> walls = a.WeddingWalls(false);
        foreach ((double x, double z) in WeddingLooks.AsideSpots)
        {
            Assert.All(walls, w => Assert.False(w.Near(x, z, 0.3), w.Id));
            Assert.True(Math.Abs(x - WeddingLooks.GroomX) + Math.Abs(z - WeddingLooks.AltarZ) > 4);
        }
        Assert.Same(walls, a.WeddingWalls(false));
        WeddingScene morning = a.WeddingNow!, vows = new(WeddingMoment.Vows, WeddingLooks.SpeechNode, _ => false, true, false);
        Assert.True(WeddingLooks.HidesDisc(morning, -1090, -40));     // le point de voyage de la place
        Assert.True(WeddingLooks.HidesDisc(morning, -1105, -41));     // le seuil de la chapelle
        Assert.False(WeddingLooks.HidesDisc(morning, -1123, -40));    // la guilde : seulement pendant les vœux
        Assert.True(WeddingLooks.HidesDisc(vows, -1123, -40));
        Assert.False(WeddingLooks.HidesDisc(vows, -66, -49));
    }

    [Fact]
    public void Unity_branche_les_corrections_de_l_essai()
    {
        string root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "EdS.sln"))) root = Directory.GetParent(root)!.FullName;
        string Read(string file) => File.ReadAllText(Path.Combine(root, "unity", "Assets", "EdS", file));
        string game = Read("Game/EdsGame.cs"), humans = Read("Editor/EdsHumans.cs");
        Assert.Contains("Staged = _adventure != null", game, StringComparison.Ordinal);
        Assert.Contains("_arena.StepAside = ceremony;", game, StringComparison.Ordinal);
        Assert.Contains("_camera.Filming ? (Vector3?)null", game, StringComparison.Ordinal);
        // La tête n'erre pas pendant les vœux ni quand on parle au héros ; aucun invité ne joue « Talk ».
        string guests = Read("Game/WorldMarkers.Wedding.cs");
        Assert.Contains("m.Look.Watch(to.HasValue ? to.Value + Vector3.up * head : (Vector3?)null, true);", guests, StringComparison.Ordinal);
        Assert.DoesNotContain("VillagerActivity.Talk", guests + Read("Game/WorldMarkers.cs"), StringComparison.Ordinal);
        Assert.Contains("acting || dead || _steady ? 0f", Read("Game/StyleLook.cs"), StringComparison.Ordinal);
        Assert.Contains("_peace.Start(_mood.InVillage || ceremony);", game, StringComparison.Ordinal);
        string leave = game.Substring(game.IndexOf("private void LeaveAdventure()", StringComparison.Ordinal), 6000);
        Assert.Contains("_camera?.EndFilm();", leave, StringComparison.Ordinal);
        // Émis une seule fois : on n'éteint que le dessin des halos, jamais leur objet (Unity effacerait les particules).
        string wedding = Read("Game/WeddingView.cs");
        Assert.DoesNotContain("_halos.gameObject.SetActive", wedding, StringComparison.Ordinal);
        Assert.Contains("_halosDrawn.enabled = evening;", wedding, StringComparison.Ordinal);
        string arena = Read("Game/ArenaView.cs");
        Assert.Matches(@"_bodies\.Clear\(\);\s+_steppedAside\.Clear\(\);", arena.Replace("\r\n", "\n"));
        Assert.Contains("arena.ResidentsAt(_stage.People);", wedding, StringComparison.Ordinal);
        Assert.Contains("stalls.ClientsAt(_stage.People);", wedding, StringComparison.Ordinal);
        Assert.Contains("int calm = Calm(clips, notes);", humans, StringComparison.Ordinal);
        Assert.DoesNotContain("SaveAndReimport", humans.Substring(humans.IndexOf("internal static int Calm(", StringComparison.Ordinal), 3000), StringComparison.Ordinal);
        Assert.Contains("SetApplyFootIK(!RestPose.IsCalm(", Read("Game/HumanBodies.cs"), StringComparison.Ordinal);
        foreach (string file in new[] { "Game/WorldMarkers.cs", "Game/SpaceView.Residents.cs", "Game/StallView.Clients.cs", "Game/SpaceView.cs", "Game/ArenaView.cs", "Game/WorldMarkers.Wedding.cs" })
            Assert.Contains(".Rest(", Read(file), StringComparison.Ordinal);
    }
}
