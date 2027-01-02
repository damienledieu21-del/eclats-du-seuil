using System.Text.Json;
using EdS.Runtime;
using Xunit;

namespace EdS.Data.Tests;

/// <summary>
/// V3.28.2 : retouches des dessous d'après les premières photos de Unity (1er janvier 2027), vitesse mesurée par les tournées, et tournée de la campagne. Affichage et
/// outils d'essai seulement.
/// </summary>
[Trait("Category", "World")]
public sealed class V3282RetouchesTests
{
    private static string Root(params string[] path) => Path.Combine(new[] { Lot93UnityPackageTests.Root }.Concat(path).ToArray());

    private static string Game(string file) => File.ReadAllText(Root("unity", "Assets", "EdS", "Game", file));

    private static readonly Lazy<IReadOnlyDictionary<string, DungeonPlan>> Plans = new(() => V16TestData.Interiors.Where(z => z.Underground)
        .Select(z => (z.Id, Plan: DungeonPlan.Of(z, V16TestData.Interiors))).Where(p => p.Plan != null).ToDictionary(p => p.Id, p => p.Plan!));

    private static double Far(double ax, double az, double bx, double bz) => Math.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));

    // --- Matières ------------------------------------------------------------------------------------------------------------------------------------

    /// <summary>La crypte n'est plus dessinée au feutre : joints et fissures rares dans l'image, tons resserrés, mais une vraie matière de près.</summary>
    [Theory]
    [InlineData(DungeonPicture.Ashlar, 0.10)]
    [InlineData(DungeonPicture.Slabs, 0.10)]
    public void La_pierre_a_plus_de_matiere_que_de_trait(DungeonPicture picture, double most)
    {
        byte[] pixels = DungeonImages.Pixels(picture);
        int n = DungeonImages.SideOf(picture);
        var tones = new double[n * n];
        int marked = 0;
        double grain = 0;
        for (int i = 0; i < n * n; i++)
        {
            tones[i] = pixels[i * 4] / 255.0;
            if (pixels[i * 4 + 1] > 100) marked++;
            if (i % n > 0) grain += Math.Abs(tones[i] - tones[i - 1]);
        }
        Assert.True(marked < most * n * n, $"{picture} : {100.0 * marked / (n * n):0.0} % de traits");
        // D'une pierre à l'autre (moyennes sur 20 cm) : pas de damier.
        int cell = n / 16;
        var means = new List<double>();
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                double sum = 0;
                for (int b = 0; b < cell; b++)
                    for (int a = 0; a < cell; a++) sum += tones[(y * cell + b) * n + x * cell + a];
                means.Add(sum / (cell * cell));
            }
        means.Sort();
        Assert.InRange(means[means.Count * 9 / 10] - means[means.Count / 10], 0.04, 0.24);
        Assert.InRange(tones.Average(), 0.42, 0.56);
        Assert.True(grain / (n * n) > 0.006, picture + " : lisse");
    }

    /// <summary>Calcaire (cascade, mine aux cristaux) : plus de traits noirs dessinés ; il reste des draperies et de petits trous.</summary>
    [Fact]
    public void Le_calcaire_n_a_plus_de_traits_noirs()
    {
        byte[] pixels = DungeonImages.Pixels(DungeonPicture.Limestone);
        int n = DungeonImages.SideOf(DungeonPicture.Limestone), cut = 0;
        // Un trait : un point bien plus sombre que la roche à 4 cm de chaque côté, en travers.
        const int away = 10;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int here = pixels[(y * n + x) * 4], left = pixels[(y * n + (x + n - away) % n) * 4], right = pixels[(y * n + (x + away) % n) * 4];
                if (Math.Min(left, right) - here > 30) cut++;
            }
        Assert.InRange(1000.0 * cut / (n * n), 0.1, 2.5);   // pour mille ; 7,8 avant
    }

    [Fact]
    public void Le_bois_de_mine_est_gris_brun_et_la_roche_des_galeries_grise()
    {
        static double Vivid((double R, double G, double B) c) => (Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B))) / Math.Max(c.R, Math.Max(c.G, c.B));
        Assert.InRange(Vivid(DungeonStyle.Wood.Light), 0.10, 0.28);
        DungeonStyle gallery = DungeonStyle.Of(DungeonTheme.Gallery);
        foreach ((double, double, double) c in new[] { gallery.Wall.Light, gallery.Wall.Dark, gallery.Floor.Light, gallery.Floor.Dark }) Assert.True(Vivid(c) < 0.07);
        Assert.True(Vivid(gallery.Glow) > 0.5);   // le violet vient des veines
        Assert.True(Vivid(gallery.Dark) < 0.15 && gallery.Plain > 0.4);
        // Les égouts loin des lanternes : le fond est le plus haut de tous, et reste une pénombre.
        double sewer = DungeonStyle.Of(DungeonTheme.Sewer).Dark.G;
        Assert.InRange(sewer, 0.07, 0.13);
        Assert.All(DungeonStyle.Themes, t => Assert.True(DungeonStyle.Of(t).Dark.G <= sewer));
    }

    // --- Lampes --------------------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Chaque_lanterne_pend_devant_ce_qui_la_porte()
    {
        int posts = 0, walls = 0;
        foreach ((string id, DungeonPlan plan) in Plans.Value)
            foreach (DungeonLamp l in DungeonLamps.For(plan))
            {
                DungeonBox? box = plan.Boxes.Where(b => b.Id == l.Id).Select(b => (DungeonBox?)b).FirstOrDefault();
                if (box is DungeonBox post && MineLooks.PieceFor(post.Id) == MinePiece.Prop)
                {
                    posts++;
                    Assert.True(l.Mounted, id + "/" + l.Id);
                    Assert.InRange(post.Distance(l.X, l.Z), 0.08, 0.25);   // hors du poteau, tout contre
                    Assert.True(l.Height - 0.18 > 2.0, "au-dessus des têtes");
                    Assert.True(plan.Rock(l.X + l.Nx, l.Z + l.Nz) < 0, "vers la salle");
                }
                // Une paroi maçonnée au milieu d'une salle n'a pas de retrait : la lampe y était murée, son halo seul traversait la pierre.
                if (l.Mounted && l.Flame && plan.Theme is DungeonTheme.Crypt or DungeonTheme.Sewer && plan.Outside(l.X, l.Z) <= 0)
                {
                    walls++;
                    Assert.True(plan.Rock(l.X, l.Z) < 0, $"{id}/{l.Id} est dans la pierre");
                    Assert.True(l.Height - (l.Kind == DungeonLampKind.Torch ? 0.72 : 0.18) > 2.0, id + "/" + l.Id + " descend dans le passage");
                }
            }
        Assert.True(posts >= 8 && walls >= 3, posts + " poteaux, " + walls + " parois");
        // Un halo plus petit et plus doux, qui s'efface tout près de l'œil.
        string hlsl = Game("Lueurs.hlsl");
        Assert.Contains("saturate(distance(oeil, centre) - 0.5)", hlsl);
        DungeonPlan mine = Plans.Value["zone.mine_galeries"];
        Assert.All(DungeonGlow.Quads(mine, DungeonLamps.For(mine), 1).Where(q => q.Kind == DungeonGlint.Halo), q => Assert.True(q.Width <= 1.0));
    }

    // --- Lumière des personnages -----------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Un_personnage_a_une_face_eclairee_du_cote_de_la_lampe_et_n_est_jamais_noir()
    {
        foreach ((string id, DungeonPlan plan) in Plans.Value)
        {
            IReadOnlyList<DungeonLamp> lamps = DungeonLamps.For(plan);
            for (double x = plan.X0 + 1; x < plan.X1; x += 3)
                for (double z = plan.Z0 + 1; z < plan.Z1; z += 3)
                {
                    (double dx, double dy, double dz) = DungeonGlow.Side(plan, lamps, x, z, 1);
                    Assert.Equal(1, dx * dx + dy * dy + dz * dz, 6);
                    Assert.True(dy >= DungeonGlow.SideLeast - 1e-9, "jamais rasante");
                    (double r, double g, double b) = DungeonGlow.Ambience(plan, lamps, x, z, 1);
                    (double ar, double ag, double ab) = DungeonGlow.Around(r, g, b);
                    Assert.True(ag > g * 0.3, id + " : à contre-jour, trop noir");
                }
            foreach (DungeonLamp l in lamps.Where(l => l.Mounted && l.Flame))
            {
                // À deux mètres devant la lampe, sans autre lampe plus proche : la lumière vient d'elle.
                double x = l.X + l.Nx * 2, z = l.Z + l.Nz * 2;
                if (lamps.Any(o => o.Id != l.Id && Far(o.X, o.Z, x, z) < 6) || !plan.Sees(l.X + l.Nx * 0.4, l.Z + l.Nz * 0.4, x, z)) continue;
                (double dx, _, double dz) = DungeonGlow.Side(plan, lamps, x, z, 0);
                Assert.True(-(dx * l.Nx + dz * l.Nz) > 0.5, id + "/" + l.Id);
            }
        }
        string mood = Game("DungeonMood.cs");
        Assert.Contains("StyleWorld.SetCaveSide(_side, _fill);", mood);
        // Les objets et l'eau ont déjà leur remplissage : l'ambiance des personnages n'y compte qu'en partie.
        Assert.Contains("SampleSH(p.normale), 0.0h) * OBJET_AMBIANCE", Game("Objet.shader"));
        Assert.Contains("SampleSH(haut), 0.0h) * OBJET_AMBIANCE", Game("EauDessous.shader"));
    }

    // --- Récoltes et rideau ------------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Les_recoltes_des_dessous_ont_la_matiere_du_lieu()
    {
        using JsonDocument crafting = JsonDocument.Parse(File.ReadAllText(Root("data", "v0", "world", "crafting.json")));
        var codes = new HashSet<string>();
        void Walk(JsonElement e)
        {
            if (e.ValueKind == JsonValueKind.Array) foreach (JsonElement c in e.EnumerateArray()) Walk(c);
            if (e.ValueKind != JsonValueKind.Object) return;
            if (e.TryGetProperty("profession", out _) && e.TryGetProperty("zone", out JsonElement zone) && Plans.Value.ContainsKey(zone.GetString()!) && LotCModels.ForNode(e.GetProperty("id").GetString()) is string code) codes.Add(code);
            foreach (JsonProperty p in e.EnumerateObject()) Walk(p.Value);
        }
        Walk(crafting.RootElement);
        Assert.True(codes.Count >= 6, string.Join(", ", codes));
        Assert.All(codes, c => Assert.Contains(c, PropMatter.Tuned));
        // Un filon d'argent brille d'argent, pas de sa pierre ; un amas de cristal luit.
        KitMatter silver = PropMatter.Of("C_RE_MI_D05");
        Assert.True(silver.Ore > 0.5 && silver.Crystal == 0 && silver.Glow.R > 0.6 && silver.Tint.R < 0.7);
        Assert.Equal(1, PropMatter.Of("C_RE_MI_D08").Crystal);
        Assert.Contains("if (under) DungeonArt.Dress(m.Body", Game("WorldMarkers.cs"));
        Assert.Contains("_Filon", Game("Objet.shader"));
    }

    /// <summary>Deux filons de métaux différents à la même matière d'origine (le rocher du catalogue, sans les modèles du lot C) : chacun son réglage.</summary>
    [Fact]
    public void Deux_modeles_a_la_meme_matiere_ont_chacun_leur_copie()
    {
        var copies = new KitCopies<object>();
        var owned = new List<object>();
        object rock = new object(), other = new object();
        int made = 0;
        object? Make(object source, string model)
        {
            made++;
            return model == "sans_image" ? null : model + "/" + PropMatter.Of(model).Glow.R;
        }
        object? copper = copies.Of(rock, "C_RE_MI_D04", Make, owned.Add), silver = copies.Of(rock, "C_RE_MI_D05", Make, owned.Add);
        Assert.NotEqual(copper, silver);
        Assert.Same(copper, copies.Of(rock, "C_RE_MI_D04", Make, owned.Add));   // une seule copie par modèle
        Assert.NotSame(copper, copies.Of(other, "C_RE_MI_D04", Make, owned.Add));
        Assert.Null(copies.Of(rock, "sans_image", Make, owned.Add));
        Assert.Null(copies.Of(rock, "sans_image", Make, owned.Add));
        Assert.Equal(4, made);   // le refus aussi est retenu
        Assert.Equal(3, owned.Count);
        foreach (string file in new[] { "SpaceView.Kit.cs", "WorldMarkers.cs" }) Assert.Contains("new KitCopies<Material>()", Game(file));
        Assert.Contains("known.Of(source, model, Kit, own)", Game("DungeonArt.cs"));
    }

    [Fact]
    public void Le_rideau_d_eau_est_un_voile_qui_s_efface_pres_de_la_camera()
    {
        IReadOnlyList<GlintQuad> veil = DungeonGlow.Curtain(4.6, 4.4, 0, 1);
        Assert.InRange(veil.Count, 1, 3);
        Assert.All(veil, q => Assert.Equal(DungeonGlint.Curtain, q.Kind));
        // Toutes les nappes l'une sur l'autre, au plus clair : encore loin du blanc (l'exposition des dessous multiplie par 2,5).
        Assert.True(veil.Sum(q => Math.Max(q.Color.R, Math.Max(q.Color.G, q.Color.B))) * 2.55 < 1.6);
        string hlsl = Game("Lueurs.hlsl");
        Assert.Contains("smoothstep(0.8, 3.4, devant)", hlsl);
        Assert.Contains("* smoothstep(0.6, 2.8, pres)", hlsl);   // les rais du jour aussi
        Assert.Contains("DungeonMood.Curtain(", Game("SpaceView.Cave.cs"));
    }

    /// <summary>FXC refuse une dérivée d'écran dans un branchement : toutes sont prises avant.</summary>
    [Fact]
    public void Les_veines_s_elargissent_au_loin_sans_derivee_dans_un_branchement()
    {
        string hlsl = Game("Dessous.hlsl");
        int start = hlsl.IndexOf("DessousPoint DessousCalcul(", StringComparison.Ordinal), branch = hlsl.IndexOf("UNITY_BRANCH", start, StringComparison.Ordinal);
        string after = hlsl.Substring(branch);
        foreach (string term in new[] { "ddx(", "ddy(", "fwidth(" }) Assert.DoesNotContain(term, after);
        Assert.Contains("float largeur = max(0.0167, maille * 1.4);", after);
    }

    // --- Tournées ------------------------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void La_tournee_de_la_campagne_prend_les_places_et_les_noms_du_30_decembre()
    {
        string[] names =
        {
            "car_est", "car_sud", "car_nord", "car_haut", "vil_riv_n", "vil_pont", "vil_lac", "vil_lac_est", "vil_ouest", "vil_haut", "fer_ouest", "fer_sud", "fer_haut", "val_aval", "val_amont",
            "val_haut", "val_cote", "lac_rive", "lac_est", "lac_haut", "lac_nord", "min_nord", "min_ouest", "min_haut", "ber_est", "ber_nord", "ber_ouest", "ber_haut",
        };
        Assert.Equal(names, CountryTourPlan.Stops.SelectMany(s => s.Shots).Select(s => s.Id));
        Assert.Equal(new[] { "hameau_de_la_carriere", "place_du_village", "ferme_des_champs", "gue_de_la_vallee", "pontons_du_lac", "hameau_des_mineurs", "bergerie" }, CountryTourPlan.Stops.Select(s => s.SafePoint));
        using JsonDocument zone = JsonDocument.Parse(File.ReadAllText(Root("data", "v0", "world", "zones", "vallons.json")));
        string text = zone.RootElement.GetRawText();
        Assert.All(CountryTourPlan.Stops, s => Assert.Contains("\"" + s.SafePoint + "\"", text));
        Assert.All(CountryTourPlan.Stops, s => Assert.All(s.Shots, v => Assert.True(Far(v.X, v.Z, s.Shots[0].X, s.Shots[0].Z) < 90 && Far(v.X, v.Z, v.TargetX, v.TargetZ) > 10)));
        Assert.Equal(new DateTime(2027, 7, 15), DateTimeOffset.FromUnixTimeSeconds(CountryTourPlan.SummerUtc).UtcDateTime.Date);
        string guide = File.ReadAllText(Root("docs", "UNITY.md")), menu = File.ReadAllText(Root("unity", "Assets", "EdS", "Editor", "EdsCountryTour.cs")), tour = Game("CountryTour.cs");
        foreach (string name in new[] { "Photos", "Photos d'été" })
        {
            Assert.Contains("Éclats du Seuil/Essais/Campagne/" + name + "\"", menu);
            Assert.Contains("Essais → Campagne → " + name, guide);
        }
        // Tout ce que la tournée force est rendu à la fin, même interrompue.
        string end = tour.Substring(tour.IndexOf("private void OnDestroy()", StringComparison.Ordinal));
        foreach (string term in new[] { "StyleWeather.Forced = _weatherBefore;", "LightTuning.ShowMinute(_minuteBefore ?? -1);", "SeasonView.SetTrialUtc(_dateBefore);", "Steady(null);", "_probe?.Dispose();" }) Assert.Contains(term, end);
    }

    /// <summary>Remarque de Codex : les trois distances (dehors, pièce, dessous) sont gardées, fixées et rendues ; sinon la chapelle se mesure au zoom du joueur.</summary>
    [Fact]
    public void La_vue_d_une_tournee_fixe_et_rend_les_trois_distances()
    {
        string rig = Game("CameraRig.cs");
        string steady = rig.Substring(rig.IndexOf("internal void Steady(float? yaw)", StringComparison.Ordinal));
        steady = steady.Substring(0, steady.IndexOf("private bool _steady;", StringComparison.Ordinal));
        foreach ((string field, string kept, string start) in new[]
        {
            ("_distance", "_steadyDistance", "DefaultDistance"), ("_roomDistance", "_steadyRoom", "DungeonDistance"), ("_indoorDistance", "_steadyIndoor", "IndoorMaxDistance"),
        })
        {
            Assert.Contains(kept + " = " + field + ";", steady);
            Assert.Contains(field + " = " + kept + ";", steady);
            Assert.Contains(field + " = (float)CameraRules." + start + ";", steady);
        }
    }

    /// <summary>Remarque de Codex : le côté mesuré part du héros, jamais de la caméra ni du côté laissé par le joueur ; sinon deux tournées ne se comparent pas.</summary>
    [Fact]
    public void Une_tournee_mesure_toujours_la_meme_vue()
    {
        Assert.Contains("adventure.TryPlayerPosition(out double heroX, out double heroZ)", Game("TourProbe.cs"));
        string country = Game("CountryTour.cs"), dungeon = Game("DungeonTour.cs");
        Assert.Contains("TourProbe.YawFrom(_game.TourAdventure, first.TargetX, first.TargetZ)", country);
        Assert.Contains("around != null ? TourProbe.YawFrom(_adventure, around.X, around.Z) : 0f;", dungeon);
        Assert.DoesNotContain("rig.Yaw", dungeon);
        Assert.DoesNotContain("YawTo(", country + dungeon);
        // Une seule tournée à la fois : chacune refuse de partir pendant les deux autres (elles tiennent la même caméra, l'heure et le temps).
        string light = Game("LightTour.cs");
        Assert.Contains("_running != null || CountryTour.Running || LightTour.Running", dungeon);
        Assert.Contains("_running != null || DungeonTour.Running || LightTour.Running", country);
        Assert.Contains("_running != null || DungeonTour.Running || CountryTour.Running", light);
        // Déjà au point sûr, le voyage ne replace pas le héros : un détour par un autre arrêt, puis retour ; jamais une mesure depuis la place du joueur.
        Assert.Contains("if (refusal == TravelRefusal.AlreadyHere)", country);
        Assert.Contains("Go(CountryTourPlan.Detour(stop.SafePoint));", country);
        Assert.Contains("if (refusal != TravelRefusal.None)", country);
        Assert.All(CountryTourPlan.Stops, s => Assert.Contains(CountryTourPlan.Stops, o => o.SafePoint == CountryTourPlan.Detour(s.SafePoint) && o.SafePoint != s.SafePoint));
    }

    [Fact]
    public void La_vitesse_d_un_lieu_se_lit_sur_une_ligne()
    {
        var speed = new TourSpeed();
        Assert.Equal("ici : pas mesuré", speed.Line("ici"));
        for (int i = 0; i < 78; i++) speed.Add(0.025, 300, 184000);
        speed.Add(0.060, 312, 190000);
        Assert.True(speed.Done);
        Assert.Equal(79 / 2.01, speed.Average, 6);
        Assert.Equal("ici : 39,3 images/s ; pire image 60 ms ; 300 dessins ; 184 076 triangles", speed.Line("ici"));
        speed.Clear();
        speed.Add(double.NaN, 1, 1);
        speed.Add(2.1, -1, -1);
        Assert.Equal("ici : 0,5 images/s ; pire image 2100 ms ; dessins et triangles non donnés par Unity", speed.Line("ici"));
        string report = TourSpeed.Report("Dessous", "i5-760 ; GTX 470", new[] { "a", "b" });
        Assert.EndsWith("\n\na\nb\n", report);
        // Les deux tournées mesurent avec la vue du jeu, jamais celle laissée par la souris.
        foreach (string file in new[] { "DungeonTour.cs", "CountryTour.cs" }) Assert.Contains("_probe.Measure(", Game(file));
        string rig = Game("CameraRig.cs");
        Assert.Contains("if (_steady) return;", rig);
        Assert.Contains("PlayerPrefs.SetFloat(PitchKey, _steadyPitch);", rig);   // rien de la tournée dans les réglages gardés
    }
}
