using System.Text.Json.Nodes;
using EdS.Data.Characters;
using EdS.Data.Crafting;
using EdS.Data.Items;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.Data.Zones;
using EdS.Domain.Combat;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.Simulation.Engine;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// Sous-lot 12.8 : l'aventure jouée en temps réel (ce que Unity affiche) : chargement du monde et de la sauvegarde, pont temps réel sur
/// la session de zone, cible choisie parmi les proches, messages par clés de texte, actions hors combat, sauvegarde automatique, halte et
/// reprise après une défaite.
/// </summary>
[Trait("Category", "World")]
public class Lot128AdventureTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_aventure_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private string SavePath => Path.Combine(_folder, "partie", "sauvegarde.json");
    private static string Scenarios => Path.Combine(AppContext.BaseDirectory, "scenarios");

    /// <summary>Aventure chargée, premier tick joué (le personnage arrive au point sûr).</summary>
    private AdventureSession New()
    {
        AdventureSession a = AdventureSession.Load(DataDirectory, Scenarios, SavePath);
        a.Advance(0.05);
        return a;
    }

    /// <summary>
    /// Sous-lot V1.9.6 : partie déjà commencée (sauvegarde d'un personnage neuf, sans quête ni potion) : elle n'est pas renvoyée à l'ouverture
    /// (le tutoriel) ; Odile lui raconte ses traces comme avant.
    /// </summary>
    private AdventureSession Started()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SavePath)!);
        CharacterProgression progression = ProgressionJsonReader.ReadFile(ProgressionJsonReader.PathIn(DataDirectory), ShippedData).Progression!;
        ItemCatalog items = ItemJsonReader.ReadFile(ItemJsonReader.PathIn(DataDirectory), ShippedData).Catalog!;
        SaveStore.Write(SavePath, new WorldSave("zone.vallons", 0, 0, new[] { PlayerCharacters.PlacesKey },
            Inventory.Outfit(PlayerCharacters.Create(AdventureSession.PlayerId, AdventureSession.PlayerClass, progression), items)));
        AdventureSession a = AdventureSession.Load(DataDirectory, Scenarios, SavePath);
        a.Advance(0.05);
        return a;
    }

    private static GroundVector Position(AdventureSession a) => a.World.Zone.Engine.View(AdventureSession.PlayerId).Position!.Value;

    private static double Distance(GroundVector p, double x, double z) => Math.Sqrt(Math.Pow(p.X.Raw / 1e4 - x, 2) + Math.Pow(p.Z.Raw / 1e4 - z, 2));

    /// <summary>Marche vers (x, z) jusqu'à <paramref name="within"/> mètres, tick par tick ; rend vrai une fois arrivé.</summary>
    private static bool WalkTo(AdventureSession a, double x, double z, double within = 2)
    {
        for (int i = 0; i < 2000; i++)
        {
            GroundVector p = Position(a);
            double dx = x - p.X.Raw / 1e4, dz = z - p.Z.Raw / 1e4;
            if (Math.Sqrt(dx * dx + dz * dz) <= within)
            {
                a.Combat.SetMove(0, 0);
                a.Advance(0.05);
                return true;
            }
            a.Combat.SetMove(dx, dz);
            a.Advance(0.05);
        }
        return false;
    }

    private static void Wait(AdventureSession a, double seconds)
    {
        for (double t = 0; t < seconds; t += 0.25) a.Advance(0.25);
    }

    [Fact]
    public void Nouvelle_partie_dans_les_Vallons()
    {
        AdventureSession a = New();
        Assert.Null(a.SaveProblem);
        // Sous-lot V1.9.6 : la première étape de l'ouverture (le réveil) est dite d'emblée.
        Assert.Equal(new[] { "Nouvelle partie : bienvenue dans les Vallons d'Aube.", "Journal : " + V11TestData.Texts.Get("text.ch1.quest.reveil.odile") }, a.DrainMessages());
        Assert.Equal(1, a.Opened);
        Assert.Equal(AdventureSession.PlayerId, a.Combat.PlayerId);
        Assert.Equal(new[] { "npc.odile", "npc.maelle", "npc.gaspard", "npc.armurier", "npc.herboriste", "npc.epiciere", "npc.boulanger", "npc.archer_garde", "npc.renart", "npc.lison", "npc.apprentie", "npc.doyen", "npc.herboriste_hameau", "npc.fermier", "npc.fermiere", "npc.veuve", "npc.thibaut", "npc.capitaine", "npc.deserteur", "npc.ysarn", "npc.receleur", "npc.armurier_ville", "npc.forgeron_ville", "npc.tanneur_ville", "npc.apothicaire_ville", "npc.tailleur_ville", "npc.taverne_ville", "npc.notable_ville", "npc.notable_dame_ville", "npc.voyageur_convoyeur", "npc.voyageuse_pelerine", "npc.palefrenier", "npc.maitre_oeuvre",
            "npc.v3246b.prevot", "npc.v3246b.commis_forge", "npc.v3246b.commis_officine", "npc.v3246b.soeur_infirmiere", "npc.v3246c.commis_menuiserie", "npc.v3246c.commis_lapidaire", "npc.v3246c.intendant_chateau", "npc.v3246d.commis_poissonnerie", "npc.v3246d.commis_comptoir", "npc.v3246d.crieur_du_ponton", "npc.v3246d.chef_des_mineurs" }, a.Npcs().Select(n => n.Id));   // V3.24.6b : le prévôt du marché, les commis, sœur Hildegarde ; V1.1 : marchands
        Assert.Equal("Odile, la meunière", a.Npcs()[0].Name);
        Assert.Equal(31, a.Nodes().Count);   // V3.23.27 : le cresson des sources (les nœuds des dessous sont dans leurs zones) ;   // V3.08 : le filon du moulin ; V2.44.2 : deux nœuds de la vigne ;   // cuisine et boulangerie : les pommes du verger et le pommier du bourg ; pêche : les deux nœuds d'appâts ; Vallons agrandis ; V1.9.7 : deux ronds de chapeaux-de-lune ; saisons : quatre nœuds de saison
        Assert.All(a.Nodes(), n => Assert.Equal(n.Present, n.Ready));   // saisons : sans date, les quatre nœuds de saison sont absents, jamais prêts
        Assert.Equal(24, a.Nodes().Count(n => n.Ready));   // V3.08 : le filon du moulin ; V2.43.2a : six nœuds de bois et de pierre
        Assert.Equal(new[] { "place_du_village", "camp_de_la_carriere", "place_du_bourg", "ferme_des_champs", "hameau_de_la_carriere",
            "porte_est_du_bourg", "place_du_marche_de_la_ville", "pontons_du_lac", "hameau_des_mineurs", "pied_du_fort", "gue_de_la_vallee", "bergerie", "lisiere_des_terres_grises", "chateau_viticole", "pied_de_la_cascade", "arbre_millenaire", "parvis_de_l_abbaye", "bouche_de_la_mine", "devant_le_fort", "lacets_du_col" },   // décision de Damien du 18 novembre 2026 : mine et fort   // V2.31, V2.32
            a.SafePoints().Select(s => s.Id));   // V2.28c (3) : les carrefours de la région
        Assert.Equal("quest.reveil", Assert.Single(a.Journal()).Id);   // sous-lot V1.9.6 : l'ouverture
        Assert.Empty(a.Discoveries());
        Assert.Equal("Village", a.PlaceName);
        Assert.Equal(7, a.Professions().Count);   // V2.43.2a : bûcheron, tailleur de pierre ;   // pêche (appâts ramassés), cuisine et boulangerie
        Assert.True(a.IsBoss("gardien_du_seuil") && a.IsBoss("gardien_eveille") && !a.IsBoss("loup1"));
        // Les créatures sont loin de l'entrée : aucune cible (la plus proche est à plus de 20 m), alors qu'il y a des ennemis en vue.
        Assert.Null(a.Combat.TargetId);
        Assert.NotEmpty(CombatDisplay.LivingEnemies(a.World.Zone.Engine, AdventureSession.PlayerId));
        Assert.False(File.Exists(SavePath));   // rien n'est écrit tant que rien ne change
    }

    [Fact]
    public void Cible_choisie_parmi_les_proches()
    {
        AdventureSession a = New();
        // Vers le pré des loups (sud de la meute) : dès qu'un loup est à 20 m et en vue, il devient la cible, le plus proche d'abord.
        // Sous-lot V1.9.7 : un seul loup reste derrière le moulin (les deux autres sont au pré) ; on longe le moulin par l'ouest pour le voir.
        string? target = null;
        for (int i = 0; i < 1200 && target is null; i++)
        {
            GroundVector p = Position(a);
            a.Combat.SetMove(-8 - p.X.Raw / 1e4, 13 - p.Z.Raw / 1e4);
            a.Advance(0.05);
            target = a.Combat.TargetId;
        }
        Assert.NotNull(target);
        GroundVector me = Position(a);
        List<OtherState> near = CombatDisplay.NearbyEnemies(a.World.Zone.Engine, AdventureSession.PlayerId, CombatDisplay.SightObstacles(a.World.Zone.Setup.Space),
            AdventureSession.TargetRange).ToList();
        Assert.Contains(near, o => o.Id == target);
        Assert.All(near, o => Assert.True(Distance(me, o.View.Position!.Value.X.Raw / 1e4, o.View.Position!.Value.Z.Raw / 1e4) <= 20.0001));
        double[] d = near.Select(o => Distance(me, o.View.Position!.Value.X.Raw / 1e4, o.View.Position!.Value.Z.Raw / 1e4)).ToArray();
        Assert.Equal(d.OrderBy(x => x), d);
    }

    [Fact]
    public void Reponse_affichee_seule_choisie_par_son_rang()
    {
        // Revue Codex de la PR #49 : Odile méfiante (confiance −1) au retour : seule la seconde réponse du nœud est proposée, au rang 0 ;
        // la choisir donne bien la réponse froide (indice réel 1).
        var progression = ProgressionJsonReader.ReadFile(ProgressionJsonReader.PathIn(DataDirectory), ShippedData).Progression!;
        var story = new SavedStory(null, new Dictionary<string, QuestProgress> { ["quest.traces_sous_le_moulin"] = new QuestProgress("retour") },
            new Dictionary<string, int> { ["npc.odile"] = -1 });
        Directory.CreateDirectory(Path.GetDirectoryName(SavePath)!);
        SaveStore.Write(SavePath, new WorldSave("zone.vallons", 0, 0, Array.Empty<string>(),
            PlayerCharacters.Create(AdventureSession.PlayerId, AdventureSession.PlayerClass, progression).WithStory(story)));
        AdventureSession a = AdventureSession.Load(DataDirectory, Scenarios, SavePath);
        Assert.True(WalkTo(a, -8, 3, 2.5));
        Assert.True(a.Interact());
        Assert.Single(a.DialogueAnswers);
        Assert.Equal(DialogueRefusal.None, a.Choose(0));
        Assert.True(a.World.Narrative!.Knows("fact.odile.retour"));
        Assert.Equal(0, a.World.Inventory.Count("item.amulette_de_l_aube"));
        // Sous-lot V1.9.5 : Odile avoue ensuite les voix de la porte (chapitre 5) ; la première réponse ferme le dialogue.
        Assert.Equal(DialogueRefusal.None, a.Choose(0));
        Assert.Equal(DialogueRefusal.NoSuchChoice, a.Choose(0));   // plus de dialogue ouvert
    }

    [Fact]
    public void Parler_a_Odile_commence_la_mission_et_sauvegarde()
    {
        AdventureSession a = Started();   // sous-lot V1.9.6 : une partie commencée avant l'ouverture (V196OuvertureTests joue l'ouverture)
        a.DrainMessages();
        Assert.False(a.Interact());
        Assert.Equal(new[] { "Personne à qui parler, rien à récolter ici." }, a.DrainMessages());
        Assert.True(WalkTo(a, -8, 3, 2.5));
        Assert.Equal("npc.odile", a.NpcInReach!.Id);
        Assert.True(a.Interact());
        Assert.Equal("Odile, la meunière", a.DialogueNpc);
        Assert.Equal("Des griffes ont labouré la terre autour de mon moulin. Toutes les nuits, ça recommence.", a.DialogueText);
        Assert.Equal(new[] { "Racontez-moi." }, a.DialogueAnswers);
        Assert.Equal(DialogueRefusal.None, a.Choose(0));   // « Racontez-moi. »
        Assert.Equal(DialogueRefusal.None, a.Choose(0));   // « Je vais suivre ces traces. »
        Assert.Null(a.Dialogue);
        string[] said = a.DrainMessages().ToArray();
        Assert.Contains("Nouvelle quête : Les traces sous le moulin", said);
        Assert.Contains("Odile, la meunière t'accorde davantage sa confiance.", said);
        Assert.DoesNotContain(said, m => m.StartsWith("text.", StringComparison.Ordinal));
        JournalEntry quest = Assert.Single(a.Journal());
        Assert.False(quest.Done);
        Assert.NotNull(quest.Step);
        // Sauvegarde automatique : quelque chose a changé, au plus tard 5 s après.
        Wait(a, AdventureSession.AutosaveSeconds + 0.5);
        WorldSave saved = SaveStore.Read(SavePath).Save!;
        Assert.True(saved.Character!.Story.Quests.ContainsKey("quest.traces_sous_le_moulin"));
        Assert.Equal(1, saved.Character.Story.Trust["npc.odile"]);

        // Reprise : la partie continue là où elle en était (nouvelle session, même mission).
        AdventureSession again = AdventureSession.Load(DataDirectory, Scenarios, SavePath);
        again.Advance(0.05);
        Assert.Equal(new[] { "Partie reprise." }, again.DrainMessages());
        Assert.Equal(Assert.Single(a.Journal()).Step, Assert.Single(again.Journal()).Step);
    }

    [Fact]
    public void Halte_au_point_sur()
    {
        AdventureSession a = New();
        Assert.True(a.CanRest);
        Assert.True(WalkTo(a, -8, 3, 2.5));
        Assert.False(a.CanRest);   // loin du point sûr
        Assert.False(a.Rest());
        Assert.True(WalkTo(a, -18, -12, 1));
        a.DrainMessages();
        long tick = a.World.Zone.WorldTick;
        Assert.True(a.Rest());
        Assert.Equal(2, a.Opened);
        Assert.Equal(new[] { "Halte à Place du village : partie sauvegardée, PV pleins." }, a.DrainMessages());
        Assert.True(File.Exists(SavePath));
        Assert.Equal(1, SaveStore.Read(SavePath).Save!.Sessions);   // la sauvegarde de la halte clôt la première session
        Assert.True(a.World.Zone.WorldTick >= tick);
        Assert.Equal(new GroundVector(Fixed.FromInt(-18), Fixed.FromInt(-12)), Position(a));
    }

    [Fact]
    public void Recolte_et_atelier()
    {
        AdventureSession a = New();
        a.DrainMessages();
        // Essai du 12.9 : on fabrique à la forge de Maëlle, visible dans la zone ; ailleurs, l'atelier dit où aller.
        Assert.Equal(CraftRefusal.NotHere, a.Recipes().Single(r => r.Id == "recipe.ferrure").Refusal);
        Assert.Equal(CraftRefusal.NotHere, a.Craft("recipe.ferrure"));
        Assert.Equal(new[] { "Pas ici : approche-toi d'un atelier ou du nœud." }, a.DrainMessages());
        Assert.Null(a.WorkshopHere);
        Assert.Equal(new[] { "forge", "four_de_firmin", "feu_de_camp", "cabane_du_bucheron", "gradins_de_la_carriere", "moulin", "carriere", "lac" }, a.Workshops().Select(w => w.Id));   // cuisine et boulangerie (réponse de Damien du 15 novembre 2026) : four de Firmin, feu de camp
        WorldMarker forge = a.Workshops()[0];
        Assert.Equal(("forge", "Forge de Maëlle", -20.0, -4.0), (forge.Id, forge.Name, forge.X, forge.Z));
        Assert.True(WalkTo(a, forge.X, forge.Z + 1.5, 1));
        Assert.Equal("Forge de Maëlle", a.WorkshopHere);
        // À la forge, rien n'est faisable sans matériaux.
        RecipeEntry ferrure = a.Recipes().Single(r => r.Id == "recipe.ferrure");
        Assert.Equal("Ferrure", ferrure.Name);
        Assert.Equal("Forge", ferrure.Profession);
        Assert.Equal(CraftRefusal.NotEnough, ferrure.Refusal);
        Assert.Equal("Minerai de fer 0/3", ferrure.Inputs);
        // Revue Codex de la PR #183 : les recettes de l'atelier où l'on se tient d'abord (l'écran en montre huit par page).
        IReadOnlyList<RecipeEntry> listed = a.Recipes();
        int firstElsewhere = listed.ToList().FindIndex(r => r.Refusal == CraftRefusal.NotHere);
        Assert.True(firstElsewhere > 0);
        Assert.All(listed.Take(firstElsewhere), r => Assert.NotEqual(CraftRefusal.NotHere, r.Refusal));
        Assert.Contains(listed.Take(firstElsewhere), r => r.Id == "recipe.ferrure");
        Assert.All(listed.Skip(firstElsewhere), r => Assert.Equal(CraftRefusal.NotHere, r.Refusal));
        Assert.Equal(CraftRefusal.NotEnough, a.Craft("recipe.ferrure"));
        Assert.Equal(new[] { "Il te manque des matériaux." }, a.DrainMessages());
        // Herbes du village : récoltées, puis épuisées.
        WorldMarker herbs = a.Nodes().Single(n => n.Id == "herbes_village");
        Assert.True(WalkTo(a, herbs.X, herbs.Z, 1.5));
        a.DrainMessages();
        Assert.True(a.Interact());
        Assert.StartsWith("Récolté : Herbe de l'aube ×", Assert.Single(a.DrainMessages()));
        Assert.False(a.Nodes().Single(n => n.Id == "herbes_village").Ready);
        Assert.Null(a.NodeInReach);
    }

    [Fact]
    public void Boire_sans_objet_de_soin()
    {
        AdventureSession a = Started();   // sous-lot V1.9.6 : une nouvelle partie a deux potions (l'ouverture)
        a.DrainMessages();
        Assert.False(a.Drink());
        Assert.Equal(new[] { "Aucun objet de soin dans le sac." }, a.DrainMessages());
    }

    [Fact]
    public void Equipement_refuse_avec_un_message_traduit()
    {
        AdventureSession a = Started();   // sous-lot V1.9.6 : une nouvelle partie a deux potions à la première place du sac
        a.DrainMessages();
        Assert.Equal(InventoryRefusal.NothingThere, a.Equip(0));
        Assert.Equal(InventoryRefusal.NothingThere, a.Unequip("ring_1"));
        // Sous-lot V1.2 : une nouvelle partie porte l'équipement de départ ; le bouclier du Bastion et l'Éclat du Seuil ne s'ôtent pas.
        Assert.Equal(InventoryRefusal.Required, a.Unequip("shield"));
        Assert.Equal(InventoryRefusal.Required, a.Unequip("shard"));
        Assert.Equal(new[] { "Rien à cet endroit.", "Rien à cet endroit.", "Cette place reste toujours occupée : porte un autre objet à la place.",
            "Cette place reste toujours occupée : porte un autre objet à la place." }, a.DrainMessages());
    }

    [Fact]
    public void Tous_les_refus_ont_leur_texte()
    {
        TextCatalog texts = StoryJsonReader.ReadTextsFile(StoryJsonReader.TextsPathIn(DataDirectory)).Texts!;
        foreach (CraftRefusal r in Enum.GetValues<CraftRefusal>()) Assert.True(texts.Has("text.ui.craft." + r.ToString().ToLowerInvariant()), r.ToString());
        foreach (InventoryRefusal r in Enum.GetValues<InventoryRefusal>().Where(r => r != InventoryRefusal.None))
            Assert.True(texts.Has("text.ui.inventory." + r.ToString().ToLowerInvariant()), r.ToString());
        ItemCatalog items = ItemJsonReader.ReadFile(ItemJsonReader.PathIn(DataDirectory), ShippedData).Catalog!;
        foreach (string slot in items.Slots) Assert.True(texts.Has("text.ui.slot." + slot), slot);
    }

    [Fact]
    public void Sauvegarde_illisible_signalee_puis_nouvelle_partie()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SavePath)!);
        File.WriteAllText(SavePath, "{ abîmée");
        AdventureSession a = New();
        Assert.NotNull(a.SaveProblem);
        Assert.Equal(0, a.World.Character.Xp);
        a.Save();
        Assert.Null(SaveStore.Read(SavePath).Problem);
    }

    /// <summary>Données copiées, un sanglier mortel posté près de l'entrée (ou sur elle).</summary>
    private (string Data, string Scenarios) DeadlyCopy(double x = -14, bool arriving = false)
    {
        string data = Path.Combine(_folder, "data", "v0"), scenarios = Path.Combine(_folder, "scenarios");
        Copy(DataDirectory, data);
        Copy(Scenarios, scenarios);
        string zone = Path.Combine(scenarios, "zones", "vallons.json");
        JsonObject root = JsonNode.Parse(File.ReadAllText(zone))!.AsObject();
        JsonObject boar = root["data"]!["combatants"]!.AsArray().Single(c => (string)c!["id"]! == "sanglier")!.AsObject();
        boar["position"] = new JsonArray(x, -12);
        foreach (JsonNode? attack in boar["attacks"]!.AsArray()) attack!["rawDamage"] = 100_000;
        // Depuis la revue Codex de la PR #45, une créature de départ ne peut plus occuper un point sûr (zone refusée au chargement) ; une
        // créature qui arrive au premier tick, elle, le peut : elle passe avant le personnage, dont l'arrivée est refusée.
        if (arriving) boar["arrivalMs"] = 0;
        File.WriteAllText(zone, root.ToJsonString());
        return (data, scenarios);
    }

    private static void Copy(string from, string to)
    {
        foreach (string dir in Directory.GetDirectories(from, "*", SearchOption.AllDirectories)) Directory.CreateDirectory(dir.Replace(from, to));
        Directory.CreateDirectory(to);
        foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories)) File.Copy(file, file.Replace(from, to));
    }

    [Fact]
    public void Defaite_puis_reprise_au_dernier_point_sur()
    {
        (string data, string scenarios) = DeadlyCopy();
        AdventureSession a = AdventureSession.Load(data, scenarios, SavePath);
        a.Advance(0.05);
        a.DrainMessages();
        Assert.False(a.Continue());
        for (int i = 0; i < 1200 && !a.World.IsDefeated; i++) a.Advance(0.05);
        Assert.True(a.World.IsDefeated);
        Assert.True(a.MustContinue);
        Assert.False(a.CanRest);
        Assert.Contains("Tu es tombé. Rien de ce que tu as acquis n'est perdu.", a.DrainMessages());
        long tick = a.Combat.Tick;
        Assert.Equal(0, a.Advance(1));   // tombé : plus rien n'avance avant la reprise
        Assert.Equal(tick, a.Combat.Tick);
        Assert.True(a.Continue());
        Assert.Equal(2, a.Opened);
        Assert.Equal(new[] { "Tu reprends à Place du village, PV pleins." }, a.DrainMessages());
        CombatantView me = a.World.Zone.Engine.View(AdventureSession.PlayerId);
        Assert.False(me.IsDead);
        Assert.Equal(me.MaxHealth, me.Health);
        Assert.False(a.World.IsDefeated);
    }

    [Fact]
    public void Acquis_sauvegardes_apres_une_defaite_sans_reprise()
    {
        // Revue Codex de la PR #49 : tombé, le joueur quitte sans reprendre : la sauvegarde automatique garde ses acquis.
        (string data, string scenarios) = DeadlyCopy();
        AdventureSession a = AdventureSession.Load(data, scenarios, SavePath);
        for (int i = 0; i < 1200 && !a.World.IsDefeated; i++) a.Advance(0.05);
        Assert.True(a.World.IsDefeated);
        a.Advance(AdventureSession.AutosaveSeconds + 1);
        WorldSave saved = SaveStore.Read(SavePath).Save!;
        WorldSave now = a.World.Save();
        Assert.Equal(now.WorldTick, saved.WorldTick);
        Assert.Equal(now.Consumed, saved.Consumed);
        Assert.Equal(now.Character!.Xp, saved.Character!.Xp);
    }

    [Fact]
    public void Point_sur_occupe_arrivee_a_la_place_libre_la_plus_proche()
    {
        // Sous-lot V2.28b (règle d'arrivée à un point sûr, la même pour toute session) : une créature sur le point sûr d'entrée : le
        // personnage arrive à la place libre la plus proche, sans attente ni message. Avant : son arrivée était refusée (« Stranded »), la
        // partie le disait, et une reprise réessayait au même point, toujours occupé.
        (string data, string scenarios) = DeadlyCopy(x: -18, arriving: true);
        AdventureSession a = AdventureSession.Load(data, scenarios, SavePath);
        a.Advance(0.05);
        Assert.False(a.Stranded);
        Assert.False(a.World.IsDefeated);
        Assert.DoesNotContain("Une créature occupe le point sûr : impossible d'y arriver pour l'instant.", a.DrainMessages());
        CombatantView me = a.World.Zone.Engine.View(AdventureSession.PlayerId);
        Assert.True(me.IsPresent);
        double dx = (me.Position!.Value.X.Raw + 180_000) / 1e4, dz = (me.Position.Value.Z.Raw + 120_000) / 1e4, away = Math.Sqrt(dx * dx + dz * dz);
        Assert.InRange(away, 0.5, 8.0);
        Assert.Equal("Place du village", a.LastSafePoint);
        // La règle seule : la session ouverte au point sûr même n'y arrive pas (l'arrivée refusée reste le dernier recours, sans place libre).
        var exact = new WorldSession(a.World.Save(), a.World.Definition!, ShippedData, V11TestData.Progression, V11TestData.ItemsCatalog);
        exact.Step();
        exact.Step();
        Assert.False(exact.Zone.Engine.View(AdventureSession.PlayerId).IsPresent);
    }

    [Fact]
    public void Arrivee_refusee_puis_nouvel_essai_en_dernier_recours()
    {
        // Relecture indépendante de la PR #156 : le dernier recours de la règle d'arrivée, au niveau de l'aventure. Aucune place libre autour
        // du point sûr (règle réduite à zéro anneau pour l'essai) : le personnage n'arrive pas ; la partie le dit et une reprise réessaie.
        (string data, string scenarios) = DeadlyCopy(x: -18, arriving: true);
        AdventureSession a = AdventureSession.Load(data, scenarios, SavePath, 0);
        a.Advance(0.05);
        Assert.True(a.Stranded);
        Assert.True(a.MustContinue);
        Assert.False(a.World.IsDefeated);
        Assert.Contains("Une créature occupe le point sûr : impossible d'y arriver pour l'instant.", a.DrainMessages());
        Assert.Equal(0, a.Advance(1));
        Assert.True(a.Continue());
        Assert.Equal(2, a.Opened);
        a.Advance(0.05);
        Assert.True(a.Stranded);   // le sanglier revient à sa place : toujours occupé
        // La portée de la règle est bornée : de zéro anneau à celle du jeu.
        Assert.Throws<ArgumentOutOfRangeException>(() => AdventureSession.Load(data, scenarios, SavePath, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => AdventureSession.Load(data, scenarios, SavePath, WorldSession.ArrivalRings + 1));
    }

    [Fact]
    public void Pont_temps_reel_sur_un_moteur_tenu_ailleurs()
    {
        AdventureSession a = New();
        Zone zone = a.World.Zone;
        int steps = 0;
        Assert.Throws<ArgumentException>(() => new RealtimeCombat(zone.Setup, zone.Engine, "loup1", () => steps++, null));
        Assert.Throws<ArgumentException>(() => new RealtimeCombat(zone.Setup, zone.Engine, "personne", () => steps++, null));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RealtimeCombat(zone.Setup, zone.Engine, "bastion", () => steps++, Fixed.Zero));
        var bridge = new RealtimeCombat(zone.Setup, zone.Engine, "bastion", () => { steps++; zone.Engine.Step(); }, null);
        long before = zone.Engine.CurrentTick;
        Assert.Equal(5, bridge.Advance(1.0));   // au plus 5 ticks par appel
        Assert.Equal(5, steps);
        Assert.Equal(before + 5, zone.Engine.CurrentTick);
    }

    [Fact]
    public void Session_ouverte_a_un_point_sur_choisi()
    {
        ZoneDefinition zone = ZoneJsonReader.ReadFile(ZoneJsonReader.PathIn(DataDirectory, "zone.vallons"), Scenarios, ShippedData,
            ItemJsonReader.ReadFile(ItemJsonReader.PathIn(DataDirectory), ShippedData).Catalog!).Zone!;
        var progression = ProgressionJsonReader.ReadFile(ProgressionJsonReader.PathIn(DataDirectory), ShippedData).Progression!;
        ItemCatalog items = ItemJsonReader.ReadFile(ItemJsonReader.PathIn(DataDirectory), ShippedData).Catalog!;
        var save = new WorldSave("zone.vallons", 0, 0, Array.Empty<string>(), PlayerCharacters.Create("bastion", "class.bastion", progression));
        var camp = new WorldSession(save, zone, ShippedData, progression, items, safePoint: "camp_de_la_carriere");
        camp.Step();
        Assert.Equal(new GroundVector(Fixed.FromInt(26), Fixed.FromInt(-15)), camp.Zone.Engine.View("bastion").Position);
        Assert.Throws<ArgumentException>(() => new WorldSession(save, zone, ShippedData, progression, items, safePoint: "nulle_part"));
    }
}
