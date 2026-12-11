using System.Text.Json.Nodes;
using EdS.Runtime;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.15.3 (décision de Damien du 10 décembre 2026 : « modèles Tripo… du héros (cape, armes) ») : le kit du héros. Cinq modèles de
/// l'atelier (cape, masse, hache, marteau, rondache) dans <c>Resources/Heros</c>, leurs versions légères, leurs textures ; règles pures de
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
    public void Les_cinq_modeles_du_kit_sont_livres_avec_leur_version_legere_et_leurs_textures()
    {
        Assert.Equal(new[] { "cape_heros", "masse_heros", "hache_heros", "marteau_heros", "rondache_heros" }, HeroKit.Models);
        foreach (string model in HeroKit.Models)
        {
            foreach (string fbx in new[] { model + ".fbx", model + HeroKit.LightSuffix + ".fbx" })
            {
                byte[] head = File.ReadAllBytes(Path.Combine(Kit, fbx)).Take(18).ToArray();
                Assert.Equal("Kaydara FBX Binary", System.Text.Encoding.ASCII.GetString(head));
            }
            long full = new FileInfo(Path.Combine(Kit, model + ".fbx")).Length, light = new FileInfo(Path.Combine(Kit, model + HeroKit.LightSuffix + ".fbx")).Length;
            Assert.True(full > 100_000 && light > 40_000 && light < full * 0.6, model);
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
        Assert.True(Directory.GetFiles(Kit).Sum(f => new FileInfo(f).Length) < 9_000_000);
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
            Assert.InRange(HeroKit.TrianglesOf(model).Full, 2000, 4500);
            Assert.InRange(HeroKit.TrianglesOf(model).Light, 800, 1800);
            // Tripo ne respecte pas les proportions : seule la hauteur (le diamètre de la rondache) est celle de la fiche.
            Assert.Equal(Sheet(model)["hauteur"]!.GetValue<double>(), size[2], 3);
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
        foreach (string weapon in new[] { HeroKit.MaceModel, HeroKit.AxeModel, HeroKit.HammerModel })
        {
            // Le pommeau est sous la main, à la part « prise » de la hauteur ; le manche passe par le pivot ; le côté lourd vers l'avant (-Y de Blender).
            Assert.Equal(Sheet(weapon)["prise"]!.GetValue<double>(), HeroKit.GripOf(weapon));
            Assert.Equal(-HeroKit.GripOf(weapon) * HeroKit.SizeOf(weapon).Height, Low(weapon)[2], 2);
            Assert.InRange(HeroKit.GripOf(weapon), 0.1, 0.25);
            Assert.True(Low(weapon)[0] < -0.02 && High(weapon)[0] > 0.02, weapon);
            Assert.True(-Low(weapon)[1] >= High(weapon)[1] - 0.01, weapon);
        }
        Assert.Equal(0, HeroKit.GripOf(HeroKit.CloakModel));
        // La cape pend sous son col, derrière l'axe du corps (+Y de Blender : l'arrière), de part et d'autre du dos.
        Assert.Equal(0, High(HeroKit.CloakModel)[2], 3);
        Assert.InRange(Low(HeroKit.CloakModel)[1], -0.01, 0.01);
        Assert.Equal(-Low(HeroKit.CloakModel)[0], High(HeroKit.CloakModel)[0], 1);
        // La rondache : un disque (plus un tambour), centré, l'umbo et la face devant son dos.
        var shield = HeroKit.SizeOf(HeroKit.RoundShieldModel);
        Assert.Equal(shield.Width, shield.Height, 2);
        Assert.True(shield.Depth < shield.Width / 4);
        Assert.Equal(-Low(HeroKit.RoundShieldModel)[2], High(HeroKit.RoundShieldModel)[2], 2);
        Assert.True(-Low(HeroKit.RoundShieldModel)[1] > High(HeroKit.RoundShieldModel)[1]);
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
        Assert.Equal(HeroKit.Models, tasks.Select(t => t!["nom"]!.GetValue<string>()));
        Assert.All(tasks, t => Assert.Equal("success", t!["etat"]!.GetValue<string>()));
        Assert.All(tasks, t => Assert.Equal(36, t!["tache"]!.GetValue<string>().Length));   // l'identifiant de la tâche, noté à sa création
        Assert.Equal(tasks.Sum(t => t!["credits"]!.GetValue<int>()), spent["total"]!.GetValue<int>());
        Assert.InRange(spent["total"]!.GetValue<int>(), 1, 100);
        // Les scripts ne contiennent pas la clé : ils la lisent dans un fichier nommé par une variable.
        string order = File.ReadAllText(Path.Combine(Atelier, "tripo_heros.py"));
        Assert.Contains("TRIPO_KEY_FILE", order, StringComparison.Ordinal);
        Assert.DoesNotContain("tsk_", order, StringComparison.Ordinal);
        Assert.True(order.IndexOf("os.makedirs(out, exist_ok=True)", StringComparison.Ordinal) < order.IndexOf("call(\"/task\"", StringComparison.Ordinal));
        Assert.Contains("BUDGET = 100", order, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Assets/EdS/Modeles/Resources/Heros/cape_heros.fbx", "cape_heros")]
    [InlineData("Assets/EdS/Modeles/Resources/Heros/cape_heros_leger.fbx", "cape_heros_leger")]
    [InlineData("Assets\\EdS\\Modeles\\Resources\\Heros\\masse_heros.FBX", "masse_heros")]
    [InlineData("Assets/EdS/Modeles/Resources/Heros/rondache_heros_leger.fbx", "rondache_heros_leger")]
    [InlineData("Assets/EdS/Modeles/Resources/Heros/cape_heros_couleur.jpg", null)]
    [InlineData("Assets/EdS/Modeles/Resources/Heros/sous/cape_heros.fbx", null)]
    [InlineData("Assets/EdS/Modeles/Resources/Lac/cape_heros.fbx", null)]
    [InlineData("Assets/EdS/Modeles/Resources/Heros/epee_heros.fbx", null)]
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
        Assert.Null(HeroKit.WeaponModel(WeaponLook.Sword));   // l'épée du paladin, ou celle de la 5e vague
        Assert.Null(HeroKit.WeaponModel(WeaponLook.None));
        Assert.Equal(HeroKit.RoundShieldModel, HeroKit.ShieldModel(ShieldLook.Round));
        Assert.Null(HeroKit.ShieldModel(ShieldLook.Heater));
        Assert.Null(HeroKit.ShieldModel(ShieldLook.Tower));
        Assert.Null(HeroKit.ShieldModel(ShieldLook.None));
        // Le catalogue livré : ses masses, fléaux, haches et marteaux prennent un modèle du kit ; ses rondaches et sa targe, la rondache.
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
        Assert.True(weapons.Length >= 13 && shields.Length >= 12);
        Assert.Equal(3, weapons.Count(w => HeroKit.WeaponModel(GearLooks.WeaponOf(w)) == HeroKit.MaceModel));
        Assert.Equal(1, weapons.Count(w => HeroKit.WeaponModel(GearLooks.WeaponOf(w)) == HeroKit.AxeModel));
        Assert.Equal(2, weapons.Count(w => HeroKit.WeaponModel(GearLooks.WeaponOf(w)) == HeroKit.HammerModel));
        Assert.Equal(4, shields.Count(s => HeroKit.ShieldModel(GearLooks.ShieldOf(s)) == HeroKit.RoundShieldModel));
        Assert.True(worn.Count(w => w.Slot == "cloak") >= 7);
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
        Assert.Equal(4016, HeroKit.TriangleBudget(DeviceTier.Phone));
        Assert.Equal(10042, HeroKit.TriangleBudget(DeviceTier.Modest));
        Assert.All(Enum.GetValues<DeviceTier>(), t => Assert.InRange(HeroKit.TriangleBudget(t), 3000, 10_500));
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
        // La rondache remplace le bouclier du paladin seulement quand elle est posée.
        Assert.Contains("bool round = gear.Shield != ShieldLook.None && KitShield(gear.Shield, gear.ShieldRarity);", gear, StringComparison.Ordinal);
        Assert.Contains("r.enabled = gear.Shield != ShieldLook.None && !round;", gear, StringComparison.Ordinal);
        Assert.Contains("if (!round && gear.Shield != ShieldLook.None && (!_styled || _shield.Count == 0) && !ShieldModel(gear.ShieldRarity)) Shield(gear.Shield, gear.ShieldRarity);", gear, StringComparison.Ordinal);

        string kit = Unity("Assets", "EdS", "Game", "GearLook.Heros.cs");
        Assert.Contains("string key = HeroKit.ResourceFor(model, DeviceQuality.Tier);", kit, StringComparison.Ordinal);
        Assert.Contains("found = SpaceView.Dressed(loaded);", kit, StringComparison.Ordinal);   // un modèle sans matière est écarté : repli
        Assert.Contains("if (found != null) KitModels[key] = found;", kit, StringComparison.Ordinal);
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
