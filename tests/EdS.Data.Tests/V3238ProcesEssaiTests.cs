using System.Text;
using EdS.Data.Story;
using EdS.Data.Zones;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.Tools.Saves;
using EdS.World;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23.8 (essai du 15 décembre 2026) : la sauvegarde d'essai « machefer » est cohérente avec le parcours (quêtes principales et
/// secondaires des chapitres 1 à 4 finies : le capitaine n'offre plus la tour de guet) et le procès y est déjà en cours, à l'étape
/// « geole ». Puis le procès est joué de bout en bout dans une vraie aventure chargée de cette sauvegarde, sans Unity : marché accepté
/// devant la cage, Thibaut et la cache, la bourse rendue au doyen, la lettre au capitaine, le verdict (exil) ; on marche jusqu'à chaque PNJ.
/// </summary>
[Trait("Category", "World")]
public class V3238ProcesEssaiTests
{
    private const string Proces = "quest.v323.proces_de_machefer", T = "text.v323.machefer.";
    private static readonly string Data = Path.Combine(AppContext.BaseDirectory, "data", "v0");
    private static readonly string Scenarios = Path.Combine(AppContext.BaseDirectory, "scenarios");
    private static readonly Lazy<EssaiSaveResult> Built = new(() => EssaiSave.Build(Data, Scenarios, "machefer"));

    private static AdventureSession Open()
    {
        string folder = Path.Combine(Path.GetTempPath(), "eds_v3238_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "essai.json");
        File.WriteAllText(path, Built.Value.Text, new UTF8Encoding(false));
        AdventureSession a = AdventureSession.Load(Data, Scenarios, path);
        a.Advance(0.1);
        return a;
    }

    private static (double X, double Z) Where(AdventureSession a)
    {
        GroundVector p = a.World.Zone.Engine.View(a.World.CombatantId).Position!.Value;
        return (p.X.Raw / 1e4, p.Z.Raw / 1e4);
    }

    /// <summary>
    /// Marche jusqu'à (x, z) : un chemin est cherché sur une grille d'un mètre (largeur d'abord, huit voisins) parmi les obstacles de la zone
    /// (le disque du personnage, avec une marge, n'en touche aucun), puis suivi tick par tick ; échoue en disant où le personnage est resté.
    /// </summary>
    private static void WalkTo(AdventureSession a, double x, double z, double near = 0)
    {
        CombatSpace space = a.World.Definition!.Setup.Space!;
        var walls = new ObstacleIndex(space.Obstacles.Select(o => new ConvexPolygon(o.Points)).ToArray());
        long r = ZoneValidator.CharacterRadius.Raw + 3_000;
        (double sx, double sz) = Where(a);
        int x0 = (int)Math.Floor(Math.Min(sx, x)) - 40, z0 = (int)Math.Floor(Math.Min(sz, z)) - 40;
        int w = (int)Math.Ceiling(Math.Abs(sx - x)) + 81, h = (int)Math.Ceiling(Math.Abs(sz - z)) + 81;
        bool Free(int i, int j) => i >= 0 && j >= 0 && i < w && j < h && !walls.AnyOverlapsCircle((x0 + i) * 10_000L, (z0 + j) * 10_000L, r);
        var from = new Dictionary<(int, int), (int, int)>();
        (int, int) begin = ((int)Math.Round(sx) - x0, (int)Math.Round(sz) - z0), goal = ((int)Math.Round(x) - x0, (int)Math.Round(z) - z0);
        bool Goal((int I, int J) c) => near > 0 ? Math.Sqrt((x0 + c.I - x) * (x0 + c.I - x) + (z0 + c.J - z) * (z0 + c.J - z)) <= near : c == goal;
        var todo = new Queue<(int, int)>();
        todo.Enqueue(begin);
        from[begin] = begin;
        bool found = false;
        while (todo.Count > 0 && !found)
        {
            (int i, int j) = todo.Dequeue();
            if (Goal((i, j))) { goal = (i, j); found = true; break; }
            foreach ((int di, int dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1) })
            {
                var next = (i + di, j + dj);
                if (from.ContainsKey(next) || !Free(next.Item1, next.Item2) || (di != 0 && dj != 0 && (!Free(i + di, j) || !Free(i, j + dj)))) continue;
                from[next] = (i, j);
                todo.Enqueue(next);
            }
        }
        Assert.True(found, $"aucun chemin de ({sx} ; {sz}) à ({x} ; {z})");
        var path = new List<(double, double)> { near > 0 ? (x0 + goal.Item1, z0 + goal.Item2) : (x, z) };
        for (var c = from[goal]; c != begin; c = from[c]) path.Add((x0 + c.Item1, z0 + c.Item2));
        path.Reverse();
        foreach ((double px, double pz) in path)
        {
            bool arrived = false;
            for (int k = 0; k < 400 && !arrived; k++)
            {
                (double cx, double cz) = Where(a);
                double dx = px - cx, dz = pz - cz;
                arrived = Math.Sqrt(dx * dx + dz * dz) <= 0.5;
                a.Combat.SetMove(arrived ? 0 : dx, arrived ? 0 : dz);
                a.Advance(0.05);
            }
            Assert.True(arrived, $"bloqué en {Where(a)} sur le chemin de ({px} ; {pz}) vers ({x} ; {z})");
        }
    }

    /// <summary>Marche jusqu'à un mètre et demi du PNJ, là où il est à cette heure du monde (son emploi du temps).</summary>
    private static void WalkToNpc(AdventureSession a, string npc)
    {
        // Il peut changer de place pendant la marche (son emploi du temps) : on le rejoint encore là où il est allé.
        for (int tries = 0; tries < 3; tries++)
        {
            GroundVector p = a.World.NpcPosition(a.World.Narrative!.Book.Npc(npc));
            (double x, double z) = (p.X.Raw / 1e4, p.Z.Raw / 1e4);
            (double cx, double cz) = Where(a);
            if (Math.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz)) <= 2.5) return;
            WalkTo(a, x, z, 1.8);
        }
    }

    private static DialogueView Talk(AdventureSession a, string npc, string node)
    {
        DialogueRefusal refusal = a.World.Talk(npc, out DialogueView? view);
        Assert.True(refusal == DialogueRefusal.None, $"{npc} : {refusal} en {Where(a)}");
        Assert.True(node == view!.Node, $"{npc} : nœud {view.Node}, attendu {node} ({string.Join(", ", view.Options.Select(o => o.Text))})");
        return view;
    }

    private static void Answer(AdventureSession a, string text)
    {
        DialogueView open = a.Dialogue!;
        int shown = open.Options.ToList().FindIndex(o => o.Text == text || (text == "livrer" && o.Delivery != null));
        Assert.True(shown >= 0, $"« {text} » absente de {open.Node} : {string.Join(", ", open.Options.Select(o => o.Text))}");
        Assert.Equal(DialogueRefusal.None, a.Choose(shown));
    }

    [Fact]
    public void La_sauvegarde_suit_le_parcours_des_chapitres_1_a_4_et_le_capitaine_n_offre_plus_la_tour()
    {
        AdventureSession a = Open();
        Narrative n = a.World.Narrative!;
        foreach (string q in new[] { "quest.reveil", "quest.traces_sous_le_moulin", "quest.bourg_d_aube", "quest.champs_et_hameau", "quest.tour_et_camp",
                     "quest.tour_silencieuse", "quest.premier_contrat", "quest.deserteur", "quest.prime_du_borgne", "quest.marchand_qui_en_savait_trop",
                     "quest.pont_des_vallons", "quest.bete_blanche" })
            Assert.True(n.IsDone(q), q);
        Assert.True(n.Knows("fact.ch4.chef.livre"));
        Assert.Equal("geole", n.CurrentStep(Proces)!.Id);
        Assert.Equal(new[] { "quest.le_seuil", Proces }, Built.Value.Save.Character!.Story.Quests.Where(q => !q.Value.IsDone).Select(q => q.Key).ToArray());
        // Le capitaine (à son poste à 5 h 50) n'ouvre plus sur la tour de guet ; ses offres restent atteignables par « Autre chose ? ».
        WalkToNpc(a, "npc.capitaine");
        DialogueView first = Talk(a, "npc.capitaine", "v257_machefer_offre");   // niveau 25 : le reflet de Mâchefer, que le procès ne masque plus
        Assert.DoesNotContain(first.Options, o => o.Text == "text.ch4.capitaine.tour.accepter");
        Answer(a, "text.v3238.autre");
        Assert.Equal("v3238_autre", a.Dialogue!.Node);
        Assert.Equal(new[] { "text.v3238.capitaine.v257_machefer_offre", "text.v3238.capitaine.v257_egouts_offre", "text.v3238.autre.fin" },
            a.Dialogue.Options.Select(o => o.Text).ToArray());
        a.CloseDialogue();
    }

    /// <summary>
    /// Relecture de la PR #379 : le lieu « runes » connaissait le fait du sentier sans avoir fini sa quête (récompense à toucher deux fois).
    /// Il finit maintenant le sentier des contrebandiers et les deux quêtes qui l'ouvrent (déserteur aidé), avec leurs effets ; les autres
    /// lieux ne les ont pas.
    /// </summary>
    [Fact]
    public void Lieu_runes_le_sentier_des_contrebandiers_est_fini_avec_ses_effets_et_ne_se_reprend_pas()
    {
        EssaiSaveResult runes = EssaiSave.Build(Data, Scenarios, "runes");
        EdS.Data.Saves.SavedStory story = runes.Save.Character!.Story;
        foreach (string q in EssaiSave.SentierQuests) Assert.True(story.Quests[q].IsDone, q);
        Assert.Contains("fact.v27.sentier_revele", story.Facts);
        Assert.Contains("fact.ch4.deserteur.aide", story.Facts);
        // Effets exacts (revue Codex de la PR #382), par rapport au lieu « machefer » : les trois quêtes du sentier, bandits +60, +40 et +50
        // (factions liées : garde −50 %, soit −30, −20, −25 ; villageois −25 %, soit −15, −10, −12) et quête secondaire (villageois +10
        // chacune) : bandits +150, garde −75, villageois −7. Le choix « aider Colin » est rejoué partout : confiance d'Aubine 2 (1 de sa quête).
        EdS.Data.Saves.SavedStory other = Built.Value.Save.Character!.Story;
        int Rep(EdS.Data.Saves.SavedStory st, string f) => st.Reputation.TryGetValue(f, out int v) ? v : 0;
        Assert.Equal((160, -20, 456), (Rep(story, "bandits"), Rep(story, "guard"), Rep(story, "villagers")));
        Assert.Equal((150, -75, -7), (Rep(story, "bandits") - Rep(other, "bandits"), Rep(story, "guard") - Rep(other, "guard"), Rep(story, "villagers") - Rep(other, "villagers")));
        Assert.Equal(2, story.Trust["npc.herboriste_hameau"]);
        Assert.Equal(2, other.Trust["npc.herboriste_hameau"]);
        string path = Path.Combine(Path.GetTempPath(), "eds_v3238_runes_" + Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(path, runes.Text, new UTF8Encoding(false));
        AdventureSession a = AdventureSession.Load(Data, Scenarios, path);
        a.Advance(0.1);
        Assert.False(a.World.Narrative!.IsOpen("quest.v27.sentier_des_contrebandiers"));
        Assert.True(a.World.Narrative.IsDone("quest.v27.sentier_des_contrebandiers"));
        // Les autres lieux ne les ont pas finies.
        Assert.All(EssaiSave.SentierQuests, q => Assert.False(Built.Value.Save.Character!.Story.Quests.ContainsKey(q)));
    }

    /// <summary>
    /// Revue Codex de la PR #382 : le déserteur fini suppose un choix ; la sauvegarde rejoue « aider Colin » (aide et décidé ; Aubine +1,
    /// bandits +50 : −40 → 10, neutres) : la suite des contrebandiers reste jouable hors du lieu « runes » : Colin propose le mot de passe.
    /// </summary>
    [Fact]
    public void Hors_runes_la_suite_des_contrebandiers_reste_jouable()
    {
        AdventureSession a = Open();
        Narrative n = a.World.Narrative!;
        Assert.True(n.Knows(EssaiSave.DeserterHelped) && n.Knows("fact.ch4.deserteur.decide") && !n.Knows("fact.ch4.deserteur.livre"));
        Assert.Equal(10, n.Reputation("bandits"));
        Assert.Equal(2, Built.Value.Save.Character!.Story.Trust["npc.herboriste_hameau"]);
        Assert.True(n.IsDone("quest.deserteur"));
        foreach (string q in EssaiSave.SentierQuests) Assert.False(n.IsDone(q) || n.IsActive(q), q);
        Assert.True(n.IsOpen("quest.v27.mot_de_passe"));
        WalkToNpc(a, "npc.deserteur");
        Talk(a, "npc.deserteur", "v27_deserteur_offre");
        Answer(a, "text.v27.deserteur.offre.oui");
        a.CloseDialogue();
        a.Advance(0.2);
        Assert.True(n.IsActive("quest.v27.mot_de_passe"));
    }

    /// <summary>
    /// Revue Codex de la PR #382 (déserteur, puis lettre de Guérin) : dans la sauvegarde de chaque lieu, chaque quête finie dont un objectif
    /// « fait » est posé par une réponse de dialogue a une telle réponse enregistrée en entier (tous les faits qu'elle pose sont connus) : pas
    /// de « décidé » sans le fait du choix, qui rendrait les suites injouables.
    /// </summary>
    [Fact]
    public void Chaque_quete_finie_a_le_choix_qui_pose_son_objectif()
    {
        StoryBook book = Open().World.Narrative!.Book;
        var choices = book.Dialogues.SelectMany(d => d.Nodes).SelectMany(n => n.Choices).ToList();
        var missing = new List<string>();
        foreach (EssaiPlace place in EssaiSave.Places.Where(p => !EssaiSave.IsDynamic(p.Id)))   // V3.23.14 : les lieux calculés, à part
        {
            EdS.Data.Saves.SavedStory story = (place.Id == "machefer" ? Built.Value : EssaiSave.Build(Data, Scenarios, place.Id)).Save.Character!.Story;
            var facts = new HashSet<string>(story.Facts, StringComparer.Ordinal);
            foreach (string q in story.Quests.Where(x => x.Value.IsDone).Select(x => x.Key))
                foreach (QuestStep step in book.Quest(q).Steps.Where(st => st.Objective.Kind == ObjectiveKind.Fact))
                {
                    var setters = choices.Where(c => c.Effects.Any(e => e.Kind == EffectKind.SetFact && e.Id == step.Objective.Id)).ToList();
                    if (setters.Count > 0 && !setters.Any(c => c.Effects.Where(e => e.Kind == EffectKind.SetFact).All(e => facts.Contains(e.Id))))
                        missing.Add($"{place.Id} : {q} / {step.Id} ({step.Objective.Id})");
                }
        }
        Assert.True(missing.Count == 0, string.Join("\n", missing));
    }

    /// <summary>
    /// Les trois choix enregistrés (revue Codex de la PR #382) et leurs effets exacts : Aldric gardé secret (confiance d'Aldric 1, une seule
    /// fois bien que deux réponses posent les mêmes faits) ; la lettre de Guérin gardée, au sac, à montrer à Albe ; le carnet caché chez Josse.
    /// </summary>
    [Fact]
    public void Lettre_gardee_carnet_cache_et_aldric_secret_avec_leurs_effets()
    {
        AdventureSession a = Open();
        Narrative n = a.World.Narrative!;
        EdS.Data.Saves.SavedStory story = Built.Value.Save.Character!.Story;
        Assert.True(n.Knows("fact.ch3.lettre.gardee") && n.Knows("fact.ch3.lettre.decidee") && !n.Knows("fact.ch3.lettre.rendue"));
        Assert.Equal(1, a.World.Inventory.Count("item.lettre_mouillee"));
        Assert.False(n.Knows("fact.ch3.lettre.montree"));
        // La réponse « montrer la lettre » d'Albe a toutes ses conditions : le fait gardé, la lettre au sac, pas encore montrée.
        DialogueChoice show = n.Book.Dialogue("dialogue.albe").Node("ch2_accueil").Choices.Single(c => c.Next == "ch3_lettre");
        Assert.All(show.Conditions, c => Assert.True(c.Kind switch
        {
            ConditionKind.Fact => n.Knows(c.Id),
            ConditionKind.NotFact => !n.Knows(c.Id),
            ConditionKind.HasItem => a.World.Inventory.Count(c.Id) >= c.Value,
            _ => false,
        }, c.Kind + " " + c.Id));
        Assert.True(n.Knows("fact.ch4.carnet.cache") && !n.Knows("fact.ch4.carnet.lu"));
        Assert.Equal(0, a.World.Inventory.Count("item.carnet_de_renart"));
        Assert.True(n.Knows("fact.ch1.aldric.secret") && !n.Knows("fact.ch1.aldric.moque"));
        Assert.Equal(1, story.Trust["npc.archer_garde"]);
        Assert.False(story.Trust.ContainsKey("npc.veuve"));   // « Je n'ai rien trouvé » : ni confiance ni argent
    }

    [Fact]
    public void Le_proces_se_joue_jusqu_au_verdict_depuis_la_sauvegarde_d_essai()
    {
        AdventureSession a = Open();
        Narrative n = a.World.Narrative!;
        long money = a.World.Money, villagers = n.Reputation("villagers");
        // 1. Devant la cage : le marché.
        WalkTo(a, -7.5, -11);
        Talk(a, "npc.machefer", "v323_marche");
        Answer(a, T + "marche.qui");
        Answer(a, T + "marche.accepter");
        a.CloseDialogue();
        a.Advance(0.2);
        Assert.True(n.Knows("fact.v323.machefer.marche"));
        Assert.Equal("cache", n.CurrentStep(Proces)!.Id);
        // 2. Thibaut, à la tour de guet : lui parler suffit ; la bourse et la lettre au sac.
        WalkToNpc(a, "npc.thibaut");
        Talk(a, "npc.thibaut", "v323_cache");
        a.CloseDialogue();
        a.Advance(0.2);
        Assert.Equal("bourse", n.CurrentStep(Proces)!.Id);
        Assert.Equal(1, a.World.Inventory.Count("item.v323.bourse_des_fermes"));
        Assert.Equal(1, a.World.Inventory.Count("item.v323.lettre_au_sceau"));
        Assert.True(n.HasDiscovered("discovery.v323.cache_de_machefer"));
        // 3. La bourse au doyen (maître Josse, sur la place du hameau).
        WalkToNpc(a, "npc.doyen");
        Talk(a, "npc.doyen", "v323_bourse");
        Answer(a, "livrer");
        a.CloseDialogue();
        a.Advance(0.2);
        Assert.Equal("lettre", n.CurrentStep(Proces)!.Id);
        Assert.Equal(0, a.World.Inventory.Count("item.v323.bourse_des_fermes"));
        Assert.Equal(villagers + 30, n.Reputation("villagers"));
        // 4. La lettre au capitaine, à son poste.
        WalkToNpc(a, "npc.capitaine");
        Talk(a, "npc.capitaine", "v323_lettre");
        Answer(a, "livrer");
        a.CloseDialogue();
        a.Advance(0.2);
        Assert.Equal("verdict", n.CurrentStep(Proces)!.Id);
        Assert.Equal(0, a.World.Inventory.Count("item.v323.lettre_au_sceau"));
        // 5. Le verdict : l'exil, parole tenue.
        DialogueView v = Talk(a, "npc.capitaine", "v323_verdict");
        Assert.Contains(v.Options, o => o.Text == T + "verdict.exil");
        Answer(a, T + "verdict.exil");
        a.CloseDialogue();
        a.Advance(0.2);
        Assert.True(n.IsDone(Proces));
        Assert.True(n.Knows("fact.v323.machefer.exil") && n.Knows("fact.v323.machefer.verdict"));
        Assert.Equal(1, a.World.Inventory.Count("item.v323.piece_d_ambre"));
        Assert.Equal(money + 500, a.World.Money);
        Assert.True(a.World.NpcAway(a.World.Narrative!.Book.Npc("npc.machefer")));
        // La partie se sauvegarde et se relit avec le procès fini.
        a.Save();
    }
}
