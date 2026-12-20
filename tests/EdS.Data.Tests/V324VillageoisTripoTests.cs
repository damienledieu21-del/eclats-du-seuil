using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using EdS.Runtime;

namespace EdS.Data.Tests;

/// <summary>
/// V3.24 (décision de Damien du 19 décembre 2026, 20 h 33) : le kit Tripo des villageois, 560 crédits au plus. Dix modèles d'habitants
/// (V01 à V10) avec un squelette humanoïde aux noms de Mixamo, finis dans Blender et rangés dans <c>Resources/Villageois</c> ; le jeu les
/// anime avec les animations Humanoid des corps humains. Affichage seulement : aucune règle, aucune journée d'habitant ne change.
/// Hors Unity : fiches, mesures, fichiers livrés, os de Mixamo dans chaque FBX, branchement et repli, dépenses sous le plafond.
/// </summary>
[Trait("Category", "World")]
public sealed class V324VillageoisTripoTests
{
    private static string Repo(params string[] path) => Path.Combine(new[] { Lot93UnityPackageTests.Root }.Concat(path).ToArray());

    private static readonly JsonNode Sheets = JsonNode.Parse(File.ReadAllText(Repo("scripts", "atelier", "villageois", "modeles.json")))!;

    private static readonly JsonNode Measures = JsonNode.Parse(File.ReadAllText(Repo("scripts", "atelier", "villageois", "mesures.json")))!;

    private static readonly JsonNode Spent = JsonNode.Parse(File.ReadAllText(Repo("scripts", "atelier", "villageois", "depenses.json")))!;

    /// <summary>Les os de Mixamo dont Unity a besoin pour un avatar Humanoid (les doigts sont facultatifs : Tripo n'en pose pas).</summary>
    private static readonly string[] MixamoBones =
        new[] { "Hips", "Spine", "Spine1", "Spine2", "Neck", "Head" }
            .Concat(new[] { "Left", "Right" }.SelectMany(s => new[] { "Shoulder", "Arm", "ForeArm", "Hand", "UpLeg", "Leg", "Foot", "ToeBase" }.Select(b => s + b)))
            .Select(b => "mixamorig:" + b).ToArray();

    [Fact]
    public void Les_dix_modeles_sont_ceux_que_les_habitants_demandent()
    {
        Assert.Equal(10, VillagerKit.All.Count);
        Assert.Equal(Enumerable.Range(1, 10).Select(i => "V" + i.ToString("00")), VillagerKit.All.Select(m => m.Code));
        Assert.Equal(new[] { "habitantpaysan", "habitantpaysanne", "habitantvieilhomme", "habitantvieillefemme", "habitantgarcon", "habitantfillette",
            "habitantboulanger", "habitantforgeron", "habitantmarchande", "habitantfermier" }, VillagerKit.All.Select(m => m.Id));
        // Tout modèle que VillageLife.ModelOf peut rendre est dans le kit, et chaque modèle du kit sert à quelqu'un.
        var asked = new HashSet<string>();
        foreach (VillagerTrade trade in Enum.GetValues<VillagerTrade>())
            for (int i = 0; i < 200; i++)
                asked.Add(VillageLife.ModelOf(trade, "maison" + i + "/" + trade));
        Assert.All(asked, id => Assert.NotNull(VillagerKit.Of(id)));
        Assert.Equal(VillagerKit.All.Select(m => m.Id).OrderBy(x => x, StringComparer.Ordinal), asked.OrderBy(x => x, StringComparer.Ordinal));
        Assert.Null(VillagerKit.Of("paysan"));
        Assert.Null(VillagerKit.Of(""));
        Assert.Null(VillagerKit.Of(null!));
        // Le nom du catalogue ne garde que le premier mot (StyleRules.CharacterOf) : un seul mot de lettres.
        Assert.All(VillagerKit.All, m => Assert.Equal(m.Id, StyleRules.CharacterOf(m.Id)));
        Assert.Equal("Villageois/villageois_vieil_homme", VillagerKit.ResourceOf(VillagerKit.Of("habitantvieilhomme")!));
        Assert.Equal(VillagerKit.AssetFolder, "Assets/EdS/Modeles/Resources/" + VillagerKit.Folder.TrimEnd('/'));
    }

    [Fact]
    public void Les_fiches_de_l_atelier_et_le_jeu_disent_les_memes_tailles()
    {
        JsonArray sheets = Sheets["modeles"]!.AsArray();
        Assert.Equal(VillagerKit.All.Count, sheets.Count);
        foreach (VillagerModel m in VillagerKit.All)
        {
            JsonNode s = sheets.Single(x => (string)x!["code"]! == m.Code)!;
            Assert.Equal(m.Name, (string)s["nom"]!);
            Assert.Equal(m.Id, (string)s["id"]!);
            Assert.Equal(m.Height, (double)s["hauteur"]!);
            Assert.Equal(m.Female, (bool)s["femme"]!);
            Assert.Equal(m.Child, (bool)s["enfant"]!);
            // Description, pose et style tiennent dans les 1 024 caractères de Tripo ; mains vides, robes coupées au genou.
            string prompt = string.Join(" ", (string)s["description"]!, (string)Sheets["pose"]!, (string)Sheets["style"]!);
            Assert.InRange(prompt.Length, 200, 1024);
            Assert.Contains("empty", (string)s["description"]!);
        }
        Assert.Equal("biped", (string)Sheets["squelette"]!["rig_type"]!);
        Assert.Equal("mixamo", (string)Sheets["squelette"]!["spec"]!);
        // Tailles plausibles : enfants de 1,2 à 1,35 m, adultes de 1,55 à 1,9 m.
        Assert.All(VillagerKit.All, m => Assert.InRange(m.Height, m.Child ? 1.2 : 1.55, m.Child ? 1.35 : 1.9));
    }

    [Fact]
    public void Un_enfant_ou_un_ancien_n_est_pas_rapetisse_deux_fois()
    {
        VillagerModel boy = VillagerKit.Of("habitantgarcon")!, old = VillagerKit.Of("habitantvieillefemme")!, man = VillagerKit.Of("habitantforgeron")!;
        // L'habitant applique ensuite son échelle (enfant 0,72, ancien 0,96) : la taille finale est celle de la fiche.
        Assert.Equal(boy.Height, VillagerKit.FitHeight(boy, 0.72) * 0.72, 6);
        Assert.Equal(old.Height, VillagerKit.FitHeight(old, 0.96) * 0.96, 6);
        Assert.Equal(man.Height, VillagerKit.FitHeight(man, 1.0), 6);
        Assert.Equal(man.Height, VillagerKit.FitHeight(man, 0.0), 6);   // échelle absurde : la taille de la fiche
    }

    [Fact]
    public void Chaque_modele_est_livre_mesure_et_porte_les_os_de_Mixamo()
    {
        string folder = Repo("unity", VillagerKit.AssetFolder);
        foreach (VillagerModel m in VillagerKit.All)
        {
            string fbx = Path.Combine(folder, m.File + ".fbx");
            Assert.InRange(new FileInfo(fbx).Length, 200_000, 4_000_000);
            Assert.InRange(new FileInfo(Path.Combine(folder, m.File + "_couleur.jpg")).Length, 20_000, 600_000);
            Assert.InRange(new FileInfo(Path.Combine(folder, m.File + "_normale.png")).Length, 10_000, 2_500_000);
            // Les noms des os sont écrits en clair dans le FBX binaire de Blender : Unity les reconnaît pour l'avatar Humanoid.
            string text = Encoding.Latin1.GetString(File.ReadAllBytes(fbx));
            Assert.All(MixamoBones, b => Assert.Contains(b + "\0", text, StringComparison.Ordinal));
            JsonNode me = Measures[m.Name]!;
            Assert.Equal(m.Code, (string)me["code"]!);
            Assert.Equal(m.File, (string)me["fichier"]!);
            Assert.Equal(m.Height, (double)me["taille"]![2]!, 2);
            // Pose en T : envergure d'environ la taille, profondeur d'un corps.
            Assert.InRange((double)me["taille"]![0]!, 0.85 * m.Height, 1.35 * m.Height);
            Assert.InRange((double)me["taille"]![1]!, 0.15, 0.6);
            Assert.InRange((int)me["triangles"]!, 5_000, 12_000);
            Assert.Equal(23, (int)me["os"]!);
            Assert.True((bool)me["relief"]!);
            // Bras à l'horizontale et droit sur le côté au repos (pose en T exacte, refaite dans Blender).
            Assert.All(me["bras_repos"]!.AsArray(), a => Assert.InRange((double)a!, 0.0, 1.0));
            // Genoux tendus au repos (le fermier reçu les avait pliés de 34°) : l'avatar ne les garde pas pliés dans les animations.
            Assert.InRange((double)me["genoux_repos"]!, 0.0, 1.0);
            // Pieds au sol, centre de l'emprise à l'aplomb de l'origine.
            Assert.InRange((double)me["bornes"]![0]![2]!, -0.005, 0.005);
            Assert.InRange((double)me["bornes"]![0]![0]! + (double)me["bornes"]![1]![0]!, -0.02, 0.02);
            Assert.True(File.Exists(Repo("docs", "cartes", "villageois_" + m.Name + ".jpg")), m.Name);
        }
        Assert.True(File.Exists(Repo("docs", "cartes", "villageois_kit.jpg")));
        // Rien d'autre dans le dossier : trois fichiers par modèle (les .meta de Unity, hors du dépôt, ne comptent pas).
        Assert.Equal(3 * VillagerKit.All.Count, Directory.GetFiles(folder).Count(f => !f.EndsWith(".meta", StringComparison.Ordinal)));
    }

    /// <summary>
    /// Test de source : Unity n'est pas disponible hors de l'éditeur (les scripts de <c>unity/Assets</c> ne sont que compilés contre les
    /// bouchons de <c>EdS.Unity.CompileCheck</c>) ; le branchement, le repli et la préparation sont donc vérifiés sur le texte des scripts.
    /// </summary>
    [Fact]
    public void Les_habitants_prennent_le_modele_du_kit_et_gardent_leur_repli()
    {
        string residents = File.ReadAllText(Repo("unity", "Assets", "EdS", "Game", "SpaceView.Residents.cs"));
        string dress = residents.Substring(residents.IndexOf("private ResidentBody DressResident(Resident r)", StringComparison.Ordinal));
        int kit = dress.IndexOf("StyleLook.DressVillager(body, kit, (float)VillagerKit.FitHeight(kit, r.Scale), r.Id, VillagerKit.OutfitOf(r))", StringComparison.Ordinal);
        int fallback = dress.IndexOf("StyleLook.Dress(body, StyleSlot.Character, character, 1.8f, r.Id)", StringComparison.Ordinal);
        Assert.True(kit > 0 && fallback > kit, "le kit d'abord, le personnage du métier en repli");
        Assert.Contains("if (look == null) look = StyleLook.Dress(", dress, StringComparison.Ordinal);
        // Le modèle du kit : écarté sans matières (SpaceView.Dressed) ou sans avatar Humanoid ; animé par les animations des corps humains.
        string kitLook = File.ReadAllText(Repo("unity", "Assets", "EdS", "Game", "VillagerKitLook.cs"));
        Assert.Contains("SpaceView.Dressed(Resources.Load<GameObject>(VillagerKit.ResourceOf(kit)))", kitLook, StringComparison.Ordinal);
        Assert.Contains("animator.avatar.isHuman", kitLook, StringComparison.Ordinal);
        string style = File.ReadAllText(Repo("unity", "Assets", "EdS", "Game", "StyleLook.cs"));
        string villager = style.Substring(style.IndexOf("public static StyleBody DressVillager(", StringComparison.Ordinal));
        villager = villager.Substring(0, villager.IndexOf("\n        }\n", StringComparison.Ordinal));
        Assert.Contains("HumanMotion.Create(model.GetComponentInChildren<Animator>(), catalog.Humans.Clips)", villager, StringComparison.Ordinal);
        // Revue Codex de la PR #406 : la tenue de métier reçue (pas toujours celle du paysan) choisit les gestes de travail (StyleBody).
        Assert.Contains("new StyleBody(look.transform, player, height, outfit)", villager, StringComparison.Ordinal);
        Assert.DoesNotContain("HumanOutfit.Peasant", villager, StringComparison.Ordinal);
        Assert.Contains("Object.Destroy(look);", villager, StringComparison.Ordinal);
        // Échelle avant rotation : le modèle est mis à sa taille (Fit), puis seulement tourné (aucun demi-tour : il regarde vers +Z).
        Assert.True(villager.IndexOf("Fit(prefab, height", StringComparison.Ordinal) < villager.IndexOf("localRotation", StringComparison.Ordinal));
        Assert.Contains("look.transform.localRotation = Quaternion.Euler(0f, (float)VillagerKit.Yaw, 0f);", villager, StringComparison.Ordinal);
        Assert.Equal(0.0, VillagerKit.Yaw);
        // Préparation de l'éditeur : import Humanoid sans animation, puis matière ; famille préparée avant la construction.
        string editor = File.ReadAllText(Repo("unity", "Assets", "EdS", "Editor", "EdsStyle.cs"));
        string pieces = editor.Substring(editor.IndexOf("private static void VillagerPieces(List<string> notes)", StringComparison.Ordinal));
        pieces = pieces.Substring(0, pieces.IndexOf("\n        }\n", StringComparison.Ordinal));
        Assert.Contains("ModelImporterAnimationType.Human", pieces, StringComparison.Ordinal);
        Assert.Contains("ModelImporterAvatarSetup.CreateFromThisModel", pieces, StringComparison.Ordinal);
        Assert.Contains("importer.importAnimation = false;", pieces, StringComparison.Ordinal);
        Assert.Contains("OwnMaterial(path, notes);", pieces, StringComparison.Ordinal);
        // Revue Codex de la PR #406 : avant la construction, la famille n'est prête qu'avec ses matières, un avatar Humanoid valide et une
        // texture (la couleur grise de l'import brut passe SpaceView.Wears) : sinon VillagerPieces repasse ; la vérification le signale aussi.
        string construction = File.ReadAllText(Repo("unity", "Assets", "EdS", "Editor", "EdsStyle.Construction.cs"));
        Assert.Contains("new BuildKit(\"Villageois\", VillagerKit.AssetFolder, VillagerPieces, VillagerReady)", construction, StringComparison.Ordinal);
        string ready = construction.Substring(construction.IndexOf("private static bool VillagerReady(string path)", StringComparison.Ordinal));
        ready = ready.Substring(0, ready.IndexOf("\n        }\n", StringComparison.Ordinal));
        Assert.Contains("a.isValid && a.isHuman", ready, StringComparison.Ordinal);
        Assert.Contains("m.GetTexture(t) != null", ready, StringComparison.Ordinal);
        Assert.Contains("return human && textured;", ready, StringComparison.Ordinal);
        string undressed = construction.Substring(construction.IndexOf("private static List<string> Undressed(BuildKit kit)", StringComparison.Ordinal));
        undressed = undressed.Substring(0, undressed.IndexOf("\n        }\n", StringComparison.Ordinal));
        Assert.Contains("!SpaceView.Wears(model) || ready != null && !ready(p)", undressed, StringComparison.Ordinal);
        // La préparation avant construction et la vérification passent toutes deux par ce contrôle.
        Assert.Equal(3, Regex.Matches(construction, "Undressed\\(kit\\)").Count);
        Assert.DoesNotContain("Undressed(kit.Folder)", construction, StringComparison.Ordinal);
    }

    /// <summary>Les habitants des Vallons (région de la partie neuve, partagée avec <see cref="V258VillageoisTests"/>).</summary>
    private static IReadOnlyList<Resident> Residents() => V258VillageoisTests.SharedWorld.Residents;

    [Fact]
    public void Chaque_habitant_du_kit_garde_les_gestes_de_son_metier()
    {
        // Revue Codex de la PR #406 : la tenue (et donc les gestes de travail) est celle que le corps humain de repli recevait.
        var trades = new Dictionary<VillagerTrade, HumanOutfit>
        {
            [VillagerTrade.Smith] = HumanOutfit.Smith, [VillagerTrade.Baker] = HumanOutfit.Merchant, [VillagerTrade.Merchant] = HumanOutfit.Merchant,
            [VillagerTrade.Farmer] = HumanOutfit.Peasant, [VillagerTrade.Laborer] = HumanOutfit.Peasant, [VillagerTrade.Washer] = HumanOutfit.Peasant,
            [VillagerTrade.Child] = HumanOutfit.Peasant,
        };
        string[] clips = { "Idle", "Walk", "Work_Chop", "Gather_Kneel", "Gather_Table", "Gather_Harvest", "Gather_Plant", "Gather_Water" };
        int seen = 0;
        foreach (Resident r in Residents())
        {
            HumanOutfit outfit = VillagerKit.OutfitOf(r);
            // Toujours la tenue du corps humain de repli (même identifiant, même personnage).
            Assert.Equal(HumanLooks.For(r.Id, r.Character).Outfit, outfit);
            if (trades.TryGetValue(r.Trade, out HumanOutfit want))
            {
                Assert.Equal(want, outfit);
                seen++;
            }
            if (r.Trade == VillagerTrade.Smith)
                Assert.Contains(HumanLooks.WorkClip(clips, outfit, 0), new[] { "Work_Chop", "Gather_Kneel" });
            if (r.Trade == VillagerTrade.Baker || r.Trade == VillagerTrade.Merchant)
                Assert.Equal("Gather_Table", HumanLooks.WorkClip(clips, outfit, 0));
        }
        Assert.True(seen > 0);
        Assert.Contains(Residents(), r => r.Trade == VillagerTrade.Smith);
        Assert.Contains(Residents(), r => r.Trade == VillagerTrade.Baker);
    }

    [Fact]
    public void La_depense_reste_sous_le_plafond_de_Damien()
    {
        Assert.Equal(560, (int)Spent["plafond"]!);
        JsonArray tasks = Spent["taches"]!.AsArray();
        int total = tasks.Sum(t => (int?)t!["credits"] ?? 0);
        Assert.Equal(total, (int)Spent["total"]!);
        Assert.InRange(total, 1, 560);
        // Une tâche de modèle et une de squelette réussies par fiche ; chaque squelette aux noms de Mixamo.
        foreach (VillagerModel m in VillagerKit.All)
        {
            Assert.Contains(tasks, t => (string)t!["code"]! == m.Code && (string)t["etape"]! == "modele" && (string)t["etat"]! == "success");
            Assert.Contains(tasks, t => (string)t!["code"]! == m.Code && (string)t["etape"]! == "rig" && (string)t["etat"]! == "success"
                && (string)t["squelette"]!["spec"]! == "mixamo");
        }
        Assert.All(tasks, t => Assert.Matches("^[0-9a-f-]{36}$", (string)t!["tache"]!));
    }
}
