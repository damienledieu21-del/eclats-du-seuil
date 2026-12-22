using System.Text.Json.Nodes;
using EdS.Data.Json;
using EdS.Runtime;
using EdS.World;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>
/// Essai joué du 21 décembre 2026 (docs/ESSAI_JOUE_2026-12-21.md), partie interface : les cadres suivent leur texte (indication d'action, lieu
/// sous la petite carte, annonces), la course héroïque a son panneau, rien ne se dessine derrière la barre de compétences.
/// </summary>
[Trait("Category", "World")]
public sealed class Essai2112InterfaceTests
{
    private static IEnumerable<(string Name, HudLayoutV21 L)> Layouts()
    {
        foreach (bool companion in new[] { false, true })
        {
            foreach (float w in new[] { 1920f, 1728f, 2520f, 1440f })
            {
                var pc = new HudLayoutV21();
                pc.Update(w, 1080f, UiInsets.None, false, HudMode.Adventure, true, companion);
                yield return ($"PC {w}, compagnon {companion}", pc);
            }
            foreach (float w in new[] { 2220f, 1920f, 2400f, 1440f })
                foreach (UiInsets safe in new[] { UiInsets.None, new UiInsets(90f, 20f, 60f, 40f) })
                {
                    var phone = new HudLayoutV21();
                    phone.Update(w, 1080f, safe, true, HudMode.Adventure, true, companion);
                    yield return ($"téléphone {w}, encoche {safe.Left}, compagnon {companion}", phone);
                }
        }
    }

    /// <summary>Lignes d'un texte coupé aux espaces dans <paramref name="width"/>, chaque lettre comptée à la largeur de <see cref="HudPlates.Letter"/>.</summary>
    private static List<string> Wrap(string text, float size, float width)
    {
        var lines = new List<string> { "" };
        foreach (string word in text.Split(' '))
        {
            string longer = lines[^1].Length == 0 ? word : lines[^1] + " " + word;
            if (HudPlates.WidthOf(longer.Length, size) <= width + 0.01f) lines[^1] = longer;
            else lines.Add(word);
        }
        return lines;
    }

    private static void Holds(string where, PlateFit fit, float width, float padding)
    {
        List<string> lines = Wrap(fit.Text, fit.Size, width - 2f * padding);
        Assert.True(lines.Count <= fit.Lines, $"{where} : « {fit.Text} » sur {lines.Count} lignes, {fit.Lines} prévue(s)");
        Assert.All(lines, l => Assert.True(HudPlates.WidthOf(l.Length, fit.Size) <= width - 2f * padding + 0.05f, $"{where} : « {l} » déborde"));
    }

    private static readonly string[] TextKeys = JsonNode.Parse(File.ReadAllText(StoryJsonReader.TextsPathIn(ScenarioTestData.DataDirectory)))!["data"]!["entries"]!
        .AsObject().Select(e => e.Key).ToArray();

    /// <summary>Les indications de l'essai, et tous les textes d'indication et d'indice du jeu, leurs arguments remplis largement.</summary>
    private static IEnumerable<string> Hints()
    {
        yield return "F : parler à Maître Eudes, le prévôt du marché";
        yield return "La pierre de l'Héroïque dort : son dernier gardien n'a jamais été vaincu";
        yield return "F : lancer l'Héroïque (Pièges réveillés + Noir complet)";
        yield return "Au-dessus du grondement de la chute, quand le vent tourne, une note claire, toute seule, sans clocher autour.";
        foreach (string key in TextKeys.Where(k => k.EndsWith("_hint", StringComparison.Ordinal) || k.EndsWith(".clue", StringComparison.Ordinal) || k.EndsWith(".hint", StringComparison.Ordinal))
                     .Where(k => Texts.Get(k).Length <= 130))   // au-delà : un texte d'écran (l'aide de la troupe), jamais une indication
            yield return string.Format(Texts.Get(key), "Maître Eudes, le prévôt du marché", "Bourg d'Aube", "3");
    }

    [Fact]
    public void Cadre_de_l_indication_a_la_largeur_du_texte_puis_sur_deux_lignes()
    {
        Assert.True(Hints().Count() > 60, $"{Hints().Count()} indications seulement");
        foreach ((string name, HudLayoutV21 l) in Layouts())
        {
            float pad = HudLayoutV21.PlatePadding * l.Unit;
            foreach (string hint in Hints())
            {
                UiBox box = l.PromptFor(hint, out PlateFit fit);
                string where = $"{name}, « {hint} »";
                Assert.True(box.Inside(l[HudPart.PromptWide]) || box.Inside(l[HudPart.Prompt]) || fit.Lines == 1 && box.X >= l[HudPart.PromptWide].X - 0.1f && box.Right <= l[HudPart.PromptWide].Right + 0.1f, $"{where} : {box}");
                Assert.True(box.Inside(l.Safe), where);
                Assert.True(HudPlates.HeightOf(fit, 0f) <= box.H, $"{where} : {fit.Lines} ligne(s) de {fit.Size} dans {box.H}");
                Holds(where, fit, box.W, pad);
                for (int s = 0; s < 7; s++) Assert.False(box.Overlaps(l.Skill(s)), $"{where} : sur la compétence {s}");
                Assert.False(box.Overlaps(l[HudPart.Toasts]), $"{where} : sur les annonces");
                Assert.Equal(hint, fit.Text);   // aucun texte du jeu n'est coupé
            }
        }
        // PC 16:9 : l'invite du prévôt sur une ligne, à sa taille ; le tintement de la cloche sur deux.
        var pc = new HudLayoutV21();
        pc.Update(1920f, 1080f, UiInsets.None, false, HudMode.Adventure);
        UiBox talk = pc.PromptFor(Hints().First(), out PlateFit one);
        Assert.Equal((1, 24f, 64f), (one.Lines, one.Size, talk.H));
        Assert.True(talk.W > pc[HudPart.Prompt].W, "plus large que l'ancien cadre fixe");
        Assert.Equal(960f, talk.CenterX, 2);
        UiBox bell = pc.PromptFor(Hints().ElementAt(3), out PlateFit two);
        Assert.Equal((2, 24f), (two.Lines, two.Size));
        Assert.Equal(pc[HudPart.Prompt].Bottom, bell.Bottom, 2);
        // Texte court ou vide : le cadre ne tombe pas sous sa largeur minimale.
        Assert.Equal(pc[HudPart.Prompt].W * 0.6f, pc.PromptFor("F", out _).W, 2);
        Assert.Equal(pc[HudPart.Prompt].W * 0.6f, pc.PromptFor(null, out _).W, 2);
    }

    [Fact]
    public void Ajustement_d_un_cadre_frontieres_et_refus()
    {
        // 100 de place, police 10 : 4,4 par lettre, 22 lettres sur une ligne.
        Assert.Equal(1, HudPlates.Fit(new string('a', 22), 10f, 0f, 100f, 0f).Lines);
        PlateFit wrapped = HudPlates.Fit("aaaaaaaaaa bbbbbbbbbb cc", 10f, 0f, 100f, 0f);
        Assert.Equal((2, 10f), (wrapped.Lines, wrapped.Size));
        Assert.True(wrapped.Width < 100f, "le cadre à deux lignes se serre aussi");
        // Trop long : plus petit, puis coupé, jamais sous 70 % de la taille.
        PlateFit small = HudPlates.Fit(string.Join(" ", Enumerable.Repeat("abcd", 10)), 10f, 0f, 100f, 0f);
        Assert.True(small.Size < 10f && small.Size >= 7f && small.Lines == 2);
        Holds("rétréci", small, small.Width, 0f);
        PlateFit cut = HudPlates.Fit(string.Join(" ", Enumerable.Repeat("abcd", 60)), 10f, 0f, 100f, 0f);
        Assert.Equal(7f, cut.Size, 3);
        Assert.EndsWith("…", cut.Text, StringComparison.Ordinal);
        Holds("coupé", cut, cut.Width, 0f);
        PlateFit single = HudPlates.Fit(new string('a', 200), 10f, 0f, 100f, 0f, 1);
        Assert.Equal(1, single.Lines);
        Holds("une ligne", single, single.Width, 0f);
        // Un seul mot plus long que la ligne : jamais d'exception.
        Assert.EndsWith("…", HudPlates.Fit(new string('a', 400), 10f, 0f, 100f, 0f).Text, StringComparison.Ordinal);
        Assert.Equal((0f, 1, ""), (HudPlates.Fit(null, 10f, 0f, 100f, 0f).Width, HudPlates.Fit(null, 10f, 0f, 100f, 0f).Lines, HudPlates.Fit(null, 10f, 0f, 100f, 0f).Text));
        Assert.Throws<ArgumentOutOfRangeException>(() => HudPlates.Fit("a", 0f, 0f, 100f, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => HudPlates.Fit("a", 10f, 0f, 20f, 10f));
        Assert.Throws<ArgumentOutOfRangeException>(() => HudPlates.Fit("a", 10f, 101f, 100f, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => HudPlates.Fit("a", 10f, 0f, 100f, 0f, 3));
        // Aucune allocation pour un texte qui tient (l'indication peut changer à chaque image).
        HudPlates.Fit("F : ouvrir", 24f, 10f, 900f, 14f);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) HudPlates.Fit("F : ouvrir", 24f, 10f, 900f, 14f);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void Plaque_du_lieu_tous_les_lieux_du_jeu_tiennent()
    {
        string[] names = V321DonjonsTests.Linked.SelectMany(z => z.Places).Select(p => PlaceLevels.Label(Texts.Get("text.ui.place_level"), p.Name, 22)).Distinct().ToArray();
        Assert.Contains("Forêt des Loups profonde · niveau 22+", names);
        foreach ((string name, HudLayoutV21 l) in Layouts())
            foreach (string place in names)
            {
                UiBox box = l.PlaceFor(place, out PlateFit fit);
                Assert.True(box.Inside(l.Safe), $"{name}, « {place} » : {box}");
                Assert.False(box.Overlaps(l[HudPart.Quests]), $"{name}, « {place} » : sur la quête");
                Assert.Equal(l[HudPart.MiniMap].Bottom, box.Bottom, 2);
                Assert.True(HudPlates.HeightOf(fit, 0f) <= box.H + 0.01f, $"{name}, « {place} »");
                Holds($"{name}, « {place} »", fit, box.W, HudLayoutV21.PlatePadding * 0.6f * l.Unit);
                Assert.Equal(place, fit.Text);
            }
        // Un nom court garde la largeur de la carte.
        var pc = new HudLayoutV21();
        Assert.Equal(pc[HudPart.MiniMap].W, pc.PlaceFor("Bourg", out _).W, 2);
    }

    [Fact]
    public void Annonces_un_fond_a_la_largeur_du_texte_lisible_sur_la_neige()
    {
        foreach ((string name, HudLayoutV21 l) in Layouts())
        {
            UiBox area = l[HudPart.Toasts];
            float size = Math.Min(l.Font(HudFont.Meta), area.H / HudLayoutV21.ToastLines * 0.8f);
            UiBox previous = default;
            for (int i = 0; i < HudLayoutV21.ToastLines; i++)
            {
                UiBox box = l.ToastFor("Cloche de la Couronne des Vents sonnée : 1 sur 7", size, i);
                Assert.True(box.Inside(area), $"{name}, ligne {i} : {box} dans {area}");
                Assert.False(box.Overlaps(previous), $"{name}, ligne {i}");
                previous = box;
            }
            Assert.True(l.ToastFor("+150 points", size, 0).W < l.ToastFor("Pièces reçues : 2 argent 50 cuivre", size, 0).W);
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => new HudLayoutV21().ToastFor("a", 24f, HudLayoutV21.ToastLines));
        // Contraste du texte (1 ; 0,95 ; 0,8) sur le fond posé sur de la neige (0,92), mélange fait en espace linéaire : 4,5 au moins.
        static double Lin(double c) => c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        static double Lum(double r, double g, double b) => 0.2126 * r + 0.7152 * g + 0.0722 * b;
        double back = HudPlates.BackAlpha * Lum(Lin(0.02), Lin(0.03), Lin(0.04)) + (1 - HudPlates.BackAlpha) * Lin(0.92);
        double contrast = (Lum(Lin(1), Lin(0.95), Lin(0.8)) + 0.05) / (back + 0.05);
        Assert.True(contrast >= 4.5, $"contraste {contrast:0.0}");
    }

    [Fact]
    public void Rien_derriere_la_barre_de_competences_ni_l_indication()
    {
        foreach ((string name, HudLayoutV21 l) in Layouts())
        {
            for (int s = 0; s < 7; s++) Assert.True(l.CoversBottom(l.Skill(s).CenterX - 5f, l.Skill(s).CenterY - 5f, 10f, 10f), $"{name} : compétence {s}");
            // Entre deux cases (la bulle « … » de la capture passait par là), et sous la barre.
            Assert.True(l.CoversBottom((l.Skill(0).Right + l.Skill(1).X) / 2f, l.Skill(0).CenterY, 1f, 1f), name);
            Assert.True(l.CoversBottom(l.Skill(0).CenterX, l.CanvasHeight - 2f, 1f, 1f), name);
            Assert.False(l.CoversBottom(l.Safe.CenterX, l.Safe.CenterY - 60f, 10f, 10f), name);
            // PC : l'ultime est dans la rangée. Téléphone : au-dessus d'elle ; les vides à sa gauche et à sa droite restent libres.
            Assert.Equal(l.Phone, !l.UltimateBox.IsEmpty);
            if (l.Phone)
            {
                Assert.False(l.CoversBottom(l.SkillBar.X, l.Skill(6).CenterY, 10f, 10f), $"{name} : vide à gauche de l'ultime");
                Assert.False(l.CoversBottom(l.SkillBar.Right - 10f, l.Skill(6).CenterY, 10f, 10f), $"{name} : vide à droite de l'ultime");
            }
            // L'indication : seulement quand elle est affichée.
            UiBox p = l[HudPart.Prompt];
            Assert.False(l.CoversBottom(p.CenterX, p.Y + 1f, 1f, 1f), name);
            l.ShownNotes(p, default, false);
            Assert.True(l.CoversBottom(p.CenterX, p.Y + 1f, 1f, 1f), name);
            // Les annonces, de même.
            UiBox t = l[HudPart.Toasts];
            Assert.False(l.CoversToasts(t.CenterX, t.CenterY, 1f, 1f));
            l.ShownNotes(default, t, false);
            Assert.True(l.CoversToasts(t.CenterX, t.CenterY, 1f, 1f));
        }
        string hud = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "HudView.cs"));
        Assert.Equal(2, hud.Split("_layout.CoversBottom(").Length - 1);   // les plaques des combattants, et les noms et bulles
    }

    [Fact]
    public void Course_heroique_un_panneau_a_elle_sous_les_quetes()
    {
        foreach ((string name, HudLayoutV21 l) in Layouts())
        {
            UiBox h = l[HudPart.Heroic];
            Assert.Equal(l.Phone, h.IsEmpty);   // téléphone : la ligne courte, dans celle de l'état du monde
            if (l.Phone) continue;
            Assert.True(h.Inside(l.Safe), name);
            foreach (HudPart p in new[] { HudPart.Quests, HudPart.MiniMap, HudPart.WorldState, HudPart.Toasts, HudPart.Compass, HudPart.Target, HudPart.Prompt, HudPart.PromptWide, HudPart.Group })
                Assert.False(h.Overlaps(l[p]), $"{name} : sur {p}");
            for (int s = 0; s < 7; s++) Assert.False(h.Overlaps(l.Skill(s)), name);
            // Les noms de la scène l'évitent, seulement quand il est affiché.
            Assert.False(l.CoversPanels(h.CenterX, h.CenterY, 1f, 1f), name);
            l.ShownNotes(default, default, true);
            Assert.True(l.CoversPanels(h.CenterX, h.CenterY, 1f, 1f), name);
            // Chaque ligne tient à la taille des autres textes du HUD.
            float room = h.W - 24f * l.Unit;
            Assert.True(HudPlates.WidthOf("Héroïque · 59 min 59 s".Length, l.Font(HudFont.Essential)) <= room, name);
            Assert.True(HudPlates.WidthOf("bronze avant 25 min 00 s".Length, l.Font(HudFont.Meta)) <= room, name);
            string longest = V321DonjonsTests.Book.Heroic!.Rules.SelectMany(a => V321DonjonsTests.Book.Heroic.Rules.Where(b => b != a)
                .Select(b => Texts.Get(a.Name) + " + " + Texts.Get(b.Name))).OrderByDescending(s => s.Length).First();
            Assert.True(HudPlates.WidthOf(longest.Length, l.Font(HudFont.Meta)) <= room, $"{name} : « {longest} »");
        }
        var run = new HeroicRunView("Héroïque · 12 s", "or avant 5 min 00 s", "Pièges réveillés + Noir complet");
        Assert.Equal("Héroïque · 12 s · or avant 5 min 00 s", run.Line);
    }
}
