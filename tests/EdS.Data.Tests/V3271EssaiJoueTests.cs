using System.Text.Json;
using System.Text.Json.Nodes;
using EdS.Data.Json;
using EdS.Domain.Space;
using EdS.Runtime;
using static EdS.Data.Tests.V228b2PassageTests;

namespace EdS.Data.Tests;

/// <summary>
/// V3.27.1 (jeu construit joué le 29 décembre 2026 au soir) : neuf défauts d'affichage. Règles pures, données réelles, et branchements lus dans les scripts ; rien
/// n'est vu à l'écran ici.
/// </summary>
[Trait("Category", "Runtime")]
public sealed class V3271EssaiJoueTests : IDisposable
{
    private const float Frame = 1f / 30f;
    private static readonly Func<double, double, bool> Open = (_, _) => true;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds-v3271-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private static string Root => Lot93UnityPackageTests.Root;
    private static string Script(string name) => File.ReadAllText(Path.Combine(Root, "unity", "Assets", "EdS", "Game", name)).Replace("\r\n", "\n");

    /// <summary>La partie « vallons-village » : Gaspard et Cendre suivent le héros.</summary>
    private AdventureSession Village(Action<JsonObject>? change = null)
    {
        Directory.CreateDirectory(_folder);
        JsonObject root = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "v3.23.3", "vallons-village.json")))!.AsObject();
        change?.Invoke(root);
        string path = Path.Combine(_folder, Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(path, root.ToJsonString());
        Assert.True(SaveJsonReader.ReadFile(path).IsValid);
        AdventureSession a = AdventureSession.Load(Path.Combine(Root, "data", "v0"), Path.Combine(Root, "scenarios"), path);
        for (int i = 0; i < 400; i++) a.Advance(0.05);
        a.DrainMessages();
        return a;
    }

    // --- 1. L'invite d'un compagnon -------------------------------------------------------------------------------------------------------

    [Fact]
    public void L_invite_du_compagnon_attend_que_le_heros_s_arrete()
    {
        var p = new CompanionPrompt();
        (double, double)? beside = (1.5, 0);
        bool For(float seconds, double x = 0, double yaw = 0, bool moving = false, bool fighting = false, (double, double)? who = null)
        {
            for (float t = 0; t < seconds; t += Frame) p.Update(x, 0, yaw, moving, fighting, who ?? beside, Frame);
            return p.Shown;
        }
        Assert.False(For(1.3f));                       // il vient de s'arrêter
        Assert.True(For(0.4f));                        // une seconde et demie
        Assert.False(p.Update(0, 0, 0, true, false, beside, Frame));   // il repart : tout de suite
        Assert.False(For(1.3f));
        Assert.True(For(0.4f));
        Assert.False(For(3f, fighting: true));         // jamais en combat
        Assert.True(For(1.7f));
        Assert.False(For(3f, who: (0, -3)));           // à trois mètres dans son dos
        Assert.True(For(0.1f, who: (0, 3)));           // à trois mètres devant lui
        Assert.True(For(0.1f, yaw: 180, who: (0, -3)));
        // Il glisse sans que la marche soit dite (poussé, porté) : l'attente repart ; un tremblement ne compte pas.
        Assert.False(For(0.1f, x: 0.5));
        Assert.True(For(1.7f, x: 0.5));
        Assert.True(For(0.1f, x: 0.55));
        // Une image très longue ne fait pas passer l'attente d'un coup.
        p.Reset();
        p.Update(0, 0, 0, false, false, beside, Frame);
        Assert.False(p.Update(0, 0, 0, false, false, beside, 5f));
        Assert.False(new CompanionPrompt().Update(0, 0, 0, false, false, null, 5f));
    }

    [Fact]
    public void F_parle_toujours_au_compagnon_seule_l_invite_attend()
    {
        AdventureSession a = Village();
        Assert.Null(a.NpcInReach);
        Assert.Equal("npc.gaspard", a.TroopNpcInReach?.Id);
        Assert.Null(a.NpcToShow(false));
        Assert.Equal("npc.gaspard", a.NpcToShow(true)?.Id);
        Assert.NotNull(a.CompanionToTalk);
        Assert.Null(a.Interlocutor);
        Assert.True(a.Interact());                     // la touche, elle, n'attend rien
        Assert.Equal("npc.gaspard", a.Dialogue?.Npc);
        Assert.Equal("npc.gaspard", a.Interlocutor?.Id);
        (double x, double z) = (a.Interlocutor!.Value.X, a.Interlocutor.Value.Z);
        Assert.True(a.TryPlayerPosition(out double hx, out double hz));
        Assert.True(Math.Sqrt((x - hx) * (x - hx) + (z - hz) * (z - hz)) < 3);

        // Attendu par une quête, il passe devant les portes et la récolte : l'écran le dit toujours (relecture indépendante de la PR #446).
        AdventureSession awaited = Village(root =>
        {
            JsonObject quests = root["data"]!["character"]!["story"]!["quests"]!.AsObject();
            const string quest = "quest.v27.piste_des_rodeurs";
            var all = quests.Where(q => q.Key != quest).Select(q => (q.Key, Value: q.Value!.DeepClone()))
                .Append((Key: quest, Value: (JsonNode)new JsonObject { ["step"] = "retour", ["progress"] = 0 })).OrderBy(q => q.Key, StringComparer.Ordinal).ToList();
            quests.Clear();
            foreach ((string key, JsonNode value) in all) quests[key] = value;
        });
        Assert.Equal("npc.gaspard", awaited.NpcInReach?.Id);
        Assert.Equal("npc.gaspard", awaited.NpcToShow(false)?.Id);
        Assert.Equal("npc.gaspard", awaited.NpcToShow(true)?.Id);
        Assert.NotNull(awaited.CompanionToTalk);

        string game = Script("EdsGame.cs");
        Assert.Contains("_hud.TalkTo = _adventure?.NpcToShow(_companionPrompt.Shown)?.Id;", game, StringComparison.Ordinal);
        int guard = game.IndexOf("if (!_companionPrompt.Shown) return null;", StringComparison.Ordinal);
        Assert.True(guard > 0 && guard < game.IndexOf("if (a.TroopNpcInReach is EdS.Data.Story.Npc buddy)", StringComparison.Ordinal));
        // Celui à qui le héros parle ne s'efface jamais devant la caméra.
        Assert.Contains("veil.Left = eye == null || speaks ? 0f :", Script("ArenaView.cs"), StringComparison.Ordinal);
    }

    // --- 2. Les bouches des dessous -------------------------------------------------------------------------------------------------------

    private static JsonElement Zone(string file) => JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "data", "v0", "world", "zones", file))).RootElement.GetProperty("data");

    private static (string Id, double X, double Z, string To)[] DoorsOutside() => Zone("vallons.json").GetProperty("doors").EnumerateArray()
        .Select(d => (d.GetProperty("id").GetString()!, d.GetProperty("position")[0].GetDouble(), d.GetProperty("position")[1].GetDouble(), d.GetProperty("to").GetString()!)).ToArray();

    private static readonly Lazy<string[]> Dungeons = new(() => Directory.GetFiles(Path.Combine(Root, "data", "v0", "world", "zones"), "*.json").Select(f => Zone(Path.GetFileName(f)))
        .Where(z => z.TryGetProperty("floor", out JsonElement f) && f.GetString() == "dessous").Select(z => z.GetProperty("id").GetString()!).ToArray());

    [Fact]
    public void Chaque_porte_vers_un_dessous_a_sa_bouche_et_sa_lanterne()
    {
        string[] doors = DoorsOutside().Where(d => Dungeons.Value.Contains(d.To)).Select(d => d.Id).OrderBy(i => i, StringComparer.Ordinal).ToArray();
        Assert.Equal(7, doors.Length);
        Assert.Equal(doors, CaveMouths.All.Select(m => m.Door).OrderBy(i => i, StringComparer.Ordinal));
        foreach (CaveMouth m in CaveMouths.All)
        {
            var door = DoorsOutside().Single(d => d.Id == m.Door);
            NightLamp lamp = CaveMouths.Lantern(m, door.X, door.Z);
            double far = Math.Sqrt((lamp.X - door.X) * (lamp.X - door.X) + (lamp.Z - door.Z) * (lamp.Z - door.Z));
            Assert.InRange(far, CaveMouths.DoorRoom, 5);       // près de la porte, jamais sur le héros
            Assert.Equal(m.LampOnPost, m.Kind is MouthKind.Lantern or MouthKind.Hatch);
            Assert.Same(m, CaveMouths.For(m.Door));
        }
        Assert.Null(CaveMouths.For("porte_auberge"));
        Assert.Null(CaveMouths.Covering(null));
    }

    [Fact]
    public void Une_bouche_regarde_qui_arrive_et_ne_dresse_rien_ou_le_heros_se_tient()
    {
        AdventureMap map = Village().Map.Whole;
        foreach (CaveMouth m in CaveMouths.All)
        {
            var door = DoorsOutside().Single(d => d.Id == m.Door);
            if (m.Covers != null) Assert.Contains(map.Obstacles, o => o.Id == m.Covers);
            MouthShapes shapes = CaveMouths.Build(m.Kind);
            Assert.Equal(m.Kind == MouthKind.Lantern, shapes.All.All(s => s.Triangles.Count == 0));
            foreach (StyleMesh s in shapes.All)
            {
                Assert.Equal(s.Vertices.Count, s.Uvs.Count);
                Assert.True(s.Triangles.Count / 3 < 6000);
                for (int i = 0; i < s.Triangles.Count; i += 3)
                {
                    StyleVector a = s.Vertices[s.Triangles[i]], b = s.Vertices[s.Triangles[i + 1]], c = s.Vertices[s.Triangles[i + 2]];
                    StyleVector n = StyleVector.Cross(b - a, c - a);
                    Assert.True(StyleVector.Dot(n, n) > 1e-12, m.Door + " : triangle plat");
                }
                foreach (StyleVector v in s.Vertices)
                {
                    Assert.True(double.IsFinite(v.X + v.Y + v.Z));
                    (double x, double z) = m.ToWorld(door.X, door.Z, v.X, v.Z);
                    double far = Math.Sqrt((x - door.X) * (x - door.X) + (z - door.Z) * (z - door.Z));
                    if (far < (m.Kind == MouthKind.Hatch ? CaveMouths.HatchRoom : CaveMouths.DoorRoom)) Assert.True(v.Y < 0.2 || v.Y > 2.2, $"{m.Door} : quelque chose se dresse à {far:0.00} m de la porte, à {v.Y:0.00} m du sol");
                }
            }
            if (m.Kind is MouthKind.Lantern or MouthKind.Hatch) continue;
            // De face, l'arrivant : la porte est devant le seuil, et le sol est libre devant elle.
            (double sx, double sz) = m.Sill(door.X, door.Z);
            Assert.True(m.Behind >= 1.5);
            Assert.Equal(m.Behind, Math.Sqrt((sx - door.X) * (sx - door.X) + (sz - door.Z) * (sz - door.Z)), 6);
            (double fx, double fz) = m.ToWorld(door.X, door.Z, 0, m.Behind + 3);
            Assert.DoesNotContain(map.Obstacles, o => !o.Low && AdventureMap.Inside(o.Points.Select(p => (p.X.Raw / 1e4, p.Z.Raw / 1e4)).ToArray(), fx, fz));
            // Assez grande pour se voir de loin.
            Assert.True(shapes.All.SelectMany(s => s.Vertices).Max(v => v.Y) >= 3, m.Door);
            Assert.NotEmpty(shapes.Dark.Triangles);
        }
        // Les mêmes à chaque lancement.
        Assert.Equal(CaveMouths.Build(MouthKind.Cave).Rock.Vertices, CaveMouths.Build(MouthKind.Cave).Rock.Vertices);
        string view = Script("SpaceView.cs"), mouths = Script("SpaceView.Mouths.cs");
        Assert.Contains("MouthDecor();", view, StringComparison.Ordinal);
        Assert.Contains("if (MouthCovers(id)) return;", view, StringComparison.Ordinal);
        Assert.Contains("AddModelOccluders(holder, true);", mouths, StringComparison.Ordinal);   // elle s'efface devant la caméra
        Assert.Contains("CaveMouths.Lantern(", mouths, StringComparison.Ordinal);
    }

    // --- 3. Les cartes --------------------------------------------------------------------------------------------------------------------

    private static AdventureMap Below(string file)
    {
        JsonElement zone = Zone(file);
        JsonElement scenario = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "scenarios", zone.GetProperty("scenario").GetString() + ".json"))).RootElement;
        JsonElement space = Find(scenario, "space")!.Value;
        GroundVector V(JsonElement e) => new(Domain.Numerics.Fixed.FromRaw((long)Math.Round(e[0].GetDouble() * 10000)), Domain.Numerics.Fixed.FromRaw((long)Math.Round(e[1].GetDouble() * 10000)));
        SpaceObstacle[] obstacles = space.GetProperty("obstacles").EnumerateArray().Select(o => new SpaceObstacle(o.GetProperty("id").GetString()!,
            o.GetProperty("points").EnumerateArray().Select(V).ToList(), o.TryGetProperty("low", out JsonElement low) && low.GetBoolean())).ToArray();
        return new AdventureMap(new CombatSpace(V(space.GetProperty("bounds").GetProperty("min")), V(space.GetProperty("bounds").GetProperty("max")), obstacles), Array.Empty<MapPlace>(),
            underground: true);
    }

    private static JsonElement? Find(JsonElement e, string name)
    {
        if (e.ValueKind != JsonValueKind.Object) return null;
        if (e.TryGetProperty(name, out JsonElement found)) return found;
        foreach (JsonProperty p in e.EnumerateObject())
            if (Find(p.Value, name) is JsonElement below) return below;
        return null;
    }

    [Fact]
    public void Sous_terre_la_carte_montre_de_la_roche_jamais_d_herbe()
    {
        int seen = 0;
        foreach (string file in Directory.GetFiles(Path.Combine(Root, "data", "v0", "world", "zones"), "*.json").Select(f => Path.GetFileName(f)!))
        {
            JsonElement zone = Zone(file);
            if (!zone.TryGetProperty("floor", out JsonElement floor) || floor.GetString() != "dessous") continue;
            seen++;
            AdventureMap map = Below(file);
            foreach (SpaceObstacle o in map.Obstacles) Assert.True(MapPainter.UnderMatterOf(o.Id) != null, file + " : " + o.Id + " n'a pas de matière");
            const int side = 96;
            byte[] px = MapPainter.Paint(map, side, side);
            int green = 0;
            for (int i = 0; i < px.Length; i += 4)
                if (px[i + 1] > px[i] * 1.12 && px[i + 1] > px[i + 2] * 1.12 && px[i + 1] > 60) green++;
            Assert.True(green < side * side / 50, file + " : " + green + " points verts");   // des algues, au plus
            Assert.True(Enumerable.Range(0, side * side).Select(i => px[i * 4] / 16).Distinct().Count() >= 4, file + " : carte unie");
        }
        Assert.Equal(Dungeons.Value.Length, seen);
    }

    private static readonly SeasonLook Summer = new(0.4f, 0.5f, 0.2f, 0.6f, 0f, 0f, 1, 1f), Winter = new(0.7f, 0.7f, 0.7f, 0.6f, SeasonLook.WinterSnow, 1f, 3, 1f),
        Pass = new(0.6f, 0.4f, 0.2f, 0.6f, 0f, 0f, 2, 1f, SeasonLook.WinterSnow, 195f);

    [Fact]
    public void Dehors_la_carte_prend_la_neige_de_la_saison_sans_se_repeindre()
    {
        AdventureMap map = new(new CombatSpace(At(0, 0), At(40, 40)), Array.Empty<MapPlace>());
        const int side = 64;
        byte[] painted = MapPainter.Paint(map, side, side);
        byte[] Shown(SeasonLook look, AdventureMap m, Func<double, double, double>? relief = null)
        {
            byte[] px = (byte[])painted.Clone();
            MapSeason.Of(look).Apply(px, m, side, side, MapPainter.Margin, relief);
            return px;
        }
        static double Light(byte[] px) => Enumerable.Range(0, px.Length / 4).Average(i => (px[i * 4] + px[i * 4 + 1] + px[i * 4 + 2]) / 3.0);
        static double Green(byte[] px) => Enumerable.Range(0, px.Length / 4).Average(i => px[i * 4 + 1] - Math.Max(px[i * 4], px[i * 4 + 2]));
        Assert.Equal(painted, Shown(Summer, map));                          // l'été : rien
        byte[] white = Shown(Winter, map);
        Assert.True(Light(white) > Light(painted) + 60, $"{Light(painted):0} puis {Light(white):0}");
        Assert.True(Green(white) < 3, $"encore verte : {Green(white):0.0}");
        Assert.All(Enumerable.Range(0, side * side), i => Assert.Equal(painted[i * 4 + 3], white[i * 4 + 3]));
        // L'eau reste de l'eau ; sous terre, dans une pièce et dans l'Envers, aucune saison.
        MapSeason winter = MapSeason.Of(Winter);
        Assert.Equal(((byte)40, (byte)90, (byte)130), winter.Tint(40, 90, 130, 1));
        AdventureMap below = new(map.Space, Array.Empty<MapPlace>(), underground: true);
        Assert.Equal(painted, Shown(Winter, below));
        // Le col blanc, la vallée non.
        byte[] pass = Shown(Pass, map, (x, z) => x > 20 ? 260 : 20), valley = Shown(Pass, map, (_, _) => 20);
        Assert.True(Light(pass) > Light(valley) + 20);
        // Avec le vrai relief des Vallons : la neige du col, sans que la vue ait à le lire.
        AdventureMap whole = Village().Map.Whole;
        byte[] flat = new byte[side * side * 4];
        for (int i = 0; i < flat.Length; i += 4) (flat[i], flat[i + 1], flat[i + 2], flat[i + 3]) = (90, 140, 60, 255);
        byte[] over = MapSeason.Of(Pass).Over((byte[])flat.Clone(), whole, side, side, MapPainter.Margin);
        int snowy = Enumerable.Range(0, side * side).Count(i => over[i * 4 + 2] > 120);
        Assert.InRange(snowy, 1, side * side / 2);
        // Une image par cran de neige, jamais par heure : la même saison ne redemande rien.
        Assert.Equal(winter, MapSeason.Of(new SeasonLook(0.1f, 0.2f, 0.3f, 0.6f, SeasonLook.WinterSnow * 0.99f, 0.5f, 3, 0.4f)));
        Assert.NotEqual(winter, MapSeason.Of(Summer));
        Assert.Contains("PaintedMap.Season(MapSeason.Of(", Script("EdsGame.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void Une_nouvelle_saison_retouche_les_images_du_dehors_seulement_et_l_ancienne_reste_montree()
    {
        var asked = new List<AdventureMap>();
        var images = new MapImages((map, w, h, cancel) =>
        {
            asked.Add(map);
            return Task.FromResult(new byte[4]);
        });
        AdventureMap outside = new(new CombatSpace(At(0, 0), At(40, 40)), Array.Empty<MapPlace>()), below = new(new CombatSpace(At(0, 0), At(30, 30)), Array.Empty<MapPlace>(), underground: true);
        images.For(outside).Release("texture");
        images.For(below).Release("texture");
        images.Restyle();
        Assert.Equal(new[] { outside, below, outside }, asked);
        Assert.Equal("texture", images.Shown(outside)!.Tag);
        Assert.NotNull(images.For(outside).Pixels);
        Assert.Null(images.For(below).Pixels);
    }

    // --- 4. Le dialogue -------------------------------------------------------------------------------------------------------------------

    private static double Gap(DialogueStance s, double x, double z, double px, double pz) => Math.Sqrt(Math.Pow(x + s.X - px, 2) + Math.Pow(z + s.Z - pz, 2));

    [Fact]
    public void Deux_corps_l_un_sur_l_autre_s_ecartent_puis_reviennent_en_douceur()
    {
        var s = new DialogueStance();
        double last = 0;
        for (int i = 0; i < 60; i++)
        {
            s.Update("npc.gaspard", 0, 0.4, 180, 0, 0, Open, Frame);
            double moved = Math.Sqrt(s.X * s.X + s.Z * s.Z);
            Assert.True(moved - last <= DialogueStance.Pace * Frame + 1e-9);   // au pas, jamais d'un coup
            last = moved;
        }
        Assert.Equal(DialogueStance.Apart, Gap(s, 0, 0.4, 0, 0), 6);
        Assert.True(s.Talking && s.Shifted);
        for (int i = 0; i < 60; i++) s.Update(null, 0, 0.4, 180, 0, 0, Open, Frame);
        Assert.False(s.Shifted || s.Talking);
        // Tout à fait l'un sur l'autre : il recule ; déjà à bonne distance : il ne bouge pas.
        s.Update("npc.gaspard", 0, 0, 0, 0, 0, Open, 0, settle: true);
        Assert.Equal((0, -DialogueStance.Apart), (Math.Round(s.X, 6), Math.Round(s.Z, 6)));
        s.Reset();
        s.Update("npc.gaspard", 0, 1.5, 0, 0, 0, Open, 1);
        Assert.False(s.Shifted);
    }

    [Fact]
    public void Jamais_dans_un_mur_ni_un_etal_ni_sur_quelqu_un()
    {
        // Un mur derrière lui : il se décale de côté, hors du mur, à la même distance.
        var wall = new SpaceObstacle("mur", new[] { At(18, 20.7), At(22, 20.7), At(22, 21.7), At(18, 21.7) });
        var map = new AdventureMap(new CombatSpace(At(0, 0), At(40, 40), new[] { wall }), Array.Empty<MapPlace>());
        Func<double, double, bool> free = DialogueStance.FreeAround(map, 20, 20.3, new[] { (21.1, 20.0) });
        (double x, double z) = DialogueStance.Spot(20, 20.3, 180, 20, 20, free);
        Assert.True(free(x, z) && z < 20.7 - DialogueStance.Clearance);
        Assert.InRange(Math.Sqrt((x - 20) * (x - 20) + (z - 20) * (z - 20)), DialogueStance.Least, DialogueStance.Apart + 1e-9);
        Assert.True(Math.Sqrt((x - 21.1) * (x - 21.1) + (z - 20) * (z - 20)) >= DialogueStance.Elbow);
        Assert.Equal((20.0, 20.3), DialogueStance.Spot(20, 20.3, 180, 20, 20, (_, _) => false));   // rien de libre : il reste
        Assert.False(DialogueStance.FreeAround(map, 0.2, 5, Array.Empty<(double, double)>())(0.2, 5));   // le bord de l'aire
        // Les étals du Bourg.
        AdventureMap bourg = Village().Map.Whole;
        (double sx, double sz) = (from i in Enumerable.Range(-1200, 300) from j in Enumerable.Range(-140, 200) where bourg.Stalls.Covers(i, j, 0) select ((double)i, (double)j)).First();
        Assert.False(DialogueStance.FreeAround(bourg, sx, sz, Array.Empty<(double, double)>())(sx, sz));
        string arena = Script("ArenaView.cs");
        Assert.True(arena.IndexOf("Stance(combat);", StringComparison.Ordinal) > arena.IndexOf("Aside(combat);", StringComparison.Ordinal));
        Assert.DoesNotContain("SetMove", arena, StringComparison.Ordinal);   // l'affichage seul : rien ne va au cœur
    }

    // --- 5. L'écran de la carte -----------------------------------------------------------------------------------------------------------

    [Fact]
    public void Les_noms_de_la_carte_ne_se_touchent_a_aucun_grossissement()
    {
        AdventureSession a = Village();
        AdventureMap map = a.RegionMap;
        foreach ((double cx, double cz) in new[] { (1185.0, 360.0), (-1080.0, -60.0), (0.0, 0.0) })
            foreach (int level in new[] { 1, 2, 4, 8 })
            {
                double ratio = map.Width / map.Depth, w = Math.Min(1420, 640 * ratio), h = w / ratio;
                var zoom = new MapZoom();
                (double u, double v) = map.ToMap(cx, cz);
                while (zoom.Level < level) zoom.Step(1, u, v);
                var layout = new LabelLayout();
                var names = new List<(string Text, double X, double Y, double W, double H)>();
                void Name(double x, double z, string text, double size, double dy, double priority, string? key)
                {
                    (double mu, double mv) = map.ToMap(x, z);
                    if (!zoom.Shows(mu, mv)) return;
                    (mu, mv) = zoom.ToView(mu, mv);
                    double width = LabelLayout.TextWidth(text, size) * 1.12 + 14;
                    layout.Add(key, text, mu * w, mv * h + dy, width, size + 10 + MapNames.Air, priority, x, z);
                    names.Add((text, mu * w, mv * h + dy, width, size));
                }
                foreach (MapPlace p in map.Places) Name(p.CenterX, p.CenterZ, p.Name, 18, 0, 2, null);
                foreach (MapMarker m in a.MapMarkers())
                    if (m.Kind != MapMarkerKind.Player && MapNames.Named(m.Kind, level, false)) Name(m.X, m.Z, m.Name, 15, 18, 1, m.Kind + m.Name + m.X);
                layout.Solve(MapNames.Shift, MapNames.Shifts(level));
                Assert.Contains(Enumerable.Range(0, names.Count), layout.Shown);
                for (int i = 0; i < names.Count; i++)
                    for (int j = i + 1; j < names.Count; j++)
                        if (layout.Shown(i) && layout.Shown(j))
                            Assert.False(Math.Abs(names[i].X - names[j].X) * 2 < names[i].W + names[j].W
                                && Math.Abs(names[i].Y + layout.OffsetY(i) - names[j].Y - layout.OffsetY(j)) * 2 < names[i].H + names[j].H, names[i].Text + " sur " + names[j].Text);
            }
        // De loin, les lieux ; les gens, de près ; le repère sous la souris, toujours.
        Assert.True(MapNames.Named(MapMarkerKind.Objective, 1, false));
        Assert.False(MapNames.Named(MapMarkerKind.Npc, 4, false));
        Assert.True(MapNames.Named(MapMarkerKind.Npc, 8, false) && MapNames.Named(MapMarkerKind.Npc, 1, true) && MapNames.Named(MapMarkerKind.Npc, 1, false, whole: true));
        Assert.False(MapNames.Named(MapMarkerKind.Node, 8, false));
    }

    [Fact]
    public void Un_bouton_de_voyage_tient_dans_sa_largeur()
    {
        foreach ((string name, string detail) in new[] { ("Hameau de la carrière", "· niveau 8+"), ("Place du marché du Bourg", "niveau 1+ · ici"), ("Le Bourg", ""), ("Ferme abandonnée des trois ormes", "niveau 12+") })
        {
            (string text, float size) = MapNames.Button(name, detail, 208, 14);
            Assert.InRange(size, 9f, 14f);
            foreach (string line in text.Split('\n')) Assert.True(line.Length * MapNames.ButtonLetter * size <= 208.001, line);
            Assert.StartsWith(name, text, StringComparison.Ordinal);
            Assert.Equal(detail.Length == 0 ? 1 : 2, text.Split('\n').Length);
        }
        AdventureSession a = Village();
        foreach (TravelDestination d in a.TravelDestinations())
        {
            Assert.DoesNotContain(d.Name, a.TravelDetail(d), StringComparison.Ordinal);
            Assert.True(MapNames.Button(d.Name, a.TravelDetail(d), 208, 14).Size >= 10, d.Name);
        }
        Assert.Contains("MapNames.Button(d.Name, a.TravelDetail(d), TravelWidth - 22f, 14f)", Script("AdventureBook.Travel.cs"), StringComparison.Ordinal);
    }

    // --- 6. Le haut de l'écran ------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Aucun_nom_ne_se_pose_sur_la_boussole_et_l_heure()
    {
        var layout = new HudLayoutV21();
        layout.Update(1920f, 1080f, UiInsets.None, false, HudMode.Adventure, true, true);
        UiBox top = layout.TopReserve, compass = layout[HudPart.Compass];
        Assert.True(top.Y < compass.Y && top.Bottom > compass.Bottom && top.X < compass.X && top.X + top.W > compass.X + compass.W);
        Assert.True(top.W < 1920f * 0.45f && top.H < 1080f * 0.2f);   // une place, pas tout le haut de l'écran
        foreach (double y in new[] { top.Y + 4.0, compass.Y + 10.0, top.Bottom - 6.0 })
        {
            var names = new NameBoard();
            for (int i = 0; i < 40; i++)
            {
                names.Begin();
                names.Add("rosalie", "Rosalie", top.X + top.W / 2, y, 160, 28, 3, NameRole.Person, 0.02, 0, 0);
                names.Add("loup", "Loup gris", top.X + 60, y, 160, 28, 6, NameRole.Enemy, 0.3, 0, 0);
                names.Reserve(top);
                names.Solve(NameMode.All, null, null, 1f / 60f, null);
            }
            for (int i = 0; i < 2; i++)
                if (names.Opacity(i) > 0f)
                    Assert.True(y + names.OffsetY(i) + 14 <= top.Y + 0.01 || y + names.OffsetY(i) - 14 >= top.Bottom - 0.01, $"nom {i} à {y + names.OffsetY(i):0}");
            Assert.Contains(new[] { 0, 1 }, i => names.Opacity(i) == 1f);
        }
        Assert.Contains("_names.Reserve(_compassShown && _layout != null ? _layout.TopReserve : default);", Script("HudView.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void L_heure_et_les_directions_se_lisent_sur_la_neige()
    {
        double snow = HudContrast.Luminance(0.92, 0.92, 0.92), veil = HudContrast.Luminance(0x17 / 255.0 * 0.6, 0x1B / 255.0 * 0.6, 0x1B / 255.0 * 0.6);   // UiV21Art.Veil
        double parchment = HudContrast.Luminance(0xE5 / 255.0, 0xD8 / 255.0, 0xB8 / 255.0), gold = HudContrast.Luminance(0xD6 / 255.0, 0xAF / 255.0, 0x5F / 255.0);
        double rest = HudPresence.Rest(HudElement.Compass);
        Assert.True(HudContrast.Ratio(parchment, veil, HudPlates.VeilAlpha, snow, rest) >= HudContrast.Reading, $"{HudContrast.Ratio(parchment, veil, HudPlates.VeilAlpha, snow, rest):0.00}");
        Assert.True(HudContrast.Ratio(gold, veil, HudPlates.VeilAlpha, snow, rest) >= HudContrast.Glance, $"{HudContrast.Ratio(gold, veil, HudPlates.VeilAlpha, snow, rest):0.00}");
        Assert.Equal(0f, HudPlates.VeilWidth("", 18f, 400f));
        Assert.True(HudPlates.VeilWidth("Soir · 19 h 40", 18f, 400f) > HudPlates.WidthOf(14, 18f));
        Assert.Equal(200f, HudPlates.VeilWidth(new string('m', 90), 18f, 200f));
    }

    // --- 7. Les petits meubles devant la caméra --------------------------------------------------------------------------------------------

    [Fact]
    public void Un_banc_devant_la_camera_s_efface_celui_derriere_lequel_on_se_tient_reste()
    {
        Assert.True(PropFade.Small(2.4, 0.46, 0.38) && PropFade.Small(0.7, 0.95, 0.7) && PropFade.Small(3.6, 1.7, 1.1));   // banc, tonneau, banquet
        Assert.False(PropFade.Small(0.2, 0.1, 0.2) || PropFade.Small(12, 2, 0.4) || PropFade.Small(1, 6, 1));              // gobelet, palissade, mât
        var hero = (0.0, 1.0, 0.0);   // le milieu du corps
        ((double, double, double) Min, (double, double, double) Max) Bench(double z) => ((-1.2, 0, z - 0.19), (1.2, 0.46, z + 0.19));
        var near = Bench(-3.6);
        var beside = Bench(-0.6);
        Assert.True(PropFade.Masks((0, 0.5, -5), hero, near.Min, near.Max));          // caméra basse, le banc remplit le bas de l'écran
        Assert.False(PropFade.Masks((0, 0.5, -5), hero, beside.Min, beside.Max));      // il cache des tibias
        Assert.False(PropFade.Masks((0, 4, -5), hero, near.Min, near.Max));            // vu de haut
        Assert.True(PropFade.Masks((0, 0.8, -5), hero, (-0.35, 0, -2.3), (0.35, 0.95, -1.6)));   // un tonneau devant le buste
        Assert.False(PropFade.Masks((0, 0.8, -5), hero, (1.5, 0, -2.3), (2.2, 0.95, -1.6)));     // à côté
        Assert.False(PropFade.Masks((0, 0.8, -5), hero, (-0.35, 0, 1), (0.35, 0.95, 1.7)));      // derrière lui
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) PropFade.Masks((0, 0.8, -5), hero, near.Min, near.Max);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);

        string props = Script("SpaceView.Props.cs"), view = Script("SpaceView.cs");
        Assert.Contains("FadeProps(camera, player, deltaTime);", view, StringComparison.Ordinal);
        string step = props.Substring(props.IndexOf("private void FadeProps(", StringComparison.Ordinal), 1400);
        Assert.True(step.IndexOf("OccluderRules.Overlap(", StringComparison.Ordinal) < step.IndexOf("o.Transform == null", StringComparison.Ordinal));   // la boîte avant Unity
        Assert.DoesNotContain("Raycast", props, StringComparison.Ordinal);
        foreach (string file in new[] { "SpaceView.Bourg.cs", "SpaceView.Interior.cs" }) Assert.Contains("Prop(holder);", Script(file), StringComparison.Ordinal);
        foreach (string file in new[] { "WeddingView.cs", "WorldMarkers.cs", "Wave5View.cs", "ChronicleView.cs" }) Assert.Contains("SpaceView.Prop(", Script(file), StringComparison.Ordinal);
    }

    [Fact]
    public void Les_bancs_des_noces_sont_a_part_et_rien_ne_manque_au_decor()
    {
        static double Flat(double x, double z) => 0;
        foreach (string[] facts in new[] { Array.Empty<string>(), new[] { "bancs" } })
        {
            var scene = new WeddingScene(WeddingMoment.Party, "", f => facts.Any(k => f.EndsWith(k, StringComparison.Ordinal)), true, false);
            var props = WeddingBuild.Props(scene, Flat);
            Assert.Equal(WeddingLooks.Benches.Count - (scene.Benches ? 0 : 2) + 1, props.Count);
            Assert.Equal(props.Count, props.Select(p => p.Id).Distinct().Count());
            Assert.Equal(WeddingBuild.Decor(scene, true, true, Flat).TriangleCount,
                WeddingBuild.Decor(scene, true, true, Flat, false).TriangleCount + props.Sum(p => p.Mesh.TriangleCount));
            foreach ((string id, StallMesh mesh) in props)
            {
                StallBox b = StallBox.Of(mesh);
                Assert.True(PropFade.Small(b.Width, b.MaxY - b.MinY, b.Depth), id);
            }
        }
        string view = Script("WeddingView.cs");
        Assert.Contains("WeddingBuild.Props(scene, Ground)", view, StringComparison.Ordinal);
        Assert.Contains("SpaceView.Prop(_table);", view, StringComparison.Ordinal);
    }

    // --- 8. Le compagnon devant la caméra -------------------------------------------------------------------------------------------------

    [Fact]
    public void Un_compagnon_entre_la_camera_et_le_heros_s_efface_puis_revient_sans_clignoter()
    {
        bool Hides(double x, double z) => CameraRules.HidesHero(0, 2.2, -5, 0, 1.5, 0, x, z, CameraRules.PasserRadius, 1.8, CameraRules.CompanionKeptNear);
        Assert.True(Hides(0, -1));                      // pile entre les deux
        Assert.False(Hides(1.5, -1) || Hides(0, 1.5));  // à côté, derrière le héros
        Assert.False(Hides(0, -0.3));                   // contre lui : il reste
        float left = CameraRules.CompanionHold(true, 0f, Frame);
        Assert.Equal(CameraRules.CompanionReturn, left);
        int images = 0;
        while (left > 0f && images++ < 100) left = CameraRules.CompanionHold(false, left, Frame);
        Assert.InRange(images, 10, 12);                 // un tiers de seconde
        Assert.Equal(0f, CameraRules.CompanionHold(false, float.NaN, Frame));
        Assert.Contains("_arena.VeilCompanions(_photo.Active || _camera.Filming ? (Vector3?)null : _camera.Camera.transform.position, Time.deltaTime);", Script("EdsGame.cs"), StringComparison.Ordinal);
    }

    // --- 9. Les premières secondes --------------------------------------------------------------------------------------------------------

    [Fact]
    public void La_pose_du_monde_finit_derriere_l_ecran_titre_et_sa_duree_est_bornee()
    {
        Assert.False(ArrivalSettle.More(false, 0));                             // rien à poser : aucune attente
        Assert.True(ArrivalSettle.More(true, 0) && ArrivalSettle.More(true, ArrivalSettle.MostSeconds - 0.01));
        Assert.False(ArrivalSettle.More(true, ArrivalSettle.MostSeconds));
        Assert.True(ArrivalSettle.Slice(true, 0));
        Assert.False(ArrivalSettle.Slice(true, ArrivalSettle.SliceMs) || ArrivalSettle.Slice(false, 0));
        Assert.Equal(new[] { 0f, 90f, 180f, 270f }, Enumerable.Range(0, ArrivalSettle.Directions).Select(ArrivalSettle.Turn));
        // Les corps lointains viennent un par un ; les proches n'attendent jamais.
        // Pendant le jeu, un corps lointain n'est jamais compté parmi les proches ; sous l'écran, les huit premiers le sont.
        var far = Enumerable.Range(0, 12).Select(i => ((double X, double Z)?)(60 + i, 0)).ToList();
        Assert.Empty(BodyBuild.AtLoad(far, 0, 0, out int[] later, 0));
        Assert.Equal(12, later.Length);
        Assert.Equal(BodyBuild.LoadAtLeast, BodyBuild.AtLoad(far, 0, 0, out _).Length);
        Assert.False(BodyBuild.LaterDue(0));
        Assert.True(BodyBuild.LaterDue(BodyBuild.LaterGapSeconds) && BodyBuild.LaterDue(double.PositiveInfinity));

        string game = Script("EdsGame.cs"), arrival = Script("EdsGame.Arrival.cs"), arena = Script("ArenaView.cs");
        int rehearsed = game.IndexOf("for (int i = 0; i < WarmRenders; i++) yield return true;", StringComparison.Ordinal);
        int settled = game.IndexOf("foreach (bool step in SettleShown(_adventure)) yield return step;", StringComparison.Ordinal);
        Assert.True(rehearsed > 0 && settled > rehearsed && settled < game.IndexOf("private HeroCreatorView _creator;", StringComparison.Ordinal));
        Assert.Contains("_warmRenders = ArrivalSettle.Directions;", arrival, StringComparison.Ordinal);
        Assert.Contains("if (eye != null) eye.rotation = straight;", arrival, StringComparison.Ordinal);
        Assert.Contains("_wedding.Sync(a, _markers, _arena, _combat, null, 0f, _stall);", arrival, StringComparison.Ordinal);
        // Les étals, un morceau à la fois, comptent dans ce qui reste à poser (revue Codex de la PR #446).
        Assert.Contains("pending = _arena.Settle(_combat, eye) | _wedding.Pending | _stall.Pending;", arrival, StringComparison.Ordinal);
        // Le monde n'avance pas, rien n'est lu, aucun son.
        foreach (string absent in new[] { "Advance(", "Input.", "_worldEvents", "_music", "_stage", "Time.deltaTime" }) Assert.DoesNotContain(absent, arrival, StringComparison.Ordinal);
        Assert.Contains("BodyBuild.LaterDue(Time.unscaledTime - _laterAt)", arena, StringComparison.Ordinal);
    }
}
