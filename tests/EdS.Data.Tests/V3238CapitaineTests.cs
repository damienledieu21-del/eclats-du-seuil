using System.Text.Json.Nodes;
using EdS.Data.Story;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23.8 (essai du 15 décembre 2026, sauvegarde « machefer ») : le moteur ouvre la <b>première</b> entrée d'un dialogue dont les conditions
/// passent (<c>Narrative.TalkCore</c>). Une offre refusée (« plus tard », sans fait posé) ou une quête en cours restent vraies indéfiniment et
/// masquaient les offres placées après elles : le capitaine Bérenger n'offrait jamais « Le procès de Mâchefer » à qui avait répondu « plus
/// tard » à la tour silencieuse ou à « Sous les pavés ». Correctif de données, sans toucher au moteur ni au contenu des quêtes : chaque
/// dialogue touché a un nœud « Autre chose à me demander ? » (<c>v3238_autre</c>) qui mène à toutes ses offres disponibles (conditions de
/// l'entrée et de la quête), atteint depuis chaque nœud qui pouvait les masquer.
/// </summary>
public partial class V257QuetesTests
{
    private const string Autre = "v3238_autre", AutreChoix = "text.v3238.autre";

    /// <summary>Les douze dialogues qui avaient une file bloquante (relevés par <see cref="OffresMasquees"/> avant le correctif).</summary>
    public static readonly string[] DialoguesAvecAutreChose =
    {
        "dialogue.odile", "dialogue.maelle", "dialogue.gaspard", "dialogue.herboriste", "dialogue.aubergiste", "dialogue.pretre", "dialogue.albe",
        "dialogue.doyen", "dialogue.fermier", "dialogue.veuve", "dialogue.capitaine", "dialogue.ysarn",
    };

    [Fact]
    public void Aucune_offre_n_est_masquee_par_une_entree_qui_peut_rester_vraie()
    {
        StoryBook book = Story.Value;
        List<string> masked = OffresMasquees(book);
        Assert.True(masked.Count == 0, string.Join("\n", masked));
        Assert.Equal(DialoguesAvecAutreChose.OrderBy(d => d, StringComparer.Ordinal),
            book.Dialogues.Where(d => d.Nodes.Any(n => n.Id == Autre)).Select(d => d.Id).OrderBy(d => d, StringComparer.Ordinal));
        foreach (string id in DialoguesAvecAutreChose)
        {
            Dialogue d = book.Dialogue(id);
            DialogueNode hub = d.Node(Autre);
            string npc = id.Substring("dialogue.".Length);
            Assert.Equal($"text.v3238.{npc}.rien", hub.Text);
            Assert.All(hub.Lines, l => Assert.Equal($"text.v3238.{npc}.autre", l.Text));
            Assert.Equal("text.v3238.autre.fin", hub.Choices[^1].Text);
            Assert.Null(hub.Choices[^1].Next);
            // Chaque réponse du nœud mène à une offre, par une réplique du héros à elle (décision de Damien du 15 décembre 2026 : une phrase
            // par offre, plutôt que le nom de la quête), avec les conditions de sa quête ; rien n'est commencé ici.
            foreach (DialogueChoice c in hub.Choices.Take(hub.Choices.Count - 1))
            {
                Assert.Empty(c.Effects);
                Assert.Equal($"text.v3238.{npc}.{c.Next}", c.Text);
                Quest q = book.Quest(d.Node(c.Next!).Choices.SelectMany(x => x.Effects).First(e => e.Kind == EffectKind.StartQuest).Id);
                Assert.Contains(c.Conditions, x => x.Kind == ConditionKind.QuestNotStarted && x.Id == q.Id);
                Assert.All(q.Requires, r => Assert.Contains(c.Conditions, x => x.Kind == r.Kind && x.Id == r.Id && x.Value == r.Value && x.Step == r.Step));
            }
            Assert.Equal(hub.Choices.Count - 1, hub.Lines.Count);
            Assert.True(hub.Choices.Count <= StoryValidator.MaxChoices);
        }
        Assert.Equal("Autre chose à me demander ?", Texts.Get(AutreChoix));
        Assert.Equal("Et le procès de Mâchefer, capitaine ?", Texts.Get("text.v3238.capitaine.v323_offre"));
        Assert.Equal("Toujours. Le poste ne manque jamais d'affaires : choisis celle qui te va.", Texts.Get("text.v3238.capitaine.autre"));
    }

    [Fact]
    public void Le_capitaine_offre_le_proces_apres_un_plus_tard_et_pendant_une_quete_en_cours()
    {
        // Ni la tour silencieuse ni « Sous les pavés » ni le premier contrat : le capitaine commence par la tour de guet.
        var p = new Partie(HeroAt(18, new[] { "fact.met.capitaine", "fact.ch4.chef.livre", "fact.ch4.chef.decide", "fact.ch4.capitaine.chef" },
            new[] { "quest.tour_et_camp" }));
        Assert.Equal("ch4_tour", p.NodeOf("npc.capitaine"));
        p.Talk("npc.capitaine", "ch4_tour", "text.ch4.capitaine.tour.plus_tard");
        Assert.Equal("ch4_tour", p.NodeOf("npc.capitaine"));   // « plus tard » ne pose aucun fait : la tour reste devant
        // « Autre chose ? » : les offres disponibles, sous le nom de leur quête ; le reflet (niveau 25) n'y est pas.
        Near("npc.capitaine", p);
        Assert.Equal(DialogueRefusal.None, p.W.Talk("npc.capitaine", out DialogueView? view));
        view = Pick(p, view!, AutreChoix);
        Assert.Equal(Autre, view.Node);
        Assert.True(Says(view, "text.v3238.capitaine.autre"), view.Text);
        string[] names = view.Options.Select(o => o.Text).ToArray();
        Assert.Equal(new[] { "text.v3238.capitaine.ch4_tour", "text.v3238.capitaine.ch1_contrat", "text.v3238.capitaine.v257_egouts_offre",
            "text.v3238.capitaine.v323_offre", "text.v3238.autre.fin" }, names);
        view = Pick(p, view, "text.v3238.capitaine.v323_offre");
        Assert.Equal("v323_offre", view.Node);
        Pick(p, view, "text.v323.machefer.capitaine.offre.accepter");
        p.Ticks();
        Assert.Equal("geole", p.Step(Proces));
        // Pendant la tour (quête en cours), son attente passe devant, et « Autre chose ? » mène encore aux offres.
        p.Talk("npc.capitaine", "ch4_tour", "text.ch4.capitaine.tour.accepter");
        Assert.True(p.W.Narrative!.IsActive("quest.tour_silencieuse"));
        Assert.Equal("ch4_tour_attente", p.NodeOf("npc.capitaine"));
        Near("npc.capitaine", p);
        Assert.Equal(DialogueRefusal.None, p.W.Talk("npc.capitaine", out view));
        view = Pick(p, view!, AutreChoix);
        Assert.Equal(new[] { "text.v3238.capitaine.ch1_contrat", "text.v3238.capitaine.v257_egouts_offre", "text.v3238.autre.fin" },
            view.Options.Select(o => o.Text).ToArray());
        view = Pick(p, view, "text.v3238.capitaine.v257_egouts_offre");
        Assert.Equal("v257_egouts_offre", view.Node);
        p.W.Narrative.Close();
        // « Ce sera tout. » ferme le dialogue ; les offres restent ouvertes (au niveau 25, le reflet s'y ajoute).
        p.Talk("npc.capitaine", "ch4_tour_attente", AutreChoix, "text.v3238.autre.fin");
        p.Level(25);
        p.Open("zone.vallons");
        foreach (string q in new[] { "quest.premier_contrat", "quest.v257.sous_les_paves", "quest.v257.reflet_de_machefer" })
            Assert.True(p.W.Narrative!.IsOpen(q), q);
    }

    [Fact]
    public void Sans_offre_disponible_autre_chose_dit_rien_et_se_ferme()
    {
        var p = new Partie(HeroAt(18, new[] { "fact.met.capitaine" }, new[] { "quest.tour_et_camp", "quest.premier_contrat", "quest.v257.sous_les_paves" }));
        p.Talk("npc.capitaine", "ch4_tour", "text.ch4.capitaine.tour.accepter");
        Near("npc.capitaine", p);
        Assert.Equal(DialogueRefusal.None, p.W.Talk("npc.capitaine", out DialogueView? view));
        Assert.Equal("ch4_tour_attente", view!.Node);
        view = Pick(p, view, AutreChoix);
        Assert.True(Says(view, "text.v3238.capitaine.rien"), view.Text);
        Assert.Equal(new[] { "text.v3238.autre.fin" }, view.Options.Select(o => o.Text).ToArray());
        Assert.Equal(DialogueRefusal.None, p.W.Choose(view.Options[0].Index, out DialogueView? next, out _));
        Assert.Null(next);
        Assert.Null(p.W.Narrative!.Open);
    }

    /// <summary>
    /// Style (docs/ECRITURE.md) des répliques du héros et des PNJ du nœud : courtes (une ou deux phrases), une question pour le héros, ni mot
    /// interdit ni unité moderne, apostrophes droites et points de suspension d'un seul signe comme le reste des textes ; version des textes.
    /// </summary>
    [Fact]
    public void Repliques_du_noeud_autre_chose_dans_le_style_du_jeu()
    {
        StoryBook book = Story.Value;
        string[] forbidden = { "ok", "super", "cool", "stress", "timing", "bug", "mec", "en fait", "kilomètre", "minute", "seconde" };
        var keys = DialoguesAvecAutreChose.SelectMany(id => book.Dialogue(id).Node(Autre) is DialogueNode n
            ? n.Choices.Select(c => c.Text).Concat(n.Lines.Select(l => l.Text)).Append(n.Text) : Enumerable.Empty<string>()).Append(AutreChoix).Distinct().ToList();
        Assert.Equal(26 + 38, keys.Count);   // 2 communes, 2 par PNJ, 38 répliques du héros (une par offre ; V3.23.27 : la mémoire du Grand Solitaire ; V3.24.2 : la revanche de la bande chez Josse ; V3.24.8 : la quête des Échos chez Ysarn)
        foreach (string key in keys)
        {
            Assert.StartsWith("text.v3238.", key, StringComparison.Ordinal);
            string text = Texts.Get(key);
            Assert.InRange(text.Length, 8, 110);
            Assert.True(text.Count(ch => ch is '.' or '?' or '!') <= 4, key);
            Assert.DoesNotContain("...", text, StringComparison.Ordinal);
            Assert.DoesNotContain("’", text, StringComparison.Ordinal);
            string lower = " " + text.ToLowerInvariant().Replace(",", " ").Replace(".", " ").Replace("?", " ") + " ";
            Assert.All(forbidden, w => Assert.DoesNotContain(" " + w + " ", lower, StringComparison.Ordinal));
            if (key.Count(ch => ch == '.') == 3 && !key.EndsWith(".autre", StringComparison.Ordinal) && !key.EndsWith(".rien", StringComparison.Ordinal)
                && key != "text.v3238.autre.fin")
                Assert.EndsWith(" ?", text, StringComparison.Ordinal);   // réplique du héros : une question
        }
        Assert.Equal("0.75.0-provisoire", Texts.ContentVersion);   // V3.24.3 : 0.71.0 (mode photo et cartes postales)   // V3.23.12 : 0.62.0 (Grand Solitaire vaincu dans la ligne d'état) ; V3.23.8 : 0.61.0 (0.60.0 est pris par la PR #381, V3.23.10)
    }

    /// <summary>Se tient à côté du PNJ sans ouvrir de dialogue (la partie rouvre la zone).</summary>
    private static void Near(string npc, Partie p) => p.View(npc);

    private static DialogueView Pick(Partie p, DialogueView view, string text)
    {
        DialogueOption option = view.Options.FirstOrDefault(o => o.Text == text)
            ?? throw new Xunit.Sdk.XunitException($"réponse « {text} » absente de {view.Node} : {string.Join(", ", view.Options.Select(o => o.Text))}");
        Assert.Equal(DialogueRefusal.None, p.W.Choose(option.Index, out DialogueView? next, out _));
        return next!;
    }

    /// <summary>
    /// Pour chaque dialogue : une entrée d'offre (une condition <c>questNotStarted</c> et une réponse, dans ses nœuds, qui commence cette quête)
    /// est masquée par une entrée placée avant elle qui peut rester vraie indéfiniment (une offre refusée sans fait posé, une quête en cours,
    /// une étape qui ne se règle pas en parlant à ce PNJ, une réplique d'ambiance sans fait qui l'éteint), compatible avec l'offre (pas de
    /// contradiction de quête ni de fait, les quêtes requises comprises), et d'où aucune suite de réponses ne mène au nœud de l'offre. Les
    /// entrées du moment (heure, temps) et des récompenses à choisir passent d'elles-mêmes.
    /// </summary>
    public static List<string> OffresMasquees(StoryBook book)
    {
        var found = new List<string>();
        foreach (Dialogue d in book.Dialogues)
        {
            string? npc = book.Npcs.FirstOrDefault(n => n.Dialogue == d.Id)?.Id;
            for (int i = 0; i < d.Entries.Count; i++)
            {
                DialogueEntry offer = d.Entries[i];
                var quests = offer.Conditions.Where(c => c.Kind == ConditionKind.QuestNotStarted).Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
                if (!Reach(d, offer.Node).SelectMany(n => d.Node(n).Choices).SelectMany(c => c.Effects)
                        .Any(e => e.Kind == EffectKind.StartQuest && quests.Contains(e.Id))) continue;
                HashSet<string> needed = DoneClosure(book, offer.Conditions.Where(c => c.Kind == ConditionKind.QuestDone).Select(c => c.Id).Concat(quests));
                for (int j = 0; j < i; j++)
                {
                    DialogueEntry before = d.Entries[j];
                    if (Contradicts(before.Conditions, offer.Conditions, needed) || !Sticky(book, d, before, npc)) continue;
                    if (!Reach(d, before.Node).Contains(offer.Node)) found.Add($"{d.Id} : l'offre {offer.Node} est masquée par {before.Node}");
                }
            }
        }
        return found;
    }

    private static HashSet<string> Reach(Dialogue d, string start)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var todo = new Stack<string>();
        todo.Push(start);
        while (todo.Count > 0)
        {
            string n = todo.Pop();
            if (!seen.Add(n)) continue;
            foreach (DialogueChoice c in d.Node(n).Choices)
                if (c.Next != null) todo.Push(c.Next);
        }
        return seen;
    }

    /// <summary>Quêtes qui doivent être finies (celles nommées, puis leurs quêtes requises, de proche en proche).</summary>
    private static HashSet<string> DoneClosure(StoryBook book, IEnumerable<string> start)
    {
        var done = new HashSet<string>(StringComparer.Ordinal);
        var todo = new Stack<string>(start);
        while (todo.Count > 0)
        {
            string q = todo.Pop();
            if (!book.HasQuest(q) || !done.Add(q)) continue;
            foreach (StoryCondition r in book.Quest(q).Requires.Where(r => r.Kind == ConditionKind.QuestDone)) todo.Push(r.Id);
        }
        return done;
    }

    private static bool Contradicts(IReadOnlyList<StoryCondition> before, IReadOnlyList<StoryCondition> offer, HashSet<string> needed)
    {
        static bool Started(ConditionKind k) => k is ConditionKind.QuestActive or ConditionKind.QuestAt or ConditionKind.QuestReward;
        // L'entrée d'avant suppose pas finie une quête que l'offre (ou une quête qu'elle requiert) suppose finie.
        if (before.Any(c => (Started(c.Kind) || c.Kind == ConditionKind.QuestNotStarted) && needed.Contains(c.Id))) return true;
        foreach (StoryCondition x in before)
            foreach (StoryCondition y in offer)
            {
                if (x.Id != y.Id) continue;
                if ((x.Kind == ConditionKind.QuestNotStarted && (Started(y.Kind) || y.Kind == ConditionKind.QuestDone))
                    || (y.Kind == ConditionKind.QuestNotStarted && (Started(x.Kind) || x.Kind == ConditionKind.QuestDone))
                    || (x.Kind == ConditionKind.Fact && y.Kind == ConditionKind.NotFact) || (x.Kind == ConditionKind.NotFact && y.Kind == ConditionKind.Fact)
                    || (x.Kind == ConditionKind.QuestDone && Started(y.Kind)) || (y.Kind == ConditionKind.QuestDone && Started(x.Kind))
                    || (x.Kind == ConditionKind.QuestAt && y.Kind == ConditionKind.QuestAt && x.Step != y.Step)) return true;
            }
        return false;
    }

    private static bool Sticky(StoryBook book, Dialogue d, DialogueEntry e, string? npc)
    {
        if (e.Conditions.Any(c => c.Kind is ConditionKind.Phase or ConditionKind.Weather or ConditionKind.QuestReward)) return false;
        // Une étape « parler à ce PNJ » se règle en lui parlant (avant même le choix de l'entrée).
        if (e.Conditions.Any(c => c.Kind == ConditionKind.QuestAt && book.Quest(c.Id).Steps.FirstOrDefault(s => s.Id == c.Step) is { } s
                && s.Objective.Kind == ObjectiveKind.Talk && s.Objective.Id == npc)) return false;
        // Sinon, elle peut rester vraie si l'une des réponses qui ferment le dialogue n'éteint pas l'entrée (fait posé, quête commencée).
        var clears = new HashSet<(EffectKind, string)>(e.Conditions.Where(c => c.Kind == ConditionKind.NotFact).Select(c => (EffectKind.SetFact, c.Id))
            .Concat(e.Conditions.Where(c => c.Kind == ConditionKind.QuestNotStarted).Select(c => (EffectKind.StartQuest, c.Id))));
        return Reach(d, e.Node).SelectMany(n => d.Node(n).Choices).Any(c => c.Next is null && !c.Effects.Any(x => clears.Contains((x.Kind, x.Id))));
    }
}

/// <summary>V3.23.8 : pour les tests qui relisent l'histoire dans une version ancienne en retirant les quêtes récentes.</summary>
public static class V3238TestData
{
    /// <summary>Retire les nœuds « Autre chose à me demander ? » (<c>v3238_autre</c>) et les réponses qui y mènent.</summary>
    public static void WithoutAutreChose(JsonObject root)
    {
        foreach (JsonNode? d in root["data"]!["dialogues"]!.AsArray())
        {
            JsonArray nodes = d!["nodes"]!.AsArray();
            foreach (JsonNode? n in nodes.Where(n => (string?)n!["id"] == "v3238_autre").ToList()) nodes.Remove(n);
            foreach (JsonNode? n in nodes)
            {
                JsonArray choices = n!["choices"]!.AsArray();
                foreach (JsonNode? c in choices.Where(c => c!["next"] is JsonValue v && (string?)v == "v3238_autre").ToList()) choices.Remove(c);
            }
        }
    }
}
