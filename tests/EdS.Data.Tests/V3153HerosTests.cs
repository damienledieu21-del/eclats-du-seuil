using System.Text.Json.Nodes;
using EdS.Runtime;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.15.3 (décision de Damien du 10 décembre 2026 : « modèles Tripo… du héros (cape, armes) » ; reprise du 11 décembre : cape refaite,
/// épée, écu, pavois) : le kit du héros. Huit modèles de l'atelier dans <c>Resources/Heros</c>, leurs versions légères, leurs textures ; règles pures de
/// <see cref="HeroKit"/> (quel modèle pour quel objet, quelle version pour quelle machine, cape au col et qui se lève, rondache à
/// l'avant-bras) ; branchement dans Unity avec repli sur l'habit d'avant. Affichage seulement : aucune donnée de jeu ne change. Sans Unity.
/// </summary>
[Trait("Category", "Runtime")]
public sealed class V3153HerosTests
{
    private static string Root => Lot93UnityPackageTests.Root;

    private static string Kit => Path.Combine(Root, "unity", "Assets", "EdS", "Modeles", "Resources", "Heros");

    private static string Atelier => Path.Combine(Root, "scripts", "atelier", "heros");

    private static string Unity(params string[] path) => File.ReadAllText(Path.Combine(new[] { Root, "unity" }.Concat(path).ToArray())).Replace("\r\n", "\n");

    private static JsonNode Json(string file) => JsonNode.Parse(File.ReadAllText(Path.Combine(Atelier, file)))!;

    private static JsonNode Sheet(string model) => Json("modeles.json")["modeles"]!.AsArray().Single(s => s!["nom"]!.GetValue<string>() == model)!;

    /// <summary>Largeur et hauteur d'un PNG (en-tête IHDR).</summary>
    private static (int W, int H) PngSize(string path)
    {
        byte[] b = File.ReadAllBytes(path);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, b.Take(4).ToArray());
        int Be(int at) => (b[at] << 24) | (b[at + 1] << 16) | (b[at + 2] << 8) | b[at + 3];
        return (Be(16), Be(20));
    }

    /// <summary>Largeur et hauteur d'un JPEG (premier segment SOF).</summary>
    private static (int W, int H) JpegSize(string path)
    {
        byte[] b = File.ReadAllBytes(path);
        Assert.True(b[0] == 0xFF && b[1] == 0xD8, path);
        int i = 2;
        while (i + 9 < b.Length)
        {
            Assert.Equal(0xFF, b[i]);
            int marker = b[i + 1], length = (b[i + 2] << 8) | b[i + 3];
            if (marker >= 0xC0 && marker <= 0xCF && marker != 0xC4 && marker != 0xC8 && marker != 0xCC)
                return ((b[i + 7] << 8) | b[i + 8], (b[i + 5] << 8) | b[i + 6]);
            i += 2 + length;
        }
        throw new InvalidDataException(path);
    }

    [Fact]
    public void Les_huit_modeles_du_kit_sont_livres_avec_leur_version_legere_et_leurs_textures()
    {
        Assert.Equal(new[] { "cape_heros", "masse_heros", "hache_heros", "marteau_heros", "rondache_heros", "epee_heros", "ecu_heros", "pavois_heros" }, HeroKit.Models);
        foreach (string model in HeroKit.Models)
        {
            foreach (string fbx in new[] { model + ".fbx", model + HeroKit.LightSuffix + ".fbx" })
            {
                byte[] head = File.ReadAllBytes(Path.Combine(Kit, fbx)).Take(18).ToArray();
                Assert.Equal("Kaydara FBX Binary", System.Text.Encoding.ASCII.GetString(head));
            }
            long full = new FileInfo(Path.Combine(Kit, model + ".fbx")).Length, light = new FileInfo(Path.Combine(Kit, model + HeroKit.LightSuffix + ".fbx")).Length;
            Assert.True(full > 100_000 && light > 40_000 && light < full * 0.75, model);   // soudée, la pleine pèse moins : le compte exact des triangles est dans les mesures
            Assert.Equal((1024, 1024), JpegSize(Path.Combine(Kit, model + "_couleur.jpg")));
            Assert.Equal((1024, 1024), PngSize(Path.Combine(Kit, model + "_normale.png")));
            string metal = Path.Combine(Kit, model + "_metal.png");
            Assert.Equal(HeroKit.HasMetal(model), File.Exists(metal));
            if (HeroKit.HasMetal(model)) Assert.Equal((512, 512), PngSize(metal));
        }
        // Rien d'autre dans le dossier (ni brut de Tripo, ni .glb, ni clé).
        var expected = HeroKit.Models.SelectMany(m => new[] { m + ".fbx", m + "_leger.fbx", m + "_couleur.jpg", m + "_normale.png" }
            .Concat(HeroKit.HasMetal(m) ? new[] { m + "_metal.png" } : new string[0])).OrderBy(n => n, StringComparer.Ordinal);
        Assert.Equal(expected, Directory.GetFiles(Kit).Select(Path.GetFileName).Where(n => !n!.EndsWith(".meta", StringComparison.Ordinal)).OrderBy(n => n, StringComparer.Ordinal));
        Assert.True(Directory.GetFiles(Kit).Sum(f => new FileInfo(f).Length) < 14_000_000);
        Assert.False(HeroKit.HasMetal(HeroKit.CloakModel));
        Assert.False(HeroKit.HasMetal("inconnu"));
    }

    [Fact]
    public void Les_mesures_de_l_atelier_sont_celles_des_regles()
    {
        JsonNode measures = Json("mesures.json");
        foreach (string model in HeroKit.Models)
        {
            JsonNode m = measures[model]!;
            double[] size = m["taille"]!.AsArray().Select(v => v!.GetValue<double>()).ToArray();
            Assert.Equal((size[0], size[1], size[2]), HeroKit.SizeOf(model));
            Assert.Equal(HeroKit.SizeOf(model), HeroKit.SizeOf(model + HeroKit.LightSuffix));
            Assert.Equal((m["triangles"]!.GetValue<int>(), m["triangles_leger"]!.GetValue<int>()), HeroKit.TrianglesOf(model));
            Assert.InRange(HeroKit.TrianglesOf(model).Full, 2000, 5000);
            Assert.InRange(HeroKit.TrianglesOf(model).Light, 800, 2000);
            // Tripo ne respecte pas les proportions : seule la hauteur (le diamètre de la rondache) est celle de la fiche.
            Assert.Equal(Sheet(model)["hauteur"]!.GetValue<double>(), size[2], 2);
            Assert.True(m["couleur"]!.GetValue<bool>() && m["normale"]!.GetValue<bool>());
            Assert.Equal(HeroKit.HasMetal(model), m["metal"]!.GetValue<bool>());
        }
        Assert.Equal((0, 0, 0), HeroKit.SizeOf("inconnu"));
        Assert.Equal((0, 0), HeroKit.TrianglesOf("inconnu"));
    }

    [Fact]
    public void Les_pivots_sont_a_la_prise_au_col_et_au_dos()
    {
        JsonNode measures = Json("mesures.json");
        double[] Low(string m) => measures[m]!["bas"]!.AsArray().Select(v => v!.GetValue<double>()).ToArray();
        double[] High(string m) => measures[m]!["haut"]!.AsArray().Select(v => v!.GetValue<double>()).ToArray();
        foreach (string weapon in new[] { HeroKit.MaceModel, HeroKit.AxeModel, HeroKit.HammerModel, HeroKit.SwordModel })
        {
            // Le pommeau est sous la main, à la part « prise » de la hauteur ; le manche passe par le pivot ; le côté lourd vers l'avant (-Y de Blender).
            Assert.Equal(Sheet(weapon)["prise"]!.GetValue<double>(), HeroKit.GripOf(weapon));
            Assert.Equal(-HeroKit.GripOf(weapon) * HeroKit.SizeOf(weapon).Height, Low(weapon)[2], 2);
            Assert.InRange(HeroKit.GripOf(weapon), 0.08, 0.25);
            Assert.True(Low(weapon)[0] < -0.02 && High(weapon)[0] > 0.02, weapon);
            Assert.True(-Low(weapon)[1] >= High(weapon)[1] - 0.01, weapon);
        }
        Assert.Equal(0, HeroKit.GripOf(HeroKit.CloakModel));
        // L'épée : mince (le plat de la lame de côté), la garde d'avant en arrière, la pointe 90 cm au-dessus de la main.
        Assert.True(HeroKit.SizeOf(HeroKit.SwordModel).Width < 0.08 && HeroKit.SizeOf(HeroKit.SwordModel).Depth > 0.15);
        Assert.Equal(0.9, High(HeroKit.SwordModel)[2], 2);
        // La cape pend sous son col, tout entière derrière l'axe du cou (+Y de Blender : l'arrière), de part et d'autre du dos ; son
        // envers suit le profil de la fiche, que les règles reprennent : 6 cm au col, 28 cm à l'ourlet.
        Assert.Equal(0, High(HeroKit.CloakModel)[2], 2);
        Assert.True(Low(HeroKit.CloakModel)[1] >= HeroKit.CloakGapAt(0) - 0.001);
        Assert.Equal(-Low(HeroKit.CloakModel)[0], High(HeroKit.CloakModel)[0], 1);
        foreach (JsonNode? point in Sheet(HeroKit.CloakModel)["profil"]!.AsArray())
            Assert.Equal(point![1]!.GetValue<double>(), HeroKit.CloakGapAt(point[0]!.GetValue<double>()), 9);
        double gap = 0;
        for (double depth = -0.2; depth < 1.6; depth += 0.02)
        {
            Assert.True(HeroKit.CloakGapAt(depth) >= gap);   // la cape ne revient jamais vers le corps en descendant
            gap = HeroKit.CloakGapAt(depth);
            Assert.InRange(gap, 0.06, 0.28);
        }
        Assert.Equal(0.06, HeroKit.CloakGapAt(double.NaN));
        Assert.True(HeroKit.CloakGapAt(0.2) >= 0.1 && HeroKit.CloakGapAt(1.12) >= 0.25);   // derrière les omoplates, loin des jambes
        // Les boucliers : centrés, la face et l'umbo devant leur dos (le pivot), les sangles derrière.
        foreach (string shield in new[] { HeroKit.RoundShieldModel, HeroKit.HeaterShieldModel, HeroKit.TowerShieldModel })
        {
            Assert.Equal(-Low(shield)[2], High(shield)[2], 2);
            Assert.Equal(-Low(shield)[0], High(shield)[0], 1);
            Assert.True(Low(shield)[1] < -0.02, shield);
            Assert.True(HeroKit.SizeOf(shield).Depth < HeroKit.SizeOf(shield).Width / 2, shield);
        }
        // La rondache : un disque (plus un tambour) ; l'écu et le pavois : plus hauts que larges.
        var round = HeroKit.SizeOf(HeroKit.RoundShieldModel);
        Assert.Equal(round.Width, round.Height, 2);
        Assert.True(round.Depth < round.Width / 4);
        Assert.True(HeroKit.SizeOf(HeroKit.HeaterShieldModel).Height > HeroKit.SizeOf(HeroKit.HeaterShieldModel).Width * 1.2);
        Assert.True(HeroKit.SizeOf(HeroKit.TowerShieldModel).Height > HeroKit.SizeOf(HeroKit.TowerShieldModel).Width * 1.6);
    }

    [Fact]
    public void Les_fiches_tiennent_dans_la_limite_de_Tripo_et_la_depense_dans_le_budget()
    {
        JsonNode sheets = Json("modeles.json");
        string style = sheets["style"]!.GetValue<string>();
        Assert.Equal(HeroKit.Models, sheets["modeles"]!.AsArray().Select(s => s!["nom"]!.GetValue<string>()));
        Assert.All(sheets["modeles"]!.AsArray(), s => Assert.InRange(s!["description"]!.GetValue<string>().Length + 1 + style.Length, 200, 1024));
        JsonNode spent = Json("depenses.json");
        var tasks = spent["taches"]!.AsArray();
        // Neuf tâches : les cinq du 10 décembre 2026 (100 crédits), puis la reprise du 11 (80 crédits) : cape refaite, épée, écu, pavois.
        Assert.Equal(new[] { "cape_heros", "masse_heros", "hache_heros", "marteau_heros", "rondache_heros", "cape_heros", "epee_heros", "ecu_heros", "pavois_heros" },
            tasks.Select(t => t!["nom"]!.GetValue<string>()));
        Assert.Equal(9, tasks.Select(t => t!["tache"]!.GetValue<string>()).Distinct().Count());
        Assert.Equal(100, tasks.Take(5).Sum(t => t!["credits"]!.GetValue<int>()));
        Assert.All(tasks, t => Assert.Equal("success", t!["etat"]!.GetValue<string>()));
        Assert.All(tasks, t => Assert.Equal(36, t!["tache"]!.GetValue<string>().Length));   // l'identifiant de la tâche, noté à sa création
        Assert.Equal(tasks.Sum(t => t!["credits"]!.GetValue<int>()), spent["total"]!.GetValue<int>());
        Assert.InRange(spent["total"]!.GetValue<int>(), 1, 180);
        // Les scripts ne contiennent pas la clé : ils la lisent dans un fichier nommé par une variable.
        string order = File.ReadAllText(Path.Combine(Atelier, "tripo_heros.py"));
        Assert.Contains("TRIPO_KEY_FILE", order, StringComparison.Ordinal);
        Assert.DoesNotContain("tsk_", order, StringComparison.Ordinal);
        Assert.True(order.IndexOf("os.makedirs(out, exist_ok=True)", StringComparison.Ordinal) < order.IndexOf("call(\"/task\"", StringComparison.Ordinal));
        Assert.Contains("BUDGET = 180", order, StringComparison.Ordinal);
        // La finition allège avant de souder (soudé d'abord, la texture glissait d'un îlot d'UV sur l'autre).
        string finish = File.ReadAllText(Path.Combine(Atelier, "finir_heros.py"));
        int decimated = finish.IndexOf("    decimate(obj, RATIO)", StringComparison.Ordinal), welded = finish.IndexOf("    weld(obj)", StringComparison.Ordinal);
        Assert.True(decimated > 0 && decimated < welded);
        // Revue Codex de la PR #354 : chaque version est soudée avant son export (la pleine aussi).
        int exported = finish.IndexOf("    export(obj, os.path.join(out, name + \".fbx\"))", StringComparison.Ordinal);
        int lightWelded = finish.IndexOf("    weld(light)", StringComparison.Ordinal), lightExported = finish.IndexOf("    export(light,", StringComparison.Ordinal);
        Assert.True(welded < exported && exported < lightWelded && lightWelded < lightExported);
    }

    [Theory]
    [InlineData("Assets/EdS/Modeles/Resources/Heros/cape_heros.fbx", "cape_heros")]
    [InlineData("Assets/EdS/Modeles/Resources/Heros/cape_heros_leger.fbx", "cape_heros_leger")]
    [InlineData("Assets\\EdS\\Modeles\\Resources\\Heros\\masse_heros.FBX", "masse_heros")]
    [InlineData("Assets/EdS/Modeles/Resources/Heros/rondache_heros_leger.fbx", "rondache_heros_leger")]
    [InlineData("Assets/EdS/Modeles/Resources/Heros/cape_heros_couleur.jpg", null)]
    [InlineData("Assets/EdS/Modeles/Resources/Heros/sous/cape_heros.fbx", null)]
    [InlineData("Assets/EdS/Modeles/Resources/Lac/cape_heros.fbx", null)]
    [InlineData("Assets/EdS/Modeles/Resources/Heros/epee_heros.fbx", "epee_heros")]
    [InlineData("Assets/EdS/Modeles/Resources/Heros/pavois_heros_leger.fbx", "pavois_heros_leger")]
    [InlineData("Assets/EdS/Modeles/Resources/Heros/lance_heros.fbx", null)]
    [InlineData("Assets/EdS/Modeles/Resources/Heros/cape_heros_leger_leger.fbx", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Un_modele_du_kit_est_reconnu_par_son_chemin(string? path, string? expected)
    {
        Assert.Equal(expected, HeroKit.NameOf(path));
        if (expected != null) Assert.Contains(HeroKit.Base(expected), HeroKit.Models);
    }

    [Fact]
    public void Chaque_arme_et_chaque_bouclier_du_catalogue_a_son_habit()
    {
        Assert.Equal(HeroKit.MaceModel, HeroKit.WeaponModel(WeaponLook.Mace));
        Assert.Equal(HeroKit.AxeModel, HeroKit.WeaponModel(WeaponLook.Axe));
        Assert.Equal(HeroKit.HammerModel, HeroKit.WeaponModel(WeaponLook.Hammer));
        Assert.Equal(HeroKit.SwordModel, HeroKit.WeaponModel(WeaponLook.Sword));
        Assert.Null(HeroKit.WeaponModel(WeaponLook.None));
        Assert.Equal(HeroKit.RoundShieldModel, HeroKit.ShieldModel(ShieldLook.Round));
        Assert.Equal(HeroKit.HeaterShieldModel, HeroKit.ShieldModel(ShieldLook.Heater));
        Assert.Equal(HeroKit.TowerShieldModel, HeroKit.ShieldModel(ShieldLook.Tower));
        Assert.Null(HeroKit.ShieldModel(ShieldLook.None));
        // Le paladin garde son écu (dans son modèle) ; une rondache ou un pavois le remplace.
        Assert.False(HeroKit.ReplacesBodyShield(ShieldLook.Heater));
        Assert.False(HeroKit.ReplacesBodyShield(ShieldLook.None));
        Assert.True(HeroKit.ReplacesBodyShield(ShieldLook.Round));
        Assert.True(HeroKit.ReplacesBodyShield(ShieldLook.Tower));
        foreach (WeaponLook look in Enum.GetValues<WeaponLook>().Where(l => l != WeaponLook.None)) Assert.Contains(HeroKit.WeaponModel(look), HeroKit.Models);
        foreach (ShieldLook look in Enum.GetValues<ShieldLook>().Where(l => l != ShieldLook.None)) Assert.Contains(HeroKit.ShieldModel(look), HeroKit.Models);
        // Le bouclier du kit est demandé : jamais sans bouclier, toujours pour un corps sans bouclier, et pour le paladin seulement s'il
        // faut une autre forme que son écu.
        foreach (ShieldLook look in Enum.GetValues<ShieldLook>())
        {
            Assert.Equal(look != ShieldLook.None, HeroKit.UsesKitShield(look, false));
            Assert.Equal(HeroKit.ReplacesBodyShield(look), HeroKit.UsesKitShield(look, true));
        }
        Assert.False(HeroKit.UsesKitShield(ShieldLook.Heater, true));
        Assert.True(HeroKit.UsesKitShield(ShieldLook.Heater, false));
        Assert.True(HeroKit.UsesKitShield(ShieldLook.Round, true));
        Assert.True(HeroKit.UsesKitShield(ShieldLook.Tower, true));
        // Le catalogue livré : chaque arme et chaque bouclier tombe sur un modèle du kit, et chaque modèle d'arme et de bouclier sert
        // (sans décompte figé : le catalogue peut grandir).
        var worn = new List<(string Slot, string Id)>();
        void Walk(JsonNode? node)
        {
            if (node is JsonObject o)
            {
                if (o["slot"] is JsonValue slot && o["id"] is JsonValue id && slot.TryGetValue(out string? s) && id.TryGetValue(out string? i)) worn.Add((s!, i!));
                foreach (var pair in o) Walk(pair.Value);
            }
            else if (node is JsonArray a) foreach (JsonNode? child in a) Walk(child);
        }
        Walk(JsonNode.Parse(File.ReadAllText(Path.Combine(DataDirectory, "world", "items.json"))));
        string[] weapons = worn.Where(w => w.Slot == "weapon").Select(w => w.Id).ToArray(), shields = worn.Where(w => w.Slot == "shield").Select(w => w.Id).ToArray();
        Assert.NotEmpty(weapons);
        Assert.NotEmpty(shields);
        Assert.Contains(worn, w => w.Slot == "cloak");
        Assert.All(weapons, w => Assert.Contains(HeroKit.WeaponModel(GearLooks.WeaponOf(w)), HeroKit.Models));
        Assert.All(shields, s => Assert.Contains(HeroKit.ShieldModel(GearLooks.ShieldOf(s)), HeroKit.Models));
        var used = weapons.Select(w => HeroKit.WeaponModel(GearLooks.WeaponOf(w))).Concat(shields.Select(s => HeroKit.ShieldModel(GearLooks.ShieldOf(s))))
            .Append(HeroKit.CloakModel).Distinct().OrderBy(m => m, StringComparer.Ordinal);
        Assert.Equal(HeroKit.Models.OrderBy(m => m, StringComparer.Ordinal), used);
        // « Masse (et fléau) » : le fléau prend bien la masse du kit.
        Assert.Equal(WeaponLook.Mace, GearLooks.WeaponOf("item.fleau_du_hameau"));
        Assert.Equal(HeroKit.MaceModel, HeroKit.WeaponModel(GearLooks.WeaponOf("item.fleau_du_hameau")));
    }

    [Fact]
    public void Le_telephone_prend_les_versions_legeres()
    {
        Assert.True(HeroKit.Light(DeviceTier.Phone));
        foreach (string model in HeroKit.Models)
        {
            Assert.Equal("Heros/" + model + "_leger", HeroKit.ResourceFor(model, DeviceTier.Phone));
            Assert.Equal("Heros/" + model + "_leger", HeroKit.ResourceFor(model + "_leger", DeviceTier.Phone));
            foreach (DeviceTier tier in Enum.GetValues<DeviceTier>().Where(t => t != DeviceTier.Phone))
            {
                Assert.False(HeroKit.Light(tier));
                Assert.Equal("Heros/" + model, HeroKit.ResourceFor(model, tier));
                Assert.Equal("Heros/" + model, HeroKit.ResourceFor(model + "_leger", tier));
                Assert.True(HeroKit.CloakSways(tier));
            }
            // Le fichier de chaque ressource existe.
            foreach (DeviceTier tier in Enum.GetValues<DeviceTier>())
                Assert.True(File.Exists(Path.Combine(Kit, "..", HeroKit.ResourceFor(model, tier) + ".fbx")), model);
        }
        Assert.False(HeroKit.CloakSways(DeviceTier.Phone));
        Assert.Throws<ArgumentNullException>(() => HeroKit.ResourceFor(null!, DeviceTier.Phone));
        Assert.Equal(4396, HeroKit.TriangleBudget(DeviceTier.Phone));
        Assert.Equal(10989, HeroKit.TriangleBudget(DeviceTier.Modest));
        Assert.All(Enum.GetValues<DeviceTier>(), t => Assert.InRange(HeroKit.TriangleBudget(t), 3000, 11_000));
    }

    [Fact]
    public void La_cape_se_met_a_l_echelle_du_corps_sans_exces()
    {
        Assert.Equal(1, HeroKit.CloakScale(HeroKit.CollarHeight), 9);
        Assert.Equal(1, HeroKit.CloakScale(0));
        Assert.Equal(1, HeroKit.CloakScale(-2));
        Assert.Equal(1, HeroKit.CloakScale(double.NaN));
        Assert.Equal(1, HeroKit.CloakScale(double.PositiveInfinity));
        Assert.Equal(HeroKit.CloakScaleMin, HeroKit.CloakScale(0.2));
        Assert.Equal(HeroKit.CloakScaleMax, HeroKit.CloakScale(9));
        double previous = 0;
        for (double h = 0.05; h < 4; h += 0.05)
        {
            double k = HeroKit.CloakScale(h);
            Assert.InRange(k, HeroKit.CloakScaleMin, HeroKit.CloakScaleMax);
            Assert.True(k >= previous);
            previous = k;
        }
        // Sur le corps de référence, l'ourlet reste au-dessus du sol et sous le genou.
        double hem = HeroKit.CollarHeight - HeroKit.SizeOf(HeroKit.CloakModel).Height;
        Assert.InRange(hem, 0.2, 0.55);
        Assert.InRange(HeroKit.CloakBack, 0, 0.1);
        Assert.InRange(HeroKit.SizeOf(HeroKit.CloakModel).Width, 0.5, 0.7);   // un peu plus large que les épaules
        Assert.InRange(HeroKit.CollarAboveBack, 0.05, 0.3);
        // Corps simple (capsule de 2 m centrée à 1 m, rayon 0,5 m) : le col en haut du dos, la cape derrière.
        Assert.True(HeroKit.SimpleCollar.Z < 0 && HeroKit.SimpleCollar.Y > 0.3 && HeroKit.SimpleCollar.X == 0);
    }

    [Fact]
    public void La_cape_se_leve_avec_l_allure_et_ne_traverse_jamais_le_dos()
    {
        Assert.Equal(0, HeroKit.CloakLift(0));
        Assert.Equal(0, HeroKit.CloakLift(-3));
        Assert.Equal(0, HeroKit.CloakLift(double.NaN));
        Assert.Equal(HeroKit.CloakLiftMax, HeroKit.CloakLift(1e9));
        Assert.Equal(HeroKit.CloakLiftMax, HeroKit.CloakLift(double.PositiveInfinity));
        Assert.Equal(4 * HeroKit.CloakLiftPerSpeed, HeroKit.CloakLift(4), 9);
        double previous = 0;
        for (double s = 0; s < 12; s += 0.25)
        {
            double lift = HeroKit.CloakLift(s);
            Assert.True(lift >= previous && lift <= HeroKit.CloakLiftMax);
            previous = lift;
        }
        double top = HeroKit.CloakLiftMax + HeroKit.CloakFlutterIdle + HeroKit.CloakFlutterRun;
        Assert.True(top < 30);
        double idleMin = double.MaxValue, idleMax = double.MinValue;
        for (int i = 0; i < 4000; i++)
        {
            double t = i * 0.0173;
            foreach (double lift in new[] { 0.0, 5.0, 12.0, HeroKit.CloakLiftMax, 80.0, -4.0 })
            {
                double tilt = HeroKit.CloakTilt(lift, t);
                double clamped = Math.Clamp(lift, 0, HeroKit.CloakLiftMax);
                Assert.InRange(tilt, clamped - 1e-9, top + 1e-9);   // jamais en avant du repos : la cape ne traverse pas le dos
            }
            double idle = HeroKit.CloakTilt(0, t);
            idleMin = Math.Min(idleMin, idle);
            idleMax = Math.Max(idleMax, idle);
        }
        // À l'arrêt : un frémissement visible mais discret ; reproductible (pas de hasard).
        Assert.InRange(idleMax - idleMin, 0.3, HeroKit.CloakFlutterIdle + 1e-9);
        Assert.Equal(HeroKit.CloakTilt(7, 3.21), HeroKit.CloakTilt(7, 3.21));
        Assert.Equal(HeroKit.CloakTilt(0, 0), HeroKit.CloakTilt(double.NaN, double.NaN));
        Assert.Equal(HeroKit.CloakTilt(3, 0), HeroKit.CloakTilt(3, double.PositiveInfinity));
        // Lissage : entre 0 et 1, croissant ; une image de 16 ms fait un petit pas, une seconde presque tout le chemin.
        Assert.Equal(0, HeroKit.CloakFollow(0));
        Assert.Equal(0, HeroKit.CloakFollow(-1));
        Assert.Equal(0, HeroKit.CloakFollow(double.NaN));
        Assert.InRange(HeroKit.CloakFollow(0.016), 0.03, 0.08);
        Assert.InRange(HeroKit.CloakFollow(1), 0.95, 1);
        Assert.InRange(HeroKit.CloakFollow(1e6), 0.999, 1);
    }

    [Fact]
    public void La_rondache_tient_sur_l_avant_bras()
    {
        Assert.Equal(1, HeroKit.ShieldScale(HeroKit.ForearmLength), 9);
        Assert.Equal(1, HeroKit.ShieldScale(0));
        Assert.Equal(1, HeroKit.ShieldScale(double.NaN));
        Assert.Equal(HeroKit.ShieldScaleMin, HeroKit.ShieldScale(0.01));
        Assert.Equal(HeroKit.ShieldScaleMax, HeroKit.ShieldScale(5));
        Assert.InRange(HeroKit.ShieldAlong, 0.3, 0.8);
        Assert.InRange(HeroKit.ShieldApart, 0.02, 0.1);
        Assert.Equal(HeroKit.ShieldApart, HeroKit.ShieldApartOf(HeroKit.RoundShieldModel));
        Assert.Equal(HeroKit.ShieldApart, HeroKit.ShieldApartOf("inconnu"));
        // Les boucliers galbés un peu plus loin du bras que la rondache, plate ; jamais un bouclier qui flotte.
        Assert.InRange(HeroKit.ShieldApartOf(HeroKit.HeaterShieldModel), HeroKit.ShieldApart, 0.12);
        Assert.InRange(HeroKit.ShieldApartOf(HeroKit.TowerShieldModel + HeroKit.LightSuffix), HeroKit.ShieldApartOf(HeroKit.HeaterShieldModel), 0.12);
        Assert.True(HeroKit.SimpleShield.X < 0);   // au bras gauche
        Assert.True(HeroKit.SimpleGrip.X > 0);     // l'arme à droite
    }

    [Fact]
    public void La_rarete_teinte_la_laine_plus_que_l_acier()
    {
        foreach (string model in HeroKit.Models)
        {
            Assert.Equal(0, HeroKit.RarityTint(model, true));
            Assert.InRange(HeroKit.RarityTint(model, false), 0.2, 0.5);
        }
        Assert.True(HeroKit.RarityTint(HeroKit.CloakModel, false) > HeroKit.RarityTint(HeroKit.MaceModel, false));
        Assert.Equal(HeroKit.RarityTint(HeroKit.AxeModel, false), HeroKit.RarityTint(HeroKit.AxeModel + HeroKit.LightSuffix, false));
        Assert.InRange(HeroKit.MetalSmoothness, 0.5, 0.95);
    }

    [Fact]
    public void Unity_pose_le_kit_d_abord_et_garde_l_habit_d_avant_en_repli()
    {
        string gear = Unity("Assets", "EdS", "Game", "GearLook.cs");
        Assert.Contains("public sealed partial class GearLook", gear, StringComparison.Ordinal);
        // Le kit d'abord, puis le modèle de la 5e vague, puis les formes simples.
        int kitWeapon = gear.IndexOf("if (KitWeapon(look, rarity)) return;", StringComparison.Ordinal), oldWeapon = gear.IndexOf("if (WeaponModel(look, rarity)) return;", StringComparison.Ordinal);
        Assert.True(kitWeapon > 0 && kitWeapon < oldWeapon);
        Assert.Contains("Shape(\"Tête de masse\"", gear, StringComparison.Ordinal);
        int kitCloak = gear.IndexOf("if (KitCloak(rarity)) return;", StringComparison.Ordinal), oldCloak = gear.IndexOf("if (CloakModel(rarity)) return;", StringComparison.Ordinal);
        Assert.True(kitCloak > 0 && kitCloak < oldCloak);
        Assert.Contains("Shape(\"Cape\"", gear, StringComparison.Ordinal);
        // Le bouclier du kit remplace celui du paladin seulement quand il est posé ; la décision est une règle pure (UsesKitShield).
        // Fragments courts, sur une ligne (relecture indépendante de la PR #354 : rien qui dépende des fins de ligne ou de l'indentation).
        // V3.23.18 : la décision passe par HeroKit.ShieldSources (dont UsesKitShield), une seule source posée (V32318BouclierTests).
        Assert.Contains("HeroKit.ShieldSources(look, _styled && _shield.Count > 0)", gear, StringComparison.Ordinal);
        Assert.Contains("if (KitShield(look, rarity)) return source;", gear, StringComparison.Ordinal);
        Assert.Contains("if (ShieldModel(rarity)) return source;", gear, StringComparison.Ordinal);
        Assert.Contains("Shield(look, rarity);", gear, StringComparison.Ordinal);

        string kit = Unity("Assets", "EdS", "Game", "GearLook.Heros.cs");
        Assert.Contains("string key = HeroKit.ResourceFor(model, DeviceQuality.Tier);", kit, StringComparison.Ordinal);
        Assert.Contains("found = SpaceView.Dressed(loaded);", kit, StringComparison.Ordinal);   // un modèle sans matière est écarté : repli
        Assert.Contains("if (KitModels.TryGetValue(key, out found)) return found;", kit, StringComparison.Ordinal);   // cherché une fois, échec compris
        Assert.Contains("KitModels[key] = found;", kit, StringComparison.Ordinal);
        // Vidé à chaque changement de zone avec les caches des dessous (mémoire du PC modeste, garde de V263PcModesteTests).
        Assert.Contains("GearLook.KitModels.Clear();", Unity("Assets", "EdS", "Game", "SpaceView.Cave.cs"), StringComparison.Ordinal);
        Assert.DoesNotContain("_feet = -1f", kit, StringComparison.Ordinal);   // plus de valeur qui sert aussi de « inconnu »
        Assert.Contains("_feetKnown ? (float)HeroKit.CloakScale(", kit, StringComparison.Ordinal);
        Assert.Contains("if (_styled && _back == null) return false;", kit, StringComparison.Ordinal);   // squelette sans os du dos : habit d'avant
        Assert.Equal(3, System.Text.RegularExpressions.Regex.Matches(kit, @"if \(prefab == null\) return false;").Count);
        Assert.Contains("if (HeroKit.CloakSways(DeviceQuality.Tier)) holder.AddComponent<CapeSway>().Begin(_body);", kit, StringComparison.Ordinal);
        Assert.Contains("holder.transform.rotation = _body.rotation;", kit, StringComparison.Ordinal);   // tournée comme le corps, pas comme l'os
        Assert.Contains("holder.transform.SetParent(_back, true);", kit, StringComparison.Ordinal);
        Assert.Contains("holder.transform.SetParent(arm, true);", kit, StringComparison.Ordinal);
        Assert.Contains("_shapes.Add(holder);", kit, StringComparison.Ordinal);   // retirées avec le reste (Clear, changement d'équipement)
        Assert.DoesNotContain("#nullable", kit, StringComparison.Ordinal);
        Assert.DoesNotContain("?.", kit.Replace("?.Show", ""), StringComparison.Ordinal);

        string sway = Unity("Assets", "EdS", "Game", "CapeSway.cs");
        Assert.Contains("HeroKit.CloakLift(speed)", sway, StringComparison.Ordinal);
        Assert.Contains("HeroKit.CloakFollow(dt)", sway, StringComparison.Ordinal);
        Assert.Contains("HeroKit.CloakTilt(_lift, Time.time)", sway, StringComparison.Ordinal);
        Assert.Contains("if (dt <= 0f) return;", sway, StringComparison.Ordinal);   // en pause, la cape ne bouge pas
        Assert.DoesNotContain("new ", sway.Substring(sway.IndexOf("private void LateUpdate", StringComparison.Ordinal)), StringComparison.Ordinal);   // aucune allocation par image

        string style = Unity("Assets", "EdS", "Editor", "EdsStyle.cs"), heros = Unity("Assets", "EdS", "Editor", "EdsStyle.Heros.cs");
        Assert.Contains("HeroPieces(notes);", style, StringComparison.Ordinal);
        Assert.Contains("if (!AssetDatabase.IsValidFolder(HeroKit.AssetFolder)) return;", heros, StringComparison.Ordinal);
        Assert.Contains("OwnMaterial(path, notes, textures == name ? null : textures);", heros, StringComparison.Ordinal);   // la légère prend la matière de la pleine
        Assert.Contains("material.EnableKeyword(\"_METALLICSPECGLOSSMAP\");", heros, StringComparison.Ordinal);
        Assert.Contains("importer.sRGBTexture = false;", heros, StringComparison.Ordinal);
        Assert.Equal("Assets/EdS/Modeles/Resources/Heros", HeroKit.AssetFolder);
        Assert.Equal("Heros/", HeroKit.Folder);
    }
}
