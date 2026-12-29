using System.Text.Json.Nodes;
using EdS.Data.Json;
using EdS.Data.Moon;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.Data.Zones;
using EdS.Domain.Space;
using EdS.Domain.Time;
using EdS.Runtime;
using EdS.Tools.Saves;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// Correctifs de la Nuit Rouge vus dans Unity le 21 décembre 2026 (V3.24.7) : une seule lune, posée devant l'astre du panorama ; ciel qui
/// rougit ; textes de tout événement publié ; habitants, passants et PNJ nommés rentrés, avant la fête ; un seul système d'évènements.
/// </summary>
[Trait("Category", "World")]
public sealed class V3247LuneCorrectifsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v3247c_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private static readonly string Scenarios = Path.Combine(AppContext.BaseDirectory, "scenarios");
    private static readonly string Unity = Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS");

    /// <summary>La Nuit Rouge de janvier 2027 (le 7), pendant la Nuit des Lanternes : la soirée de l'essai de Damien.</summary>
    private static readonly long InRedNight = LunarCalendar.RedNightOf(2027, 1).StartUtc + 600;

    private AdventureSession At(int day, int minute, long? utc)
    {
        string save = Path.Combine(_folder, Guid.NewGuid().ToString("N"), "sauvegarde.json");
        Directory.CreateDirectory(Path.GetDirectoryName(save)!);
        SaveStore.Write(save, new WorldSave("zone.vallons", EssaiSave.TickAt(day, minute), 0, Array.Empty<string>(), V11TestData.Hero()));
        AdventureSession a = utc is long u ? AdventureSession.LoadAt(DataDirectory, Scenarios, save, u) : AdventureSession.Load(DataDirectory, Scenarios, save);
        a.Advance(0.05);
        return a;
    }

    private static Npc Npc(AdventureSession a, string id) => a.World.Narrative!.Book.Npc(id);

    // ---- 1. Une seule lune ----------------------------------------------------------------------------------------------------------

    /// <summary>Panorama d'essai : ciel dégradé, nuages plus clairs, un astre de <paramref name="radius"/> degrés et son éblouissement.</summary>
    private static float[] Panorama((double X, double Y, double Z) sun, double radius = 0.6, float peak = 60000f, bool upsideDown = false)
    {
        const int w = SkyMoon.ReadWidth, h = SkyMoon.ReadHeight;
        var light = new float[w * h];
        for (int row = 0; row < h; row++)
            for (int col = 0; col < w; col++)
            {
                var d = SkyMoon.Direction((col + 0.5) / w, (row + 0.5) / h);
                double angle = Math.Acos(Math.Clamp(d.X * sun.X + d.Y * sun.Y + d.Z * sun.Z, -1, 1)) * 180 / Math.PI;
                double l = 0.3 + 0.4 * Math.Max(0, d.Y) + (Math.Sin(col * 0.05) > 0.8 ? 1.2 : 0) + 40 * Math.Exp(-angle / 2);
                light[(upsideDown ? h - 1 - row : row) * w + col] = angle <= radius ? peak : (float)l;
            }
        return light;
    }

    private static double Degrees((double X, double Y, double Z) a, (double X, double Y, double Z) b) =>
        Math.Acos(Math.Clamp(a.X * b.X + a.Y * b.Y + a.Z * b.Z, -1, 1)) * 180 / Math.PI;

    private static (double X, double Y, double Z) Sky(double height, double turn)
    {
        double a = height * Math.PI / 180, t = turn * Math.PI / 180;
        return (Math.Cos(a) * Math.Sin(t), Math.Sin(a), Math.Cos(a) * Math.Cos(t));
    }

    [Theory]
    [InlineData(48, 0)]
    [InlineData(48, 123)]
    [InlineData(48, -90)]   // la couture de l'image (u = 0 et u = 1)
    [InlineData(20, 270)]
    [InlineData(80, 45)]
    public void La_lune_fendue_couvre_l_astre_du_panorama(double height, double turn)
    {
        var sun = Sky(height, turn);
        var found = SkyMoon.Find(Panorama(sun), SkyMoon.ReadWidth, SkyMoon.ReadHeight);
        Assert.NotNull(found);
        Assert.InRange(Degrees(found!.Value, sun), 0, 0.3);   // l'astre et son éblouissement restent sous un disque de 3 degrés de rayon
        // Une image rendue à l'envers par la carte graphique : la même lune.
        var flipped = SkyMoon.Find(Panorama(sun, upsideDown: true), SkyMoon.ReadWidth, SkyMoon.ReadHeight);
        Assert.InRange(Degrees(flipped!.Value, sun), 0, 0.3);
    }

    [Fact]
    public void Panorama_sans_astre_ou_trop_bas_la_lune_garde_sa_place()
    {
        int w = SkyMoon.ReadWidth, h = SkyMoon.ReadHeight;
        Assert.Null(SkyMoon.Find(new float[w * h], w, h));                             // noir
        Assert.Null(SkyMoon.Find(Enumerable.Repeat(0.5f, w * h).ToArray(), w, h));     // couvert, uni
        Assert.Null(SkyMoon.Find(Panorama(Sky(4, 30)), w, h));                         // au ras de l'horizon
        float[] broken = Panorama(Sky(48, 30));
        for (int i = 0; i < 50; i++) broken[i] = i % 2 == 0 ? float.NaN : -5f;
        Assert.InRange(Degrees(SkyMoon.Find(broken, w, h)!.Value, Sky(48, 30)), 0, 0.3);
        broken[(h / 2 + 100) * w + 7] = float.PositiveInfinity;
        Assert.NotNull(SkyMoon.Find(broken, w, h));
        Assert.Throws<ArgumentException>(() => SkyMoon.Find(new float[7], w, h));
        Assert.Throws<ArgumentNullException>(() => SkyMoon.Find(null!, w, h));
    }

    [Fact]
    public void Projection_et_rotation_du_ciel_comme_Unity()
    {
        // « Skybox/Panoramic » : u = 0,5 - atan2(z, x) / 2π ; v = 1 - acos(y) / π ; RotateAroundYInDegrees : x' = x cos - z sin, z' = x sin + z cos.
        foreach ((double u, double v) in new[] { (0.1, 0.7), (0.5, 0.5), (0.93, 0.81), (0.26, 0.2) })
        {
            var d = SkyMoon.Direction(u, v);
            Assert.Equal(1.0, d.X * d.X + d.Y * d.Y + d.Z * d.Z, 9);
            Assert.Equal(v, 1 - Math.Acos(d.Y) / Math.PI, 9);
            Assert.Equal(u, 0.5 - Math.Atan2(d.Z, d.X) / (2 * Math.PI), 9);
        }
        var r = SkyMoon.Rotated((1, 0, 0), 90);
        Assert.Equal((0.0, 0.0, 1.0), (Math.Round(r.X, 9), r.Y, Math.Round(r.Z, 9)));
        Assert.Equal((0.6, 0.8, 0.0), SkyMoon.Rotated((0.6, 0.8, 0), 0));
    }

    [Fact]
    public void Textures_dessinees_par_le_code_et_teintes_de_la_planche()
    {
        foreach (string name in new[] { "lune_fendue", "lune_felure", "lune_halo" })
        {
            string path = Path.Combine(Unity, "Interface", "Resources", SkyMoon.Folder, name + ".png");
            Assert.InRange(new FileInfo(path).Length, 1000, 300_000);
        }
        string script = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "scripts", "atelier", "lune", "lune_fendue.py"));
        Assert.Contains("DISC = 0.80 ", script, StringComparison.Ordinal);
        Assert.Contains("HALO = 4.0 ", script, StringComparison.Ordinal);
        Assert.Contains("MOON_DEGREES = 3.0 ", script, StringComparison.Ordinal);
        Assert.Equal((0.80, 4.0, 3.0), (SkyMoon.DiscShare, SkyMoon.HaloSize, SkyMoon.AngularRadius));
        Assert.Contains("SKY_TINT = (2.5, 0.8, 0.62)", script, StringComparison.Ordinal);
        Assert.Equal(new StyleTint(2.5, 0.8, 0.62), MoonLooks.SkyTint);
        Assert.Contains("(0.86, 0.90, 1.00), 0.0", script, StringComparison.Ordinal);
        Assert.Contains("(1.00, 0.62, 0.58), 0.15", script, StringComparison.Ordinal);
        Assert.Contains("(0.95, 0.16, 0.12), 1.0", script, StringComparison.Ordinal);
        Assert.Equal((new StyleTint(0.86, 0.9, 1), new StyleTint(1, 0.62, 0.58), new StyleTint(0.95, 0.16, 0.12)), (MoonLooks.Ordinary, MoonLooks.Omen, MoonLooks.Red));
        Assert.True(File.Exists(Path.Combine(Lot93UnityPackageTests.Root, "docs", "cartes", "lune_fendue.jpg")));
        string view = File.ReadAllText(Path.Combine(Unity, "Game", "MoonView.cs"));
        Assert.Contains("StyleWorld.MoonDirection", view, StringComparison.Ordinal);
        Assert.DoesNotContain("PrimitiveType.Sphere", view, StringComparison.Ordinal);
    }

    // ---- 3. Le ciel de la Nuit Rouge -------------------------------------------------------------------------------------------------

    private static double Luminance(StyleTint t)
    {
        static double Linear(double c) => Math.Pow(c, 2.2);
        return 0.2126 * Linear(t.R) + 0.7152 * Linear(t.G) + 0.0722 * Linear(t.B);
    }

    [Fact]
    public void Nuit_rouge_le_ciel_l_horizon_et_la_brume_rougissent_le_sol_reste_lisible()
    {
        DayLight night = DayCycle.At(23 * 60);
        StyleTint Times(StyleTint a, StyleTint b) => new(a.R * b.R, a.G * b.G, a.B * b.B);
        foreach (StyleTint t in new[] { MoonLooks.SkyTint, MoonLooks.FogTint })
        {
            StyleTint red = Times(night.FogTint, t);
            Assert.True(red.R > 1.4 * red.B && red.R > 1.4 * red.G, "encore bleu : " + (red.R, red.G, red.B));
        }
        StyleTint horizon = Times(night.AmbientTint, MoonLooks.HorizonTint), sky = Times(night.FogTint, MoonLooks.SkyTint);
        Assert.True(horizon.R > 1.4 * horizon.B);
        Assert.True(Luminance(sky) >= Luminance(night.FogTint));   // le ciel ne s'assombrit pas
        // Le sol : moins uniformément rouge qu'avant (1 ; 0,42 ; 0,38), plus clair, et la lune fait le rouge.
        StyleTint before = Times(night.AmbientTint, new StyleTint(1, 0.42, 0.38)), ground = Times(night.AmbientTint, MoonLooks.NightTint);
        Assert.True(Luminance(ground) > 1.5 * Luminance(before));
        StyleTint moonlight = Times(night.SunTint, MoonLooks.MoonlightTint);
        Assert.True(moonlight.R > 2.5 * moonlight.G);
        string world = File.ReadAllText(Path.Combine(Unity, "Game", "StyleWorld.cs"));
        Assert.Contains("skyTint * Tint(MoonLooks.SkyTint)", world, StringComparison.Ordinal);
        Assert.Contains("Quaternion.LookRotation(-_skyMoon.Value", world, StringComparison.Ordinal);   // la lumière vient de la lune qu'on voit
    }

    // ---- 4. Textes -------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Tout_evenement_publie_a_tous_ses_textes_quelle_que_soit_sa_source()
    {
        // Les événements du monde tels qu'ils sont joués : ceux de la zone, les attaques de caravanes, les failles de la lune, l'incendie…
        AdventureSession a = At(20, 22 * 60 + 5, InRedNight);
        var played = a.World.Definition!.Events.ToList();
        Assert.Contains(played, e => e.RedNight);
        Assert.Contains(played, e => e.Kind == WorldEventKind.Caravan);
        Assert.Contains(played, e => e.Kind == WorldEventKind.Fire);
        // … et ceux de toutes les zones reliées.
        WorldZonesLoadResult zones = ZoneJsonReader.ReadLinked(DataDirectory, "zone.vallons", Scenarios, ShippedData, V11TestData.ItemsCatalog);
        var all = played.Concat(zones.Zones.SelectMany(z => z.Events)).ToList();
        Assert.Empty(all.SelectMany(e => EventTexts.Missing(e, V11TestData.Texts)).Distinct());
        // La quête de reprise d'une caravane pillée a les siens.
        foreach (var c in a.World.CaravanBook!.Caravans.Where(c => c.Recovery != null))
            foreach (string moment in new[] { "reprise_ouverte", "coffre", "reprise", "reprise_sans_or" })
                Assert.True(V11TestData.Texts.Has($"text.event.{c.Attack.Id}.{moment}"), c.Id + " " + moment);
        // Les moments vérifiés sont ceux que l'aventure dit.
        var said = Enum.GetValues<WorldEventNoticeKind>().Select(AdventureSession.Moment).ToHashSet();
        Assert.All(all.SelectMany(EventTexts.Moments).Concat(EventTexts.ScarMoments), m => Assert.Contains(m, said));
    }

    [Fact]
    public void Bandeau_et_messages_de_la_Nuit_Rouge_sans_cle_brute()
    {
        AdventureSession a = At(20, 22 * 60 + 5, InRedNight);
        for (int i = 0; i < 8; i++) a.Advance(0.5);
        Assert.StartsWith("En cours : La faille de la lune", a.EventBanner, StringComparison.Ordinal);
        IReadOnlyList<string> said = a.DrainMessages();
        Assert.Contains(said, m => m.Contains("une faille s'ouvre", StringComparison.Ordinal));
        Assert.DoesNotContain(said, m => m.Contains("text.", StringComparison.Ordinal));
    }

    [Fact]
    public void Faille_de_la_lune_sans_texte_refusee_a_son_chemin()
    {
        JsonObject root = JsonNode.Parse(File.ReadAllText(MoonJsonReader.PathIn(DataDirectory)))!.AsObject();
        root["data"]!["rifts"]![1]!["id"] = "lune_faille_muette";
        ZoneDefinition zone = ZoneJsonReader.ReadLinked(DataDirectory, "zone.vallons", Scenarios, ShippedData, V11TestData.ItemsCatalog).Zones[0];
        MoonLoadResult r = MoonJsonReader.Read(root.ToJsonString(), zone, V11TestData.ItemsCatalog, V11TestData.ShippedMerchants, V11TestData.Texts);
        Assert.False(r.IsValid);
        Assert.All(r.Report.Errors, e => Assert.Equal("$.data.rifts[1].id", e.Path));
        Assert.Contains(r.Report.Errors, e => e.Message.Contains("text.event.lune_faille_muette.name", StringComparison.Ordinal));
        Assert.True(MoonJsonReader.Read(root.ToJsonString(), zone, V11TestData.ItemsCatalog, V11TestData.ShippedMerchants, null).IsValid);   // sans textes : non vérifiés
    }

    /// <summary>Les clés que le code compose à partir d'une valeur (un refus, un filtre, un moment) : aucune n'est affichée brute.</summary>
    [Fact]
    public void Cles_composees_par_le_code_toutes_ecrites()
    {
        var missing = new List<string>();
        void All<T>(string prefix, params T[] except) where T : struct, Enum
        {
            foreach (T v in Enum.GetValues<T>())
                if (!except.Contains(v) && !V11TestData.Texts.Has(prefix + v.ToString().ToLowerInvariant())) missing.Add(prefix + v.ToString().ToLowerInvariant());
        }
        All("text.ui.home.why.", HomeRefusal.None);
        All("text.v214.haggle.", HaggleRefusal.None);
        All("text.ui.trade.", TradeRefusal.None);
        All("text.ui.guild.", GuildRefusal.None);
        All("text.ui.v322.arena.refusal.", ArenaRefusal.None);
        All("text.v3246.stall.why.", StallRefusal.None);
        All("text.ui.craft.", CraftRefusal.None);
        All("text.ui.boon.", BoonRefusal.None);
        All("text.ui.inventory.", InventoryRefusal.None);
        All("text.ui.travel.", TravelRefusal.None);
        All("text.ui.forge.refusal.", ForgeRefusal.None);
        All("text.ui.repair.", RepairRefusal.None);
        All("text.ui.collections.refus.", CollectionRefusal.None);
        All<PhotoFilter>("text.ui.v3243.filter.");
        All<HeroPose>("text.ui.v3243.pose.");
        foreach (MoonPhase p in Enum.GetValues<MoonPhase>())
            if (!V11TestData.Texts.Has("text.ui.v3247.lune.phase." + (int)p)) missing.Add("phase " + p);
        Assert.Empty(missing);
    }

    // ---- 5. Tout le monde rentre --------------------------------------------------------------------------------------------------------

    [Fact]
    public void Portes_de_la_Nuit_Rouge_valides_et_devant_de_vrais_batiments()
    {
        AdventureSession a = At(20, 12 * 60, null);
        ZoneDefinition zone = a.World.Definition!;
        MoonLoadResult r = MoonJsonReader.ReadFile(MoonJsonReader.PathIn(DataDirectory), zone, V11TestData.ItemsCatalog, V11TestData.ShippedMerchants, V11TestData.Texts,
            a.World.Narrative!.Book);
        // La zone jouée a déjà les failles ; seules les portes sont jugées ici, l'histoire donnée.
        Assert.DoesNotContain(r.Report.Errors, e => e.Path.StartsWith("$.data.homes", StringComparison.Ordinal));
        IReadOnlyList<MoonHome> homes = a.MoonBook!.Homes;
        Assert.InRange(homes.Count, 25, MoonValidator.MaxHomes);
        var boxes = a.RegionMap.Whole.Obstacles.Where(o => o.Points.Count >= 3 && TownRules.BuildingFor(o.Id) is StyleBuilding.House or StyleBuilding.Inn)
            .Select(o => (X0: o.Points.Min(p => p.X.Raw) / 1e4, Z0: o.Points.Min(p => p.Z.Raw) / 1e4, X1: o.Points.Max(p => p.X.Raw) / 1e4, Z1: o.Points.Max(p => p.Z.Raw) / 1e4)).ToList();
        foreach (MoonHome h in homes)
        {
            double x = h.Position.X.Raw / 1e4, z = h.Position.Z.Raw / 1e4;
            if (h.Npc != "npc.odile")   // son moulin : elle garde sa place de nuit de la V2.1, contre lui
                Assert.True(boxes.Any(b => Math.Max(Math.Max(b.X0 - x, x - b.X1), Math.Max(b.Z0 - z, z - b.Z1)) is >= 0 and <= 1.6), $"{h.Npc} : pas contre un mur");
            Assert.All(homes.Where(o => o != h), o => Assert.True(Math.Pow(o.Position.X.Raw / 1e4 - x, 2) + Math.Pow(o.Position.Z.Raw / 1e4 - z, 2) >= 1.2 * 1.2, h.Npc + " " + o.Npc));
        }
        // La garde, l'aubergiste et le colporteur n'en ont pas : ils restent.
        foreach (string id in new[] { "npc.aubergiste", "npc.gaspard", "npc.archer_garde", "npc.capitaine", "npc.thibaut", "npc.v3242.guetteur_hameau", "npc.colporteur_envers" })
            Assert.Null(a.MoonBook.HomeOf(id));
    }

    /// <summary>PNJ qui restent dehors la Nuit Rouge, et pourquoi. Un PNJ ajouté au monde rentre (une porte dans moon.json) ou s'inscrit ici.</summary>
    private static readonly string[] RestentDehors =
    {
        "npc.gaspard", "npc.capitaine", "npc.archer_garde", "npc.thibaut", "npc.v3242.guetteur_hameau", "npc.guetteuse",   // la garde et les guetteurs veillent
        "npc.colporteur_envers",                                                                                          // Vesprin ne vient que cette nuit-là
        "npc.machefer",                                                                                                    // dans la cage de la garde
        "npc.ysarn", "npc.nyx", "npc.receleur", "npc.deserteur", "npc.meneur_d_ours", "npc.passeuse_du_pont",              // sans toit connu, ou qui se cachent
        "npc.frere_hospitalier", "npc.v3246b.soeur_infirmiere",                                                            // l'hospice de l'abbaye reste ouvert aux blessés
    };

    [Fact]
    public void Chaque_PNJ_dehors_la_nuit_rentre_ou_a_une_raison_de_rester()
    {
        AdventureSession a = At(20, 22 * 60 + 5, InRedNight);
        MoonBook moon = a.MoonBook!;
        var outside = a.World.Narrative!.Book.Npcs.Where(n => (n.ZoneAt(22 * 60 + 5) ?? moon.ZoneId) == moon.ZoneId).Select(n => n.Id).ToList();
        Assert.Empty(outside.Where(id => moon.HomeOf(id) is null).Except(RestentDehors));
        Assert.All(RestentDehors, id => Assert.True(moon.HomeOf(id) is null && outside.Contains(id), id + " : à retirer de la liste"));
        // Les PNJ des échoppes (V3.24.6b à d) rentrent, commis et commanditaires.
        foreach (string id in new[] { "npc.v3246b.commis_forge", "npc.v3246b.commis_officine", "npc.v3246c.commis_menuiserie", "npc.v3246c.commis_lapidaire", "npc.v3246c.intendant_chateau",
                     "npc.v3246d.commis_poissonnerie", "npc.v3246d.commis_comptoir", "npc.v3246d.crieur_du_ponton", "npc.v3246d.chef_des_mineurs" })
            Assert.True(a.World.NpcBehindDoor(Npc(a, id)), id);
    }

    [Fact]
    public void Personne_ne_rentre_devant_un_etal_et_le_prevot_repond_derriere_sa_porte()
    {
        AdventureSession a = At(20, 22 * 60 + 5, InRedNight);
        // À l'étal de son échoppe, F ouvre l'étal : aucun PNJ rentré n'est à portée de parole (3 m) ni n'en gêne l'abord (6 m, la règle des échoppes).
        foreach (var stall in a.StallsBook!.Stalls)
            Assert.All(a.MoonBook!.Homes, h => Assert.True(Metres(stall.At, h.Position) >= 6, stall.Id + " " + h.Npc));
        // Maître Eudes, à travers sa porte, garde ses menus (louer, registre).
        AdventureSession door = Night(Standing(a.MoonBook!.HomeOf("npc.v3246b.prevot")!.Value), true);
        Assert.Equal("npc.v3246b.prevot", door.NpcInReach?.Id);
        Assert.True(door.Interact());
        Assert.NotNull(door.Dialogue);
        Assert.Contains(door.DialogueAnswers, r => r.Contains("Louer", StringComparison.Ordinal));
        Assert.InRange(door.DialogueAnswers.Count, 2, 6);
    }

    [Fact]
    public void Le_compagnon_ne_prend_la_touche_ni_a_la_porte_ni_au_PNJ_rentre()
    {
        // Gaspard compagnon est toujours à deux pas (essai du 21 décembre 2026) : la porte de l'auberge s'ouvre, Renart répond derrière la sienne.
        SavedCharacter hero = V11TestData.Hero().WithCompanions(new SavedCompanions(1, new[] { new SavedCompanion("companion.gaspard") }, new[] { "companion.gaspard" }));
        GroundVector door = Zone.Value.Doors.Single(d => d.Id == "porte_auberge").Position;
        AdventureSession enter = Night(Standing(door), true, hero);
        for (int i = 0; i < 40; i++) enter.Advance(0.05);
        Assert.NotEqual("npc.gaspard", enter.NpcInReach?.Id);
        Assert.Equal("porte", Press(enter, "porte_auberge"));
        AdventureSession talk = Night(Standing(Lune.Value.HomeOf("npc.renart")!.Value), true, hero);
        for (int i = 0; i < 40; i++) talk.Advance(0.05);
        Assert.Equal("npc.renart", talk.NpcInReach?.Id);
    }

    [Fact]
    public void Portes_refus_au_chemin_precis_et_version_1_encore_lue()
    {
        ZoneDefinition zone = ZoneJsonReader.ReadLinked(DataDirectory, "zone.vallons", Scenarios, ShippedData, V11TestData.ItemsCatalog).Zones[0];
        MoonLoadResult Mutated(Action<JsonObject> mutate)
        {
            JsonObject root = JsonNode.Parse(File.ReadAllText(MoonJsonReader.PathIn(DataDirectory)))!.AsObject();
            mutate(root);
            return MoonJsonReader.Read(root.ToJsonString(), zone, V11TestData.ItemsCatalog, V11TestData.ShippedMerchants, V11TestData.Texts, V11TestData.Book(zone));
        }
        string First(MoonLoadResult r) { Assert.False(r.IsValid); return r.Report.Errors[0].Path; }
        JsonArray Homes(JsonObject r) => r["data"]!["homes"]!.AsArray();
        Assert.True(Mutated(_ => { }).IsValid);
        Assert.Equal("$.data.homes[0].npc", First(Mutated(r => Homes(r)[0]!["npc"] = "npc.inconnu")));
        Assert.Equal("$.data.homes[0].npc", First(Mutated(r => Homes(r)[0]!["npc"] = "odile")));
        Assert.Equal("$.data.homes[1].npc", First(Mutated(r => Homes(r)[1]!["npc"] = "npc.odile")));
        Assert.Equal("$.data.homes[0].npc", First(Mutated(r => Homes(r)[0]!.AsObject().Remove("npc"))));
        Assert.Equal("$.data.homes[0].position", First(Mutated(r => Homes(r)[0]!.AsObject().Remove("position"))));
        Assert.Equal("$.data.homes[0].position", First(Mutated(r => Homes(r)[0]!["position"] = new JsonArray(-1075, -48))));   // dans l'épicerie
        Assert.Equal("$.data.homes[0].position", First(Mutated(r => Homes(r)[0]!["position"] = new JsonArray(90000, 0))));
        Assert.Equal("$.data.homes", First(Mutated(r => r["data"]!["homes"] = new JsonArray())));
        Assert.Equal("$.data.homes", First(Mutated(r => r["schemaVersion"] = 1)));   // des portes en version 1
        MoonLoadResult old = Mutated(r =>
        {
            r["schemaVersion"] = 1;
            r["data"]!.AsObject().Remove("homes");
        });
        Assert.True(old.IsValid, old.Report.ToString());
        Assert.Equal((1, 0), (old.Book!.SchemaVersion, old.Book.Homes.Count));
        Assert.Equal("$.schemaVersion", First(Mutated(r => r["schemaVersion"] = 4)));
        // Version 3 (22 décembre 2026) : la phrase de chacun, obligatoire, connue, jamais deux fois la même ; la version 2, sans phrases, est encore lue.
        Assert.Equal("$.data.homes[3].words", First(Mutated(r => Homes(r)[3]!.AsObject().Remove("words"))));
        Assert.Equal("$.data.homes[3].words", First(Mutated(r => Homes(r)[3]!["words"] = "text.v3247.lune.personne.rouge")));
        Assert.Equal("$.data.homes[3].words", First(Mutated(r => Homes(r)[3]!["words"] = "Bonsoir")));
        Assert.Equal("$.data.homes[3].words", First(Mutated(r => Homes(r)[3]!["words"] = (string)Homes(r)[1]!["words"]!)));
        Assert.Equal("$.data.homes[0].words", First(Mutated(r => r["schemaVersion"] = 2)));   // des phrases en version 2
        MoonLoadResult two = Mutated(r =>
        {
            r["schemaVersion"] = 2;
            foreach (JsonNode? h in Homes(r)) h!.AsObject().Remove("words");
        });
        Assert.True(two.IsValid, two.Report.ToString());
        Assert.Equal((2, 39), (two.Book!.SchemaVersion, two.Book.Homes.Count));
        Assert.All(two.Book.Homes, h => Assert.Null(two.Book.WordsOf(h.Npc)));
    }

    [Fact]
    public void La_Nuit_Rouge_passe_avant_la_fete_et_la_journee_des_PNJ_nommes()
    {
        // 21 h 58 : la fête bat son plein, les invités sont sur la place.
        AdventureSession a = At(20, 21 * 60 + 58, InRedNight);
        WorldSession w = a.World;
        Assert.Equal("festival.lanternes", w.Festival?.Id);
        Assert.False(w.RedNightHere);
        Assert.Equal(w.Festival!.Guest("npc.lison")!.Position, w.NpcPosition(Npc(a, "npc.lison")));
        Assert.DoesNotContain(a.NpcStage(), m => m.BehindDoor);
        for (int i = 0; i < 200 && !w.RedNightHere; i++) a.Advance(0.25);
        // 22 h : la lune rougit ; chacun va à sa porte, y compris Lison (invitée), Sauge et Renart (à leur étal), Florentin (le forain).
        Assert.True(w.RedNightHere);
        Assert.NotNull(w.Festival);   // la fête n'est pas annulée : elle attend l'aube
        foreach (MoonHome h in a.MoonBook!.Homes)
        {
            Npc n = Npc(a, h.Npc);
            if (w.NpcAway(n)) continue;
            Assert.Equal(h.Position, w.NpcPosition(n));
            Assert.Equal(WorldSession.RedNightActivity, w.NpcActivity(n));
            Assert.True(w.NpcBehindDoor(n), h.Npc);
        }
        foreach (string id in new[] { "npc.lison", "npc.herboriste", "npc.renart", "npc.forain", "npc.v3246b.prevot", "npc.v3246b.commis_forge", "npc.v3246b.commis_officine" })
        {
            Assert.False(w.NpcAway(Npc(a, id)), id);
            Assert.Equal("à la maison", a.ActivityOf(id));   // « à son étal » : c'était le défaut
            Assert.True(a.NpcStage().Single(m => m.Id == id) is { Present: true, BehindDoor: true }, id);
        }
        // La garde, l'aubergiste et Vesprin restent.
        Assert.Equal("npc.colporteur_envers", w.Narrative!.Book.Npcs.Single(n => n.Id == "npc.colporteur_envers" && w.NpcHere(n)).Id);
        foreach (string id in new[] { "npc.gaspard", "npc.capitaine", "npc.archer_garde", "npc.colporteur_envers", "npc.aubergiste" })
            Assert.False(w.NpcBehindDoor(Npc(a, id)), id);
        Assert.Equal("zone.auberge", w.NpcZone(Npc(a, "npc.aubergiste")));
        // La place du Bourg est vide : à 12 m du puits, plus un PNJ sinon Vesprin.
        Assert.Equal(new[] { "npc.colporteur_envers" }, w.Narrative.Book.Npcs.Where(n => w.NpcHere(n) && !w.NpcBehindDoor(n))
            .Where(n => Math.Pow(w.NpcPosition(n).X.Raw / 1e4 + 1092, 2) + Math.Pow(w.NpcPosition(n).Z.Raw / 1e4 + 38, 2) < 144).Select(n => n.Id));
        // Boutiques : toutes fermées, l'étal de fête compris (il échappait à la règle), sauf l'auberge et le colporteur.
        foreach (var m in w.Market!.Book.Merchants)
            if (m.Id != "merchant.auberge" && m.Id != "merchant.colporteur_envers")
                Assert.NotEqual(TradeRefusal.None, w.TradeStatus(m.Id));
        Assert.Equal(TradeRefusal.None, w.TradeStatus("merchant.auberge"));
        Assert.Equal(FeastRefusal.MerchantAway, w.FeastShopOpen(out _));
        // Son étal, lui, ne suit pas le forain jusqu'à sa porte.
        Assert.Equal(Npc(a, "npc.forain").Position, w.FeastStall!.Value.Position);
        Assert.False(a.MarketCrowdShown);
        Assert.Equal(FeastMood.None, a.FeastMood);
    }

    [Fact]
    public void Rien_n_est_verrouille_on_parle_a_travers_la_porte_et_l_aube_rend_chacun_a_sa_vie()
    {
        AdventureSession a = At(20, 22 * 60 + 5, InRedNight);
        WorldSession w = a.World;
        // Chaque PNJ rentré reste joignable : à sa place, hors de tout mur (validé), et rien ne change à sa présence ni à sa zone.
        foreach (MoonHome h in a.MoonBook!.Homes.Where(h => !w.NpcAway(Npc(a, h.Npc)))) Assert.True(w.NpcHere(Npc(a, h.Npc)), h.Npc);
        // Sans date, une nuit ordinaire : l'emploi du temps d'avant, au centimètre.
        AdventureSession plain = At(20, 22 * 60 + 5, null);
        Assert.Equal("à son étal", plain.ActivityOf("npc.herboriste"));
        Assert.Null(plain.ActivityOf("npc.v3246b.prevot"));
        Assert.DoesNotContain(plain.NpcStage(), m => m.BehindDoor);
        // L'aube : 5 h, plus personne derrière sa porte.
        AdventureSession dawn = At(21, 4 * 60 + 58, InRedNight);
        Assert.True(dawn.World.RedNightHere);
        for (int i = 0; i < 200 && dawn.World.RedNightHere; i++) dawn.Advance(0.25);
        Assert.False(dawn.World.RedNightHere);
        Assert.DoesNotContain(dawn.NpcStage(), m => m.BehindDoor);
    }

    [Fact]
    public void Un_dialogue_ouvert_avant_22_h_retient_le_PNJ()
    {
        AdventureSession a = At(20, 21 * 60 + 58, InRedNight);
        WorldSession w = a.World;
        // Garde-fou du dialogue ouvert (V2.3.1) : lu dans le code, la Nuit Rouge n'est jugée qu'après lui.
        string source = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "src", "EdS.World", "WorldSession.cs"));
        int held = source.IndexOf("if (HeldBy(npc) is { } held) return held.Slot;", StringComparison.Ordinal);
        int refuge = source.IndexOf("return (RefugeActivity, refuge);", StringComparison.Ordinal);
        int red = source.IndexOf("if (RedNightHome(npc) is GroundVector home) return (RedNightActivity, home);", StringComparison.Ordinal);
        Assert.True(refuge > 0 && refuge < held && held < red);
        Assert.False(w.NpcBehindDoor(Npc(a, "npc.lison")));
        Assert.Throws<ArgumentNullException>(() => w.NpcBehindDoor(null!));
    }

    // ---- Relecture indépendante de la PR #421 : la touche F devant une porte d'intérieur ------------------------------------------------

    /// <summary>Portes d'un intérieur devant lesquelles quelqu'un est rentré, à moins de 5 m (2 m de portée de porte, 3 m de parole).</summary>
    public static IEnumerable<object[]> PortesEtVoisins()
    {
        ZoneDefinition zone = Zone.Value;
        MoonBook book = Lune.Value;
        foreach (Door d in zone.Doors)
            foreach (MoonHome h in book.Homes)
                if (Metres(d.Position, h.Position) < 5) yield return new object[] { d.Id, h.Npc };
    }

    private static readonly Lazy<ZoneDefinition> Zone = new(() => ZoneJsonReader.ReadLinked(DataDirectory, "zone.vallons", Scenarios, ShippedData, V11TestData.ItemsCatalog).Zones[0]);

    private static readonly Lazy<MoonBook> Lune = new(() => MoonJsonReader.ReadFile(MoonJsonReader.PathIn(DataDirectory), Zone.Value, V11TestData.ItemsCatalog,
        V11TestData.ShippedMerchants, V11TestData.Texts).Book!);

    private static double Metres(GroundVector a, GroundVector b) => Math.Sqrt(Math.Pow((a.X.Raw - b.X.Raw) / 1e4, 2) + Math.Pow((a.Z.Raw - b.Z.Raw) / 1e4, 2));

    /// <summary>La place où le héros peut se tenir (0,25 m près, hors des obstacles) la plus proche de <paramref name="target"/>.</summary>
    internal static GroundVector Standing(GroundVector target)
    {
        var boxes = Zone.Value.Setup.Space!.Obstacles.Select(o => (X0: o.Points.Min(p => p.X.Raw) / 1e4, Z0: o.Points.Min(p => p.Z.Raw) / 1e4,
            X1: o.Points.Max(p => p.X.Raw) / 1e4, Z1: o.Points.Max(p => p.Z.Raw) / 1e4)).ToList();
        var spots = new List<GroundVector>();
        for (int i = -8; i <= 8; i++)
            for (int j = -8; j <= 8; j++)
            {
                var at = new GroundVector(target.X + EdS.Domain.Numerics.Fixed.FromRatio(i, 4), target.Z + EdS.Domain.Numerics.Fixed.FromRatio(j, 4));
                double x = at.X.Raw / 1e4, z = at.Z.Raw / 1e4;
                if (boxes.All(b => x < b.X0 - 0.6 || x > b.X1 + 0.6 || z < b.Z0 - 0.6 || z > b.Z1 + 0.6)) spots.Add(at);
            }
        return spots.OrderBy(s => Metres(s, target)).First();
    }

    /// <summary>L'aventure à 22 h 05, le héros à <paramref name="at"/>, le hameau reconstruit (l'atelier du charron ouvert).</summary>
    private AdventureSession Night(GroundVector at, bool red, SavedCharacter? who = null)
    {
        string save = Path.Combine(_folder, Guid.NewGuid().ToString("N"), "sauvegarde.json");
        Directory.CreateDirectory(Path.GetDirectoryName(save)!);
        SavedCharacter hero = (who ?? V11TestData.Hero()).WithRebuilds(new SavedRebuilds(new[] { new SavedRebuild("hameau", 0, null, true) }));
        SaveStore.Write(save, new WorldSave("zone.vallons", EssaiSave.TickAt(20, 22 * 60 + 5), 0, new[] { PlayerCharacters.PlacesKey }, hero)
            .WithResume(new SavedResume("place_du_bourg", null, new SavedResumePosition(at, new GroundVector(EdS.Domain.Numerics.Fixed.Zero, EdS.Domain.Numerics.Fixed.FromInt(1))))));
        AdventureSession a = red ? AdventureSession.LoadAt(DataDirectory, Scenarios, save, InRedNight) : AdventureSession.Load(DataDirectory, Scenarios, save);
        a.Advance(0.05);
        a.DrainMessages();
        Assert.Equal(red, a.World.RedNightHere);
        Assert.InRange(Metres(a.World.Zone.Engine.View(a.World.CombatantId).Position!.Value, at), 0, 0.1);
        return a;
    }

    /// <summary>Ce que fait la touche F : « porte » (passée, ou refusée par des ennemis proches) ou « parle ».</summary>
    private static string Press(AdventureSession a, string door)
    {
        string to = Zone.Value.Doors.Single(d => d.Id == door).To;
        bool done = a.Interact();
        IReadOnlyList<string> said = a.DrainMessages();
        if (a.CurrentZone == to || said.Contains(a.Text("text.ui.door_blocked"))) return "porte";
        return a.Dialogue != null || done || said.Any(m => m.Contains("rien à", StringComparison.Ordinal)) ? "parle" : "rien : " + string.Join(" | ", said);
    }

    [Theory]
    [MemberData(nameof(PortesEtVoisins))]
    public void Devant_une_porte_la_Nuit_Rouge_on_entre_et_on_parle_a_deux_places(string door, string npc)
    {
        Door d = Zone.Value.Doors.Single(x => x.Id == door);
        GroundVector home = Lune.Value.HomeOf(npc)!.Value;
        Assert.True(Metres(d.Position, home) >= 3, npc + " trop près de " + door);
        AdventureSession enter = Night(Standing(d.Position), true);
        Assert.Equal(door, enter.DoorInReach?.Id);
        if (enter.NpcInReach != null) Assert.True(enter.DoorFirst);   // l'indication à l'écran lit la même règle
        Assert.Equal("porte", Press(enter, door));
        AdventureSession talk = Night(Standing(home), true);
        if (talk.World.NpcAway(Npc(talk, npc))) return;   // un marchand de passage, hors de sa fête
        Assert.Equal(npc, talk.NpcInReach?.Id);
        Assert.False(talk.DoorFirst);
        Assert.Equal("parle", Press(talk, door));
    }

    [Fact]
    public void L_atelier_du_charron_s_ouvre_aussi_les_nuits_ordinaires()
    {
        // Josse, le doyen, passait ses nuits (et la pluie du soir) exactement devant la porte : F lui parlait toujours, l'atelier était injoignable.
        Door d = Zone.Value.Doors.Single(x => x.Id == "porte_atelier_charron");
        AdventureSession enter = Night(Standing(d.Position), false);
        Assert.Equal("porte", Press(enter, d.Id));
        GroundVector josse = Night(d.Position, false).World is var w ? w.NpcPosition(w.Narrative!.Book.Npc("npc.doyen")) : default;
        Assert.True(Metres(d.Position, josse) >= 3);
        AdventureSession talk = Night(Standing(josse), false);
        Assert.Equal("npc.doyen", talk.NpcInReach?.Id);
        Assert.Equal("parle", Press(talk, d.Id));
        // L'abri de la pluie, le soir, est à la même place.
        Assert.Equal(josse, Npc(talk, "npc.doyen").Schedule.Single(s => s.Rain != null).Rain!.Position);
    }

    [Fact]
    public void Dehors_un_PNJ_qui_n_est_pas_derriere_sa_porte_garde_la_touche_et_une_porte_fermee_ne_la_prend_pas()
    {
        Door d = Zone.Value.Doors.Single(x => x.Id == "porte_auberge");
        GroundVector at = Standing(d.Position);
        AdventureSession plain = Night(at, false);
        Assert.False(plain.DoorFirst);   // une nuit ordinaire : l'ordre d'avant
        // Le hameau pas reconstruit : devant l'atelier fermé, la porte ne passe jamais avant un PNJ.
        string source = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "src", "EdS.Runtime", "AdventureSession.cs"));
        Assert.Contains("World.NpcBehindDoor(npc) && DoorPassable(door) && Distance2(p, door.Position) <= Distance2(p, World.NpcPosition(npc))", source, StringComparison.Ordinal);
        Assert.Contains("if (a.DoorFirst && a.DoorInReach != null) return a.DoorHint;", File.ReadAllText(Path.Combine(Unity, "Game", "EdsGame.cs")), StringComparison.Ordinal);
    }

    [Fact]
    public void Porte_d_un_PNJ_inconnu_refusee_au_chargement()
    {
        string data = Path.Combine(_folder, "data");
        foreach (string file in Directory.EnumerateFiles(DataDirectory, "*", SearchOption.AllDirectories))
        {
            string to = Path.Combine(data, Path.GetRelativePath(DataDirectory, file));
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Copy(file, to);
        }
        string moon = MoonJsonReader.PathIn(data), save = Path.Combine(_folder, "partie.json");
        File.WriteAllText(moon, File.ReadAllText(moon).Replace("\"npc.veuve\"", "\"npc.personne\"", StringComparison.Ordinal));
        SaveStore.Write(save, new WorldSave("zone.vallons", 0, 0, Array.Empty<string>(), V11TestData.Hero()));
        var refused = Assert.Throws<InvalidDataException>(() => AdventureSession.Load(data, Scenarios, save));
        Assert.Contains("npc.personne", refused.Message, StringComparison.Ordinal);
    }

    private static readonly VillageContext Feast = new(WardrobeSeason.Winter, false, true, false), Red = new(WardrobeSeason.Winter, false, true, false, redNight: true);

    private static VillageWorld Village => V258VillageoisTests.SharedWorld;

    [Fact]
    public void Les_habitants_quittent_la_fete_a_22_h_a_pied_et_ne_ressortent_qu_a_l_aube()
    {
        VillageWorld world = Village;
        int dancing = 0, walking = 0;
        foreach (Resident r in world.Residents)
        {
            // Avant 22 h : la même soirée qu'une fête ordinaire ; à 22 h pile, chacun est où il était (aucun saut), puis il marche.
            LifePose before = VillageLife.At(world, r, 22 * 60 - 0.001, Feast), start = VillageLife.At(world, r, 22 * 60, Red);
            Assert.True(Math.Abs(before.X - start.X) + Math.Abs(before.Z - start.Z) < 0.1, r.Id);
            if (before.Place == LifePlace.Feast && !before.Hidden) dancing++;
            if (start.Moving) walking++;
            Assert.Equal(LifePlace.Home, start.Place);
            Assert.True(start.Moving || start.Hidden, r.Id);   // il marche, ou il est déjà rentré : plus personne ne danse
            // Toute la nuit : jamais dehors autrement qu'en marche vers sa porte ; passé minuit, tous rentrés.
            for (int m = 22 * 60; m < 24 * 60; m += 5) Assert.True(VillageLife.At(world, r, m, Red) is { Moving: true } or { Hidden: true }, r.Id + " " + m);
            for (int m = 0; m < 5 * 60; m += 20) Assert.True(VillageLife.At(world, r, m, Red).Hidden, r.Id + " " + m);
            // Sa journée, elle, ne change pas.
            for (int m = 6 * 60; m < 22 * 60; m += 60) Assert.Equal(VillageLife.Target(r, m, Feast).Place, VillageLife.Target(r, m, Red).Place);
            var day = VillageLife.Day(r, Red);
            Assert.Equal(day.Select(s => s.Start).OrderBy(x => x), day.Select(s => s.Start));
        }
        Assert.True(dancing > 50 && walking > 50, dancing + " sur la place, " + walking + " en marche");
    }

    [Fact]
    public void Ni_salut_ni_phrase_de_fete_la_Nuit_Rouge()
    {
        VillageWorld world = Village;
        string[] feast = { "Quelle musique !", "Tu danses ?", "Les lanternes sont belles cette année.", "Goûte-moi ça !", "Joyeuse fête !", "Venez danser !", "Belle fête, hein ?" };
        foreach (Resident r in world.Residents.Take(40))
            for (int turn = 0; turn < 8; turn++)
            {
                Assert.DoesNotContain(VillageLife.ChatLine(r.Id, "x", LifePlace.Feast, Red, turn), feast);
                Assert.DoesNotContain(VillageLife.Greeting(r, 21 * 60, Red, turn), feast);
            }
        Assert.Contains(VillageLife.ChatLine("a", "b", LifePlace.Feast, Feast, 0), feast);
        // Le contexte de la Nuit Rouge refait la journée gardée en mémoire.
        Resident any = world.Residents[0];
        Assert.NotEqual(world.DayOf(any, Feast).Select(s => s.Start), world.DayOf(any, Red).Select(s => s.Start));
    }

    [Fact]
    public void Les_passants_rentrent_a_pied_puis_plus_personne()
    {
        Assert.True(VillageDay.WalkingHome(22 * 60) && VillageDay.WalkingHome(22 * 60 + 29));
        Assert.False(VillageDay.WalkingHome(22 * 60 + 30) || VillageDay.WalkingHome(3 * 60) || VillageDay.WalkingHome(21 * 60 + 59));
        Assert.True(VillageDay.ShownOnRedNight(false, false, 22 * 60 + 5, false));     // en chemin
        Assert.False(VillageDay.ShownOnRedNight(false, false, 22 * 60 + 5, true));     // arrivé
        Assert.False(VillageDay.ShownOnRedNight(false, false, 1 * 60, false));         // une partie reprise à 1 h
        Assert.True(VillageDay.ShownOnRedNight(true, false, 1 * 60, true));            // un PNJ d'une pièce : le cœur seul décide
        Assert.False(VillageDay.ShownOnRedNight(true, true, 1 * 60, false));
        AdventureMap map = V258VillageoisTests.SharedMap;
        VillageSpots spots = VillageDay.Spots(map)!;
        foreach (StyleVillager v in TownModels.Villagers(map, map.AreaFields(map.Roads), 60))
        {
            VillagerGoal home = VillageDay.Home(v, spots)!.Value;
            Assert.True(home.Indoors);
            Assert.False(home.AtPost);
        }
        Assert.Null(VillageDay.Home(new StyleVillager("x", "paysan", VillagerActivity.Idle, 0, 0, 0), null));
    }

    [Fact]
    public void Unity_branche_la_Nuit_Rouge_sur_les_habitants_les_passants_et_les_PNJ()
    {
        string Read(string file) => File.ReadAllText(Path.Combine(Unity, "Game", file));
        string game = Read("EdsGame.cs"), markers = Read("WorldMarkers.cs"), night = Read("SpaceView.Night.cs");
        Assert.Equal(3, game.Split("_arena.Village(a.World.Zone.Time.Minute, a.RedNight);").Length);
        Assert.Equal(3, game.Split("DayLengthMs / 1440.0 / 1000.0, a.RedNight, a.WeddingNow);").Length);
        Assert.Contains("(!m.Present || m.Data.BehindDoor) && m.Shown && !moving", markers, StringComparison.Ordinal);
        Assert.Contains("npc.Present && !npc.BehindDoor && !m.Shown", markers, StringComparison.Ordinal);
        Assert.Contains("VillageDay.ShownOnRedNight(", night, StringComparison.Ordinal);
    }

    // ---- 6. Un seul système d'évènements ------------------------------------------------------------------------------------------------

    [Fact]
    public void Un_seul_systeme_d_evenements_meme_coupe_sous_le_titre()
    {
        string kit = File.ReadAllText(Path.Combine(Unity, "Game", "UiKit.cs"));
        // Le système coupé sous le logo et le titre compte comme existant ; un seul endroit du jeu en crée un.
        Assert.Contains("if (EventSystem.current != null || _events != null) return;", kit, StringComparison.Ordinal);
        Assert.Contains("FindObjectsByType<EventSystem>", kit, StringComparison.Ordinal);
        Assert.Equal(1, Directory.EnumerateFiles(Unity, "*.cs", SearchOption.AllDirectories).Sum(f => File.ReadAllText(f).Split("AddComponent<EventSystem>").Length - 1));
        // Le verrou rend celui qu'il a coupé.
        var held = new InputLock<object>();
        object only = new();
        Assert.Same(only, held.Lock(only));
        Assert.Null(held.Lock(null));   // coupé, il n'est plus « le courant »
        Assert.Same(only, held.Unlock());
        Assert.Null(held.Unlock());
    }
}
