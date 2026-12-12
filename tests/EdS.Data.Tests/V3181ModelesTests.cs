using System.Text.Json.Nodes;
using EdS.Runtime;

namespace EdS.Data.Tests;

/// <summary>
/// V3.18.1 (décisions de Damien du 12 décembre 2026) : les modèles Tripo des dix-sept autres créatures des donjons et les modèles propres
/// des douze chefs (le veilleur des éclats a le sien depuis la V2.50b). Affichage seulement : aucune règle, aucune donnée de combat.
/// Hors Unity : fichiers livrés, mesures de l'atelier, modèle pris par son nom, chefs qui gardent leurs règles, dépenses sous le plafond.
/// </summary>
[Trait("Category", "World")]
public sealed class V3181ModelesTests
{
    private static string Repo(params string[] path) => Path.Combine(new[] { Lot93UnityPackageTests.Root }.Concat(path).ToArray());

    private static readonly JsonNode Measures = JsonNode.Parse(File.ReadAllText(Repo("scripts", "atelier", "donjons", "mesures.json")))!;

    private static readonly JsonNode Sheets = JsonNode.Parse(File.ReadAllText(Repo("scripts", "atelier", "donjons", "modeles.json")))!;

    /// <summary>Les scénarios des chefs des treize zones des sept donjons.</summary>
    private static readonly string[] ChiefScenarios =
    {
        "grotte_cascade_gardien", "mine_galeries_chef", "mine_filons_chef", "mine_cristaux_gardien", "crypte_abbaye_gardien", "crypte_tombeau_abbe",
        "crypte_chapelle_sacristain", "egouts_collecteur_passeur", "egouts_citerne_bete", "galeries_seuil_ours", "galeries_eclats_veilleur",
        "grottes_noyees_bassins_capitaine", "grottes_noyees_epaves_echo",
    };

    private static IEnumerable<string> ChiefForms(string scenario) =>
        JsonNode.Parse(File.ReadAllText(Repo("scenarios", "zones", scenario + ".json")))!["data"]!["combatants"]!.AsArray()
            .Where(c => (string)c!["type"]! == "assailant").Select(c => (string)c!["id"]!);

    /// <summary>Fichiers, mesures et prises d'un modèle fini : bornes de taille, de triangles et d'os pour le PC.</summary>
    private static void AssertModel(string folder, string name, double height, int maxTriangles)
    {
        long fbx = new FileInfo(Path.Combine(folder, name + ".fbx")).Length;
        Assert.InRange(fbx, 100_000, 8_000_000);
        Assert.InRange(new FileInfo(Path.Combine(folder, name + "_couleur.jpg")).Length, 20_000, 600_000);
        Assert.InRange(new FileInfo(Path.Combine(folder, name + "_normale.png")).Length, 10_000, 2_500_000);
        JsonNode m = Measures[name]!;
        Assert.Equal(height, (double)m["taille"]![2]!);
        // Emprise au sol bornée : au plus 3,2 m de long et 2,4 m de large (bras écartés de la pose de repos compris).
        Assert.InRange((double)m["taille"]![0]!, 0.2, 2.4);
        Assert.InRange((double)m["taille"]![1]!, 0.2, 3.2);
        Assert.InRange((int)m["triangles"]!, 3_000, maxTriangles);
        Assert.InRange((int)m["os"]!, 1, 64);
        Assert.True((bool)m["relief"]!);
        string[] takes = m["prises"]!.AsObject().Select(p => p.Key).ToArray();
        Assert.Equal(new[] { "Idle", "Walk", "Attack", "Death" }, takes);
        foreach ((StyleMotion motion, string take) in new[] { (StyleMotion.Idle, "Idle"), (StyleMotion.Walk, "Walk"), (StyleMotion.Attack, "Attack"), (StyleMotion.Death, "Death") })
            Assert.Equal(take, StyleRules.Clip(takes.Select(t => name + "|" + t), motion)!.Split('|')[1]);
        Assert.True(StyleRules.Loops(name + "|Idle") && StyleRules.Loops(name + "|Walk") && !StyleRules.Loops(name + "|Attack") && !StyleRules.Loops(name + "|Death"));
        Assert.All(m["prises"]!.AsObject(), p => Assert.InRange((double)p.Value!["secondes"]!, 0.4, 8.0));
        Assert.True(File.Exists(Repo("docs", "cartes", "creature_" + name + ".jpg")), name);
    }

    [Fact]
    public void Chaque_espece_a_son_modele_charge_par_son_nom()
    {
        string folder = Repo("unity", DungeonCreatures.AssetFolder);
        // Dix-huit modèles d'espèce (le feu follet reste une boule de lumière faite par le code).
        Assert.Equal(18, DungeonCreatures.MadeModels.Count);
        Assert.Equal(new[] { "feu_follet" }, DungeonCreatures.All.Where(s => !s.Made).Select(s => s.Model));
        foreach (DungeonSpecies s in DungeonCreatures.All.Where(s => s.Made))
        {
            Assert.Equal(s.Model, DungeonCreatures.ModelOf(s.Prefix + "_grotte1_v2"));
            AssertModel(folder, s.Model, s.Height, 20_000);
        }
        Assert.All(Directory.GetFiles(folder, "*.fbx").Select(Path.GetFileNameWithoutExtension), n => Assert.Contains(n, DungeonCreatures.MadeModels));
        Assert.Equal(18, Directory.GetFiles(folder, "*.fbx").Length);
        // Les bêtes sans marche chez Tripo ont leurs prises écrites dans l'atelier ; la chauve-souris et l'éclat vivant volent.
        foreach (string written in new[] { "chauve_souris", "eclat_vivant" })
            Assert.All(Measures[written]!["prises"]!.AsObject(), p => Assert.True((bool)p.Value!["ecrite_ici"]!));
        foreach (string legged in new[] { "salamandre", "crabe_des_roches", "crapaud_buffle", "molosse", "rampant", "traqueur_de_l_envers" })
        {
            Assert.Null(Measures[legged]!["prises"]!["Walk"]!["ecrite_ici"]);   // la marche est celle de Tripo
            Assert.True((bool)Measures[legged]!["prises"]!["Death"]!["ecrite_ici"]!);
        }
    }

    [Fact]
    public void Chaque_chef_de_donjon_a_son_modele_charge_par_son_nom()
    {
        string folder = Repo("unity", DungeonChiefs.AssetFolder);
        Assert.Equal(12, DungeonChiefs.All.Count);
        Assert.Equal(DungeonChiefs.All.Count, DungeonChiefs.All.Select(c => c.Model).Distinct().Count());
        var seen = new HashSet<string>();
        foreach (string scenario in ChiefScenarios)
        {
            string[] forms = ChiefForms(scenario).ToArray();
            Assert.NotEmpty(forms);
            foreach (string id in forms.SelectMany(f => new[] { f, f + "_v2" }))
            {
                if (id.StartsWith(DungeonChiefs.WatcherPrefix, StringComparison.Ordinal))
                {
                    // Le veilleur des éclats garde son modèle de la V2.50b.
                    Assert.Null(DungeonChiefs.Of(id));
                    Assert.Equal(GalleryLooks.WatcherModel, GalleryLooks.CreatureModel(id));
                    continue;
                }
                DungeonChief chief = DungeonChiefs.Of(id)!;
                Assert.NotNull(chief);
                seen.Add(chief.Prefix);
                // Toutes les formes d'un chef prennent le même modèle, par le chemin des espèces (StyleLook le lit dans DungeonCreatures.Of).
                Assert.Equal(forms[0], chief.Prefix);
                Assert.Equal("Chefs/" + chief.Model, DungeonCreatures.ModelOf(id));
                Assert.Equal(chief.Height, DungeonCreatures.Of(id)!.Height);
                Assert.NotEqual(DungeonFallback.Orb, DungeonCreatures.Of(id)!.Fallback);
                Assert.NotEqual(DungeonFallback.Wolf, DungeonCreatures.Of(id)!.Fallback);   // sans son modèle : ni boule de lumière ni teinte de loup
            }
        }
        Assert.Equal(DungeonChiefs.All.Select(c => c.Prefix).OrderBy(p => p, StringComparer.Ordinal), seen.OrderBy(p => p, StringComparer.Ordinal));
        foreach (DungeonChief chief in DungeonChiefs.All)
        {
            AssertModel(folder, chief.Model, chief.Height, 24_000);
            Assert.InRange(chief.Height, chief.Biped ? 1.8 : 1.3, 2.1);
            Assert.Contains("Chefs/" + chief.Model, DungeonCreatures.Models);   // passé en « Legacy » par la préparation de l'éditeur
        }
        Assert.Equal(DungeonChiefs.Models.OrderBy(n => n, StringComparer.Ordinal),
            Directory.GetFiles(folder, "*.fbx").Select(f => Path.GetFileNameWithoutExtension(f)!).OrderBy(n => n, StringComparer.Ordinal));
    }

    [Fact]
    public void Un_chef_garde_ses_regles_seul_son_modele_change()
    {
        foreach (string id in ChiefScenarios.SelectMany(ChiefForms))
        {
            // Jamais une espèce : ni nom d'espèce, ni rendu d'écho d'espèce, ni voix coupée, ni hauteur de repli changée.
            Assert.Null(DungeonCreatures.SpeciesOf(id));
            Assert.False(DungeonCreatures.IsNew(id));
            Assert.False(DungeonCreatures.IsOrb(id));
            Assert.True(StyleRules.Voiced(id) || id.StartsWith(DungeonChiefs.WatcherPrefix, StringComparison.Ordinal));
        }
        Assert.Equal("Abbé sans repos courroucé", DisplayNames.Of("moine_echo_abbe_courrouce"));
        Assert.Equal("Passeur des contrebandiers", DisplayNames.Of("bandit_chef_egout"));
        Assert.Equal("Bête des éboulis", DisplayNames.Of("ours_bete_des_eboulis"));
        Assert.Equal(EchoKind.Returned, EchoLooks.Of("moine_echo_abbe"));
        Assert.Equal(EchoKind.Returned, EchoLooks.Of("moine_echo_sacristain"));
        Assert.Equal(EchoKind.Night, EchoLooks.Of("loup_echo_gardien_cristaux_fendu"));
        Assert.Equal(EchoKind.Night, EchoLooks.Of("loup_echo_epave"));
        Assert.Equal(EchoKind.None, EchoLooks.Of("bandit_chef_mine"));
        Assert.Equal(EchoKind.Returned, EchoLooks.Of("bandit_chef_mine", slainBefore: true));
        Assert.Equal(EchoKind.None, EchoLooks.Of("ours_gardien_grotte"));
        Assert.Equal(StyleSlot.Bear, StyleRules.ForCombatant("ours_gardien_grotte", false));
        Assert.Equal(StyleSlot.Wolf, StyleRules.ForCombatant("loup_echo_bete_citerne", false));
        Assert.Equal(StyleSlot.Character, StyleRules.ForCombatant("bandit_chef_noyees", false));
        Assert.Equal(1.6, StyleRules.BeastHeight("ours_gardien_grotte"));   // repli : l'ours d'avant, à sa taille d'avant
        Assert.Equal(0.95, StyleRules.BeastHeight("loup_echo_epave"));
        // Les créatures ordinaires ne sont jamais prises pour un chef, et les espèces restent des espèces.
        foreach (string id in new[] { "loup_echo_epave1", "loup_echo_epaves", "bandit_chef_mineur", "moine_echo_crypte1", "ours_grotte1", "bandit_chef", "moine_reflet_abbe", null! })
        {
            Assert.Null(DungeonChiefs.Of(id));
            Assert.Null(DungeonCreatures.Of(id));
        }
        Assert.Equal("chapelain_revenu", DungeonCreatures.ModelOf("moine_echo_chapelain_tombeau1"));
        Assert.Same(DungeonCreatures.SpeciesOf("gisant_crypte1"), DungeonCreatures.Of("gisant_crypte1"));
        Assert.Equal("moine_echo_abbe", DungeonChiefs.Of(" MOINE_ECHO_ABBE_dechire_v3 ")!.Prefix);
    }

    [Fact]
    public void Atelier_fiches_des_chefs_depenses_sous_le_plafond_et_aucun_secret()
    {
        JsonArray models = Sheets["modeles"]!.AsArray();
        string style = (string)Sheets["style"]!;
        // Une fiche par chef : identifiant, nom du modèle, hauteur, signature ; bipède ou bête.
        Assert.Equal(DungeonChiefs.All.Select(c => (c.Prefix, c.Model, c.Height, c.Signature, c.Biped)).OrderBy(c => c.Prefix, StringComparer.Ordinal),
            models.Where(m => m!["chef"] != null).Select(m => ((string)m!["chef"]!, (string)m["nom"]!, (double)m["hauteur"]!, (string)m["signature"]!, (string)m["rig"]! == "biped"))
                .OrderBy(c => c.Item1, StringComparer.Ordinal));
        Assert.Equal(30, models.Count);
        Assert.All(models, m => Assert.True(((string)m!["description"]! + " " + style).Length <= 1024, (string)m["code"]!));
        Assert.All(models, m => Assert.Equal("fait", (string)m!["etat"]!));
        Assert.All(models, m => Assert.NotNull(Measures[(string)m!["nom"]!]));
        // Le préréglage « hurt » de Tripo (une pose de blessé à genoux) n'est payé pour aucun modèle de ce chantier.
        Assert.DoesNotContain(models.Where(m => (string)m!["code"]! != "D01").SelectMany(m => m!["prises"]!.AsArray()), t => ((string)t!["preset"]!).Contains("hurt"));
        // Dépenses : relevées par tâche, sous le plafond de 2 400 crédits ; le relevé du V3.18 (95 crédits) reste tel quel.
        JsonNode spent = JsonNode.Parse(File.ReadAllText(Repo("scripts", "atelier", "donjons", "depenses.json")))!;
        Assert.Equal(95, (int)spent["total"]!);
        JsonNode now = spent["v3181"]!;
        int total = (int)now["total"]!;
        Assert.Equal(2065, total);
        Assert.Equal(total, now["taches"]!.AsArray().Sum(t => (int)t!["credits"]!));
        Assert.Equal(total, now["par_modele"]!.AsObject().Sum(p => (int)p.Value!));
        Assert.True(total <= (int)now["plafond"]! && (int)now["plafond"]! == 2400);
        Assert.Equal((int)now["solde_avant"]! - total, (int)now["solde_apres"]!);
        Assert.All(now["taches"]!.AsArray(), t => Assert.True((string)t!["etat"]! == "success" || ((string)t["etat"]! == "failed" && (int)t["credits"]! == 0)));
        Assert.DoesNotContain(now["taches"]!.AsArray(), t => ((string)t!["etape"]!).Contains("Hurt"));
        Assert.Equal(29, now["par_modele"]!.AsObject().Count);
        // Aucun secret dans l'atelier : la clé est lue dans un fichier hors du dépôt, jamais écrite.
        foreach (string file in Directory.GetFiles(Repo("scripts", "atelier", "donjons")))
        {
            string text = File.ReadAllText(file);
            Assert.DoesNotContain("tsk_", text);
            Assert.DoesNotContain("Bearer tsk", text);
            Assert.DoesNotContain("Authorization: ", text);
        }
        string tool = File.ReadAllText(Repo("scripts", "atelier", "donjons", "tripo_creatures.py"));
        Assert.Contains("BUDGET=<crédits> est obligatoire", tool);
        Assert.Contains("TRIPO_KEY_FILE", tool);
    }

    [Fact]
    public void Rendu_Unity_le_meme_chemin_pour_les_especes_et_les_chefs()
    {
        // StyleLook demande le modèle à DungeonCreatures.Of, qui rend aussi les chefs depuis la V3.18.1 ; la préparation de l'éditeur
        // parcourt DungeonCreatures.Models (espèces et « Chefs/… »).
        string look = File.ReadAllText(Repo("unity", "Assets", "EdS", "Game", "StyleLook.cs"));
        Assert.Contains("DungeonSpecies dungeon = DungeonCreatures.Of(id);", look);
        Assert.Contains("Resources.Load<GameObject>(DungeonCreatures.Folder + dungeon.Model)", look);
        Assert.Contains("height = (float)dungeon.Height;", look);
        // Un modèle des donjons garde la hauteur de sa fiche : la règle passe avant celle du personnage du catalogue (« bandit »), pour la
        // brute, l'alchimiste et les chefs des bandits.
        int own = look.IndexOf("else if (rat != null && rat == dungeonPrefab) height = (float)dungeon.Height;", StringComparison.Ordinal);
        int catalog = look.IndexOf("else if (slot == StyleSlot.Character && catalog.Character(id) is CharacterLook character && character.Height > 0f) height = character.Height;", StringComparison.Ordinal);
        Assert.True(own > 0 && catalog > own);
        const string taken = "character.Height > 0f) height = character.Height;";
        Assert.Equal(look.IndexOf(taken, StringComparison.Ordinal), look.LastIndexOf(taken, StringComparison.Ordinal));   // un seul endroit la prend
        foreach (string id in new[] { "bandit_brute_mine1", "bandit_alchimiste_egout2", "bandit_chef_mine_enrage", "bandit_chef_egout", "bandit_chef_noyees_accule" })
        {
            Assert.Equal("bandit", StyleRules.CharacterOf(id));   // c'est bien le personnage « bandit » qui aurait donné sa hauteur
            Assert.InRange(DungeonCreatures.Of(id)!.Height, 1.75, 2.0);
        }
        Assert.Contains("foreach (string creature in DungeonCreatures.Models)", File.ReadAllText(Repo("unity", "Assets", "EdS", "Editor", "EdsStyle.cs")));
        Assert.Equal("Assets/EdS/Modeles/Resources/Donjons/Creatures/Chefs", DungeonChiefs.AssetFolder);
        Assert.Equal(31, DungeonCreatures.Models.Count);   // 19 espèces (dont le feu follet, sans fichier) et 12 chefs
    }
}
