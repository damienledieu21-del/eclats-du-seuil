using System.Text.Json;
using EdS.Data.Saves;
using EdS.World;
using EdS.Domain.Time;
using EdS.Runtime;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23.17 (décisions de Damien du 18 décembre 2026, 0 h 22) : en hiver, la neige tombe à la place de la pluie (règle « neige ou pluie »
/// <see cref="SnowfallLooks"/>, quantités selon la machine) ; la chute gelée du dehors prend la cascade de glace sculptée de Tripo
/// (<see cref="IceFallLooks"/>), avec repli sur les formes simples. Affichage seulement : aucune règle, donnée, sauvegarde ni journal ne change.
/// </summary>
[Trait("Category", "World")]
public sealed class V32317NeigeTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v32317_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    /// <summary>Le 17 décembre 2026 à 23 h 30, heure de Paris : l'essai de la PR #387 (hiver, glace prise, neige de plaine qui vient).</summary>
    private static readonly long Essai = new DateTimeOffset(2026, 12, 17, 23, 30, 0, TimeSpan.FromHours(1)).ToUnixTimeSeconds();

    private static string Root(params string[] path) => Path.Combine(new[] { Lot93UnityPackageTests.Root }.Concat(path).ToArray());

    private AdventureSession Session(string? zone = null)
    {
        string save = Path.Combine(_folder, Guid.NewGuid().ToString("N"), "sauvegarde.json");
        Directory.CreateDirectory(Path.GetDirectoryName(save)!);
        if (zone != null) SaveStore.Write(save, new WorldSave(zone, 0, 0, Array.Empty<string>(), V11TestData.Hero()));
        AdventureSession a = AdventureSession.Load(DataDirectory, Path.Combine(AppContext.BaseDirectory, "scenarios"), save);
        a.Advance(0.05);
        return a;
    }

    [Fact]
    public void Neige_ou_pluie_selon_la_saison_montree()
    {
        // Été, printemps, automne installés : la pluie reste de la pluie.
        for (int season = 0; season < 3; season++)
            Assert.Equal(0, SnowfallLooks.SnowShare(SeasonLook.Steady(season), 0));
        // Hiver installé : toute la chute est de la neige.
        Assert.Equal(1, SnowfallLooks.SnowShare(SeasonLook.Steady(3), 0));
        // L'hiver qui vient (transition de l'automne) : mêlée de pluie, de plus en plus de neige.
        double previous = -1;
        foreach (float t in new[] { 0f, 0.25f, 0.5f, 0.75f, 1f })
        {
            double share = SnowfallLooks.SnowShare(SeasonLook.Of(3, 2, t, 0f), 0);
            Assert.InRange(share, 0, 1);
            Assert.True(share >= previous);
            previous = share;
        }
        Assert.Equal(0, SnowfallLooks.SnowShare(SeasonLook.Of(3, 2, 0f, 0f), 0));
        // Lac gelé ou neige de plaine, même hors de l'hiver (un printemps qui garde sa glace) : neige.
        Assert.Equal(1, SnowfallLooks.SnowShare(SeasonLook.Of(0, 3, 0.2f, 1f), 0), 6);
        Assert.Equal(0.5, SnowfallLooks.SnowShare(new SeasonLook(0.5f, 0.5f, 0.5f, 0.6f, SeasonLook.WinterSnow / 2, 0f, 2, 1f), 0), 6);
        // Neige du col : seulement au-dessus de sa limite (fondu de SnowBand mètres en dessous).
        var pass = new SeasonLook(0.5f, 0.5f, 0.5f, 0.6f, 0f, 0f, 2, 1f, SeasonLook.WinterSnow, 220f);
        Assert.Equal(0, SnowfallLooks.SnowShare(pass, 100));
        Assert.Equal(0, SnowfallLooks.SnowShare(pass, 220 - SeasonLook.SnowBand));
        Assert.Equal(0.5, SnowfallLooks.SnowShare(pass, 220 - SeasonLook.SnowBand / 2), 6);
        Assert.Equal(1, SnowfallLooks.SnowShare(pass, 400));
        Assert.Equal(0, SnowfallLooks.SnowShare(pass, double.NaN));
        // L'Envers (sa saison figée : un automne mort) : rien ne tombe en neige.
        Assert.Equal(0, SnowfallLooks.SnowShare(EnversLook.Season, 0));
        Assert.Equal(0, SnowfallLooks.SnowShare(EnversLook.Season, 1000));
        // Partage : rien n'est perdu, rien n'est inventé.
        Assert.Equal((0.8, 0.0), SnowfallLooks.Split(0.8, 0));
        Assert.Equal((0.0, 0.8), SnowfallLooks.Split(0.8, 1));
        (double rain, double snow) = SnowfallLooks.Split(0.8, 0.25);
        Assert.Equal(0.8, rain + snow, 9);
        Assert.Equal((0.0, 0.0), SnowfallLooks.Split(double.NaN, 0.5));
        Assert.Equal((1.0, 0.0), SnowfallLooks.Split(3, -2));
        // Revue Codex de la PR #389 : à l'abri, l'hiver reste l'hiver (Indoors garde la saison) : la part de neige vaut 1, mais on entend
        // la pluie sur le toit, entière ; dehors, seulement la part de pluie.
        SeasonLook indoorsWinter = SeasonLook.Steady(3).Indoors();
        Assert.Equal(1, SnowfallLooks.SnowShare(indoorsWinter, 0));
        Assert.Equal(0.8, SnowfallLooks.HeardRain(0.8, SnowfallLooks.SnowShare(indoorsWinter, 0), true), 9);
        Assert.Equal(0, SnowfallLooks.HeardRain(0.8, 1, false), 9);
        Assert.Equal(0.6, SnowfallLooks.HeardRain(0.8, 0.25, false), 9);
        Assert.Equal(0, SnowfallLooks.HeardRain(double.NaN, 0, true));
    }

    [Fact]
    public void Aux_Vallons_le_soir_de_l_essai_la_pluie_tombe_en_neige_et_en_ete_en_pluie()
    {
        AdventureSession a = Session();
        a.SetCivilTime(Essai);
        Assert.Equal(1, SnowfallLooks.SnowShare(a.SeasonShown, 0));
        a.SetCivilTime(new DateTimeOffset(2026, 8, 15, 12, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds());
        Assert.Equal(0, SnowfallLooks.SnowShare(a.SeasonShown, 0));
        // Dans l'Envers, même le soir de l'essai : rien.
        AdventureSession envers = Session("zone.envers_vallons");
        envers.SetCivilTime(Essai);
        Assert.Equal(0, SnowfallLooks.SnowShare(envers.SeasonShown, 0));
        // Dans un dessous, la météo ne fait rien tomber (Sheltered : ni pluie ni neige, voir le branchement Unity).
        Assert.True(Session("zone.grotte_cascade").Sheltered);
    }

    [Fact]
    public void Saison_affichee_une_seule_regle_en_solo_et_en_reseau()
    {
        // Relecture indépendante de la PR #389 : en réseau, SyncServer prenait la saison brute, même dans l'Envers.
        SeasonState winter = SeasonCalendar.AtUtc(Essai);
        SeasonLook raw = SeasonLook.Of(winter);
        Assert.Equal(1, SnowfallLooks.SnowShare(raw, 0));
        Assert.Equal(EnversLook.Season, SeasonLook.Displayed(raw, true, false));
        Assert.Equal(EnversLook.Season, SeasonLook.Displayed(raw, true, true));
        Assert.Equal(0, SnowfallLooks.SnowShare(SeasonLook.Displayed(raw, true, false), 0));
        Assert.Equal(raw, SeasonLook.Displayed(raw, false, false));
        Assert.Equal(raw.Indoors(), SeasonLook.Displayed(raw, false, true));
        // Le solo suit la même règle : l'Envers le soir de l'essai montre son automne figé.
        AdventureSession envers = Session("zone.envers_vallons");
        envers.SetCivilTime(Essai);
        Assert.Equal(SeasonLook.Displayed(envers.SeasonShown, true, false), envers.SeasonShown);
        Assert.Equal(EnversLook.Season, envers.SeasonShown);
        // Les deux appels passent par la règle : SyncServer (réseau, avec l'Envers de l'aventure montrée) et SeasonShown (solo).
        string season = File.ReadAllText(Root("unity", "Assets", "EdS", "Game", "SeasonView.cs"));
        string sync = season.Substring(season.IndexOf("public void SyncServer(", StringComparison.Ordinal));
        sync = sync.Substring(0, sync.IndexOf("private void Show(", StringComparison.Ordinal));
        Assert.Contains("SeasonLook look = SeasonLook.Displayed(SeasonLook.Of(state), envers, false);", sync);
        Assert.Contains("Show(look);", sync);
        Assert.Contains("_seasonView.SyncServer(client.ServerCivilNow.Value, _adventure != null && _adventure.InEnvers);",
            File.ReadAllText(Root("unity", "Assets", "EdS", "Game", "EdsGame.cs")));
        Assert.Contains("return SeasonLook.Displayed(look, World.Definition?.Envers == true, World.Definition?.Sheltered == true);",
            File.ReadAllText(Root("src", "EdS.Runtime", "AdventureSession.cs")));
    }

    [Fact]
    public void Quantites_selon_la_machine_et_flocons_lents()
    {
        SnowfallProfile phone = SnowfallLooks.Profile(DeviceTier.Phone), modest = SnowfallLooks.Profile(DeviceTier.Modest),
            full = SnowfallLooks.Profile(DeviceTier.Full);
        Assert.True(phone.MaxFlakes < modest.MaxFlakes && modest.MaxFlakes < full.MaxFlakes);
        Assert.True(phone.Area < modest.Area && modest.Area < full.Area);
        foreach (SnowfallProfile p in new[] { phone, modest, full })
        {
            // La colonne de référence remplie ne dépasse jamais le plafond ; une colonne plus haute baisse le débit d'autant.
            var reference = SnowfallLooks.Column(0, p.MinSpeed);
            Assert.True(p.Rate * reference.RateFactor * reference.Lifetime <= p.MaxFlakes, "plafond de flocons");
            var high = SnowfallLooks.Column(40, p.MinSpeed);
            Assert.True(p.Rate * high.RateFactor * high.Lifetime <= p.MaxFlakes + 1e-6, "plafond, caméra haute");
            // Lents (bien plus lents que la pluie), petits, et ils dérivent.
            Assert.True(p.MaxSpeed < WeatherCycle.DropMinSpeed / 5);
            Assert.True(p.MinSpeed > 0 && p.MinSpeed < p.MaxSpeed);
            Assert.True(p.MinSize > 0 && p.MinSize < p.MaxSize && p.MaxSize < 0.2);
            Assert.True(p.Drift > 0 && p.DriftFrequency > 0);
        }
        // Les flocons naissent au-dessus de la caméra et vivent jusqu'au sol.
        var column = SnowfallLooks.Column(25, 0.9);
        Assert.Equal(29, column.Height, 9);
        Assert.True(column.Lifetime * 0.9 >= column.Height);
        Assert.Equal(SnowfallLooks.MinColumn, SnowfallLooks.Column(double.NaN, 0.9).Height, 9);
        Assert.Throws<ArgumentOutOfRangeException>(() => SnowfallLooks.Column(0, 0));
    }

    private static Waterfall Fall => new Waterfall("falaise_x", "riviere_x", 100, 50, 0, -1, 4.2, 15.5, 5, 1.2);

    [Fact]
    public void Cascade_de_glace_sculptee_devant_la_falaise()
    {
        IceFallPose pose = IceFallLooks.Pose(Fall, IceFallLooks.ModelSize);
        // Face de glace vers le large (−z) ; le rideau de glace a la largeur de la nappe à mi-hauteur (V3.23.21 : t = √½, rideau = 0,6 du
        // modèle) ; de la lèvre à Sink sous l'eau.
        Assert.Equal(180, Math.Abs(pose.Yaw), 6);
        Assert.Equal(4.2 * (1 + WaterfallLooks.Widen * Math.Sqrt(0.5)) / IceFallLooks.CurtainShare, pose.Width, 9);
        Assert.Equal(15.5 + IceFallLooks.Sink, pose.Height, 9);
        // Épaisseur à la plus petite des deux échelles ; l'avant du pied au pied de la nappe, le dos dans la roche.
        double k = Math.Min(pose.Width / IceFallLooks.ModelSize.Long, pose.Height / IceFallLooks.ModelSize.Height);
        Assert.Equal(IceFallLooks.ModelSize.Short * k, pose.Depth, 9);
        Assert.Equal(100, pose.X, 9);
        Assert.Equal(Fall.FootZ, pose.Z - pose.Depth / 2, 9);
        Assert.True(pose.Z + pose.Depth / 2 > Fall.Z, "le dos rentre dans la falaise");
        // Une chute tournée vers +x : lacet de 90°.
        Assert.Equal(90, IceFallLooks.Pose(new Waterfall("f", "r", 0, 0, 1, 0, 5, 10, 3, 1.2), IceFallLooks.ModelSize).Yaw, 6);
        Assert.Throws<ArgumentOutOfRangeException>(() => IceFallLooks.Pose(Fall, (0, 1, 1)));
        // La sculpture seulement une fois la chute prise, et seulement si le modèle est là ; sinon les formes simples (repli).
        Assert.False(IceFallLooks.Shown(1, false));
        Assert.False(IceFallLooks.Shown(0.3, true));
        Assert.False(IceFallLooks.Shown(double.NaN, true));
        Assert.True(IceFallLooks.Shown(FrozenFallLooks.CurtainFrom, true));
        Assert.True(IceFallLooks.Shown(1, true));
        Assert.Equal(FrozenFallLooks.CurtainShown(0.48), IceFallLooks.Shown(0.48, true));   // même seuil arrondi que le rideau
        // Nom du modèle d'un fichier (étape « Préparer l'essai de style »).
        Assert.Equal("cascade_glace", IceFallLooks.NameOf("Assets/EdS/Modeles/Resources/Cascade/cascade_glace.fbx"));
        Assert.Equal("cascade_glace", IceFallLooks.NameOf("Assets\\EdS\\Modeles\\Resources\\Cascade\\cascade_glace.FBX"));
        Assert.Null(IceFallLooks.NameOf("Assets/EdS/Modeles/Resources/Cascade/autre.fbx"));
        Assert.Null(IceFallLooks.NameOf("Assets/EdS/Modeles/Resources/Vallee/cascade_glace.fbx"));
        Assert.Null(IceFallLooks.NameOf("Assets/EdS/Modeles/Resources/Cascade/sous/cascade_glace.fbx"));
        Assert.Null(IceFallLooks.NameOf(null));
    }

    [Fact]
    public void Modele_de_Tripo_range_comme_les_autres_et_mesure()
    {
        Assert.EndsWith("Resources/" + IceFallLooks.Folder.TrimEnd('/'), IceFallLooks.AssetFolder);
        string folder = Root(new[] { "unity" }.Concat(IceFallLooks.AssetFolder.Split('/')).ToArray());
        string model = IceFallLooks.Model;
        long fbx = new FileInfo(Path.Combine(folder, model + ".fbx")).Length;
        byte[] jpg = File.ReadAllBytes(Path.Combine(folder, model + "_couleur.jpg"));
        byte[] png = File.ReadAllBytes(Path.Combine(folder, model + "_normale.png"));
        Assert.True(fbx > 10_000);
        Assert.True(jpg.Length > 10_000 && jpg[0] == 0xFF && jpg[1] == 0xD8);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png.Take(4));
        Assert.Equal(1024, (png[16] << 24) | (png[17] << 16) | (png[18] << 8) | png[19]);
        Assert.Equal(1024, (png[20] << 24) | (png[21] << 16) | (png[22] << 8) | png[23]);
        Assert.True(fbx + jpg.Length + png.Length < 3_000_000, "taille raisonnable");
        // Rien d'autre dans le dossier (les .meta sont faits par Unity).
        Assert.Equal(new[] { model + ".fbx", model + "_couleur.jpg", model + "_normale.png" },
            Directory.GetFiles(folder).Select(Path.GetFileName).Where(f => !f!.EndsWith(".meta", StringComparison.Ordinal)).OrderBy(f => f, StringComparer.Ordinal));
        // Fiche, mesures et dépense de l'atelier : la taille de la règle est la mesure du modèle fini.
        using JsonDocument sheets = JsonDocument.Parse(File.ReadAllText(Root("scripts", "atelier", "cascade", "modeles.json")));
        using JsonDocument measures = JsonDocument.Parse(File.ReadAllText(Root("scripts", "atelier", "cascade", "mesures.json")));
        using JsonDocument spent = JsonDocument.Parse(File.ReadAllText(Root("scripts", "atelier", "cascade", "depenses.json")));
        JsonElement sheet = sheets.RootElement.GetProperty("modeles").EnumerateArray().Single();
        Assert.Equal(model, sheet.GetProperty("nom").GetString());
        Assert.True(sheet.GetProperty("description").GetString()!.Length + 1 + sheets.RootElement.GetProperty("style").GetString()!.Length <= 1024);
        double[] size = measures.RootElement.GetProperty(model).GetProperty("taille").EnumerateArray().Select(v => v.GetDouble()).ToArray();
        Assert.Equal(new[] { IceFallLooks.ModelSize.Long, IceFallLooks.ModelSize.Short, IceFallLooks.ModelSize.Height }, size);
        Assert.True(measures.RootElement.GetProperty(model).GetProperty("triangles").GetInt32() <= 12_000);
        var tasks = spent.RootElement.GetProperty("taches").EnumerateArray().ToList();
        Assert.InRange(tasks.Count, 1, 2);   // une ou deux tentatives au plus (décision du 18 décembre 2026)
        Assert.Equal(spent.RootElement.GetProperty("total").GetInt32(), tasks.Sum(t => t.GetProperty("credits").GetInt32()));
        // Aucun secret dans les scripts de l'atelier : la clé est lue dans un fichier hors du dépôt.
        foreach (string file in Directory.GetFiles(Root("scripts", "atelier", "cascade")))
            Assert.DoesNotContain("tsk_", File.ReadAllText(file));
    }

    [Fact]
    public void Branche_dans_unity()
    {
        string Unity(string file) => File.ReadAllText(Root("unity", "Assets", "EdS", "Game", file));
        string weather = Unity("StyleWeather.cs"), audio = Unity("StyleAudio.cs"), flow = Unity("WaterfallFlow.cs"), cave = Unity("SpaceView.Cave.cs");
        string editor = File.ReadAllText(Root("unity", "Assets", "EdS", "Editor", "EdsStyle.cs"));
        // La neige : part de la saison montrée, partage avec la pluie, quantités de la machine, flocons qui dérivent, rien à l'abri.
        Assert.Contains("SnowfallLooks.SnowShare(SeasonView.Shown,", weather);
        Assert.Contains("SnowfallLooks.Split(fall, share)", weather);
        Assert.Contains("SnowfallLooks.Profile(DeviceQuality.Tier)", weather);
        Assert.Contains("float snowShown = outside ? (float)snowPart : 0f;", weather);
        Assert.Contains("noise.enabled = true;", weather);
        Assert.Contains("SnowfallLooks.Column(above, _snow.MinSpeed * _snowSpeed)", weather);
        Assert.Contains("layer.Key == StyleAmbience.Rain ? 1f - StyleWeather.SnowShare : 1f", audio);
        Assert.Contains("SnowShare = outside ? share : 0f;", weather);
        Assert.Contains("float heard = (float)SnowfallLooks.HeardRain(fall, share, !outside);", weather);
        Assert.Contains("StyleRules.AmbienceVolume(StyleAmbience.Rain, double.NaN, false, false, indoors, 0, heard)", weather);
        // Revue Codex de la PR #389 : la cascade sculptée garde la transformation d'import du FBX sous « pose » (comme ValleyPose),
        // mesurée sur ses bornes visibles, sans être effacée ensuite.
        string sculpture = flow.Substring(flow.IndexOf("private static GameObject Sculpture(", StringComparison.Ordinal));
        sculpture = sculpture.Substring(0, sculpture.IndexOf("internal static GameObject Pose(", StringComparison.Ordinal));
        Assert.Contains("Instantiate(model, fit.transform, false);", sculpture);
        Assert.Contains("StyleLook.VisibleBounds(root, out b)", sculpture);
        Assert.Contains("fit.transform.localScale = scale;", sculpture);
        Assert.DoesNotContain("localRotation = Quaternion.identity", sculpture);
        Assert.DoesNotContain("localScale = Vector3.one", sculpture);
        Assert.True(sculpture.IndexOf("StyleLook.VisibleBounds(root, out b)", StringComparison.Ordinal)
            < sculpture.IndexOf("root.transform.SetParent(parent, false);", StringComparison.Ordinal), "mesuré avant d'être posé (racine à l'origine)");   // à l'abri, le son de la pluie sur le toit ne baisse pas
        Assert.Contains("SnowShare = 0f;", weather.Substring(weather.IndexOf("public void Destroy()", StringComparison.Ordinal)));
        // La cascade de glace sculptée : à la place des formes simples une fois la chute prise, repli sinon ; oubliée à chaque zone.
        Assert.Contains("IceFallLooks.Shown(step, SculptureModel() != null)", flow);
        Assert.Contains("SpaceView.Dressed(Resources.Load<GameObject>(IceFallLooks.Folder + IceFallLooks.Model))", flow);
        Assert.Contains("IceFallLooks.Pose(fall, IceFallLooks.ModelSize)", flow);
        Assert.Contains("FrozenFallLooks.Mesh(Fall, Segments, Columns, step, Mound)", flow);
        Assert.Contains("WaterfallFlow.ForgetSculpture();", cave);
        Assert.Contains("IceFallPiece(notes);", editor);
        // Le rideau de la grotte garde les formes simples.
        Assert.Contains("FrozenFallLooks.Mesh(frozen,", cave);
    }
}
