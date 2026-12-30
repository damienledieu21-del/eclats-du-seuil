using System.Text.RegularExpressions;
using EdS.Runtime;

namespace EdS.Data.Tests;

/// <summary>
/// V3.26.4 (essai dans Unity du 29 décembre 2026) : les noms de la place bondée (<see cref="NameBoard"/>) et la vitrine de la mercerie. Règle pure et
/// branchement lu dans les scripts ; rien n'est vu à l'écran ici.
/// </summary>
[Trait("Category", "Runtime")]
public class V3264PlaceTests
{
    private const float Frame = 1f / 60f;

    private sealed record Tag(string Key, double X, double Y, double Distance, NameRole Role = NameRole.Person, double Off = 0.5, double W = 160, double H = 28, string? Text = null,
        double WorldX = double.NaN, double WorldZ = double.NaN);

    private static string Script(string name) => File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", name));

    private static void Once(NameBoard b, NameMode mode, IReadOnlyList<Tag> tags, string? talkTo = null, string? speaker = null, float seconds = Frame, Func<int, double, bool>? blocked = null)
    {
        b.Begin();
        foreach (Tag t in tags) b.Add(t.Key, t.Text ?? t.Key, t.X, t.Y, t.W, t.H, t.Distance, t.Role, t.Off, t.WorldX, t.WorldZ);
        b.Solve(mode, talkTo, speaker, seconds, blocked);
        NeverTouching(b, tags);
    }

    /// <summary>La promesse : deux noms dessinés, même en fondu, ne se touchent jamais.</summary>
    private static void NeverTouching(NameBoard b, IReadOnlyList<Tag> tags)
    {
        for (int i = 0; i < tags.Count; i++)
        {
            Assert.InRange(b.Opacity(i), 0f, 1f);
            for (int j = i + 1; j < tags.Count; j++)
                if (b.Opacity(i) > 0f && b.Opacity(j) > 0f)
                    Assert.False(Math.Abs(tags[i].X - tags[j].X) * 2 < tags[i].W + tags[j].W
                        && Math.Abs(tags[i].Y + b.OffsetY(i) - tags[j].Y - b.OffsetY(j)) * 2 < tags[i].H + tags[j].H, tags[i].Key + " sur " + tags[j].Key);
        }
    }

    private static string[] Settled(NameBoard b, NameMode mode, IReadOnlyList<Tag> tags, string? talkTo = null, string? speaker = null)
    {
        for (int i = 0; i < 40; i++) Once(b, mode, tags, talkTo, speaker);
        for (int i = 0; i < tags.Count; i++) Assert.True(b.Opacity(i) is 0f or 1f, tags[i].Key + " à moitié");   // bien lisible, ou absent
        return tags.Where((_, i) => b.Opacity(i) == 1f).Select(t => t.Key).ToArray();
    }

    /// <summary>Les noces : six personnes serrées, presque au même endroit de l'écran.</summary>
    private static readonly Tag[] Crowd =
    {
        new("rosalie", 900, 400, 3.1), new("aldric", 930, 410, 2.6), new("anselme", 960, 395, 5.0, Off: 0.05), new("colombe", 990, 405, 3.9), new("firmin", 940, 430, 6.5),
        new("place", 950, 420, 3.0, NameRole.Place),
    };

    [Fact]
    public void Place_bondee_un_seul_nom_celui_a_qui_l_on_peut_parler()
    {
        Assert.Equal(new[] { "colombe" }, Settled(new NameBoard(), NameMode.Discreet, Crowd, talkTo: "colombe"));   // celle à qui F parlerait
        Assert.Equal(new[] { "anselme" }, Settled(new NameBoard(), NameMode.Discreet, Crowd));                      // sinon celui que l'on regarde
        Assert.Equal(new[] { "aldric" }, Settled(new NameBoard(), NameMode.Discreet, Crowd.Where(t => t.Key != "anselme").ToArray()));   // sinon le plus proche
        Assert.Empty(Settled(new NameBoard(), NameMode.Discreet, new[] { new Tag("loin", 0, 0, 9), new Tag("tres_loin", 500, 0, 15, Off: 0) }));
        // Un compagnon marche toujours près du héros : il ne prend pas la place des autres, sauf si on le regarde.
        var walk = new[] { new Tag("lison", 800, 400, 1.2, NameRole.Ally), new Tag("firmin", 840, 400, 3) };
        Assert.Equal(new[] { "firmin" }, Settled(new NameBoard(), NameMode.Discreet, walk));
        Assert.Empty(Settled(new NameBoard(), NameMode.Discreet, walk.Take(1).ToArray()));
        Assert.Equal(new[] { "lison" }, Settled(new NameBoard(), NameMode.Discreet, new[] { walk[0] with { Off = 0.02 } }));
    }

    [Fact]
    public void Ceux_qui_importent_restent_tous_decales_s_il_le_faut()
    {
        Tag[] tags = Crowd.Concat(new[]
        {
            new Tag("odile", 945, 400, 20, NameRole.Quest), new Tag("lison", 950, 402, 2, NameRole.Danger, H: 48), new Tag("loup", 940, 398, 8, NameRole.Enemy, H: 48),
            new Tag("chef", 955, 404, 9, NameRole.Target, H: 48),
        }).ToArray();
        var b = new NameBoard();
        Assert.Equal(new[] { "anselme", "chef", "lison", "loup", "odile" }, Settled(b, NameMode.Discreet, tags).OrderBy(k => k, StringComparer.Ordinal));
        Assert.Equal(0, b.OffsetY(9));   // la cible garde sa place, les autres s'écartent
        Assert.Equal(new[] { "chef", "lison", "loup", "rosalie" }, Settled(new NameBoard(), NameMode.Dialogue, tags, speaker: "rosalie").OrderBy(k => k, StringComparer.Ordinal));
        Assert.Empty(Settled(new NameBoard(), NameMode.Silent, tags));
    }

    [Fact]
    public void Alt_montre_tout_tout_de_suite_sans_recouvrement()
    {
        var b = new NameBoard();
        Settled(b, NameMode.Discreet, Crowd);
        Once(b, NameMode.All, Crowd, seconds: 0f);   // même en pause, dès cette image
        Assert.All(Enumerable.Range(0, Crowd.Length), i => Assert.Equal(1f, b.Opacity(i)));
        Assert.True(Enumerable.Range(0, Crowd.Length).Select(b.OffsetY).Distinct().Count() > 3);
        Assert.All(Enumerable.Range(0, Crowd.Length), i => Assert.InRange(b.OffsetY(i), -200, NameBoard.MostDown));
        // Alt relâché : un seul nom, les autres s'effacent en un instant.
        for (float t = 0; t < NameBoard.FadeOut + 2 * Frame; t += Frame) Once(b, NameMode.Discreet, Crowd);
        Assert.Equal(1, Enumerable.Range(0, Crowd.Length).Count(i => b.Opacity(i) > 0f));
        // Huit loups serrés : chacun son nom et sa vie.
        Tag[] pack = Enumerable.Range(0, 8).Select(i => new Tag("loup" + i, 400 + 20 * (i % 4), 600 + 10 * (i / 4), 5 + i, NameRole.Enemy, W: 132, H: 48, Text: "Loup")).ToArray();
        Assert.Equal(8, Settled(new NameBoard(), NameMode.All, pack).Length);
    }

    [Fact]
    public void Un_nom_decale_ne_va_ni_sur_un_panneau_ni_hors_de_portee()
    {
        var b = new NameBoard();
        var two = new[] { new Tag("a", 0, 0, 1), new Tag("b", 0, 0, 2) };
        Once(b, NameMode.All, two, blocked: (_, dy) => dy < 0);   // rien au-dessus : il descend
        Assert.True(b.OffsetY(1) > 0 && b.Opacity(1) == 1f);
        for (int i = 0; i < 20; i++) Once(b, NameMode.All, two, blocked: (_, dy) => dy != 0);   // aucune place : absent plutôt que dessus
        Assert.Equal((1f, 0f), (b.Opacity(0), b.Opacity(1)));
        Tag[] many = Enumerable.Range(0, 60).Select(i => new Tag("n" + i, 0, 0, i)).ToArray();
        Once(b, NameMode.All, many);
        Assert.InRange(Enumerable.Range(0, 60).Count(i => b.Opacity(i) > 0f), 15, 30);
        Assert.All(Enumerable.Range(0, 60), i => Assert.InRange(b.OffsetY(i), -NameBoard.MostUp, NameBoard.MostDown));
    }

    [Fact]
    public void Une_seule_etiquette_par_personne_et_des_entrees_abimees_sans_effet()
    {
        var b = new NameBoard();
        Tag[] tags =
        {
            new("maelle", 0, 0, 3, Text: "Maëlle"), new("maelle", 0, 200, 2, NameRole.Quest, Text: "Maëlle"),
            new("v1", 400, 0, 3, Text: "Villageois", WorldX: 10, WorldZ: 10), new("v2", 400, 200, 4, Text: "Villageois", WorldX: 11, WorldZ: 10),
            new("v3", 800, 0, 3, Text: "Villageois", WorldX: 30, WorldZ: 10), new("vide", 1200, 0, 3, Text: ""),
        };
        Assert.Equal(new[] { false, true, true, false, true, false }, Shown());
        bool[] Shown()
        {
            Once(b, NameMode.All, tags);
            return Enumerable.Range(0, tags.Length).Select(i => b.Opacity(i) == 1f).ToArray();
        }
        b.Begin();
        int lost = b.Add(null, "Perdu", 0, 0, -1, double.NaN, double.NaN, NameRole.Person);
        b.Solve(NameMode.Discreet, null, null, float.NaN);
        Assert.Equal(0f, b.Opacity(lost));
        Assert.Equal((0f, 0.0, 0f), (b.Opacity(-1), b.OffsetY(99), b.Opacity(99)));
    }

    [Fact]
    public void Deux_danseurs_a_la_meme_distance_ne_font_pas_clignoter_leurs_noms()
    {
        var b = new NameBoard();
        int changes = 0;
        string? last = null;
        for (int f = 0; f < 1200; f++)
        {
            double sway = 0.4 * Math.Sin(f * 0.1);
            Once(b, NameMode.Discreet, new[] { new Tag("rosalie", 500, 300, 2.5 + sway), new Tag("aldric", 520, 305, 2.5 - sway) });
            if (b.Focus != last) changes++;
            last = b.Focus;
        }
        Assert.Equal(1, changes);
        Once(b, NameMode.Discreet, new[] { new Tag("rosalie", 500, 300, 3.9), new Tag("aldric", 520, 305, 1) });
        Assert.Equal("aldric", b.Focus);   // nettement plus proche : il prend la place
        Assert.Equal(0f, b.Opacity(1));    // … une fois l'autre nom parti
        Assert.InRange(b.Opacity(0), 0.5f, 0.99f);
    }

    [Fact]
    public void Deux_loups_cote_a_cote_gardent_leur_place_et_aucun_ennemi_ne_perd_son_nom()
    {
        var b = new NameBoard();
        int swaps = 0;
        bool? first = null;
        for (int f = 0; f < 600; f++)
        {
            double sway = 0.3 * Math.Sin(f * 0.4);
            Once(b, NameMode.Discreet, new[] { new Tag("loup a", 500, 300, 5 + sway, NameRole.Enemy), new Tag("loup b", 505, 302, 5 - sway, NameRole.Enemy) });
            bool above = b.OffsetY(0) < b.OffsetY(1);
            if (first is bool was && was != above) swaps++;
            first = above;
        }
        Assert.Equal(0, swaps);
        // Aucune place nulle part : un ennemi reste à la sienne, une personne s'efface.
        b = new NameBoard();
        Once(b, NameMode.All, new[] { new Tag("loup", 500, 300, 5, NameRole.Enemy), new Tag("firmin", 100, 300, 2) }, blocked: (i, dy) => true);
        Assert.Equal((1f, 0.0, 0f), (b.Opacity(0), b.OffsetY(0), b.Opacity(1)));
    }

    [Fact]
    public void Un_compagnon_au_milieu_de_l_ecran_ne_prend_pas_la_place_d_une_personne_proche()
    {
        var b = new NameBoard();
        Once(b, NameMode.Discreet, new[] { new Tag("lison", 500, 300, 3, NameRole.Ally, 0.0), new Tag("firmin", 700, 300, 1.5) });
        Assert.Equal("firmin", b.Focus);
        Once(b, NameMode.Discreet, new[] { new Tag("lison", 500, 300, 3, NameRole.Ally, 0.0) }, seconds: 1f);
        Assert.Equal("lison", b.Focus);
    }

    [Fact]
    public void Foule_au_hasard_jamais_deux_noms_qui_se_touchent_ni_un_nom_a_moitie_qui_dure()
    {
        var random = new Random(3264);
        var b = new NameBoard();
        double[] x = new double[25], y = new double[25], half = new double[25];
        for (int i = 0; i < 25; i++) (x[i], y[i]) = (random.NextDouble() * 900, random.NextDouble() * 300);
        NameMode mode = NameMode.Discreet;
        string? talk = null;
        for (int f = 0; f < 3000; f++)
        {
            if (f % 90 == 0) mode = (NameMode)random.Next(4);
            if (f % 40 == 0) talk = random.Next(2) == 0 ? "n" + random.Next(25) : null;
            var tags = new List<Tag>();
            for (int i = 0; i < 25; i++)
            {
                (x[i], y[i]) = (x[i] + random.NextDouble() * 4 - 2, y[i] + random.NextDouble() * 4 - 2);
                tags.Add(new Tag("n" + i, x[i], y[i], Math.Abs(450 - x[i]) / 60 + 1, (NameRole)(i % 6), (x[i] - 450) / 1080, 100 + 4 * i, i % 2 == 0 ? 28 : 48));
            }
            Once(b, mode, tags, talk, "n3");
            for (int i = 0; i < 25; i++)
            {
                half[i] = b.Opacity(i) is > 0f and < 1f ? half[i] + Frame : 0;
                Assert.True(half[i] < 1.0, "n" + i + " reste à moitié effacé");
            }
        }
    }

    [Fact]
    public void Rien_d_alloue_une_fois_en_route()
    {
        var b = new NameBoard();
        string[] keys = Enumerable.Range(0, 30).Select(i => "k" + i).ToArray();
        float sum = 0;
        void Image(int f)
        {
            b.Begin();
            for (int i = 0; i < keys.Length; i++)
                if ((i + f / 50) % 7 != 0) b.Add(keys[i], keys[i], 30 * i + f % 40, 300, 120, 28, i, NameRole.Person, i * 0.02);
            b.Solve(f / 30 % 2 == 0 ? NameMode.All : NameMode.Discreet, null, null, Frame);
            sum += b.Opacity(0);
        }
        for (int f = 0; f < 800; f++) Image(f);
        // Un ramassage pendant la mesure (d'autres tests tournent à côté) compte le reste du bloc du fil, environ 8 Ko : vu une fois en CI le 30 décembre 2026.
        // Ce que l'image allouerait vraiment se verrait à chaque essai.
        long least = long.MaxValue;
        for (int attempt = 0; attempt < 5 && least != 0; attempt++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int f = 0; f < 800; f++) Image(f);
            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
        }
        Assert.Equal(0, least);
        Assert.True(sum > 0);
    }

    [Fact]
    public void Roles_et_modes_lus_sur_la_situation()
    {
        Assert.Equal(NameRole.Target, NameBoard.RoleOf(true, false, 100, 100));
        Assert.Equal(NameRole.Enemy, NameBoard.RoleOf(false, true, 1, 100));
        Assert.Equal(NameRole.Danger, NameBoard.RoleOf(false, false, 50, 100));
        Assert.Equal(NameRole.Ally, NameBoard.RoleOf(false, false, 51, 100));   // une égratignure reste dans son panneau
        Assert.Equal(NameRole.Ally, NameBoard.RoleOf(false, false, null, null));
        Assert.Equal(NameMode.Silent, NameBoard.ModeOf(true, "x", 1f));
        Assert.Equal(NameMode.Dialogue, NameBoard.ModeOf(false, "x", 1f));
        Assert.Equal(NameMode.All, NameBoard.ModeOf(false, null, 1f));
        Assert.Equal(NameMode.Discreet, NameBoard.ModeOf(false, null, 0.99f));
    }

    [Fact]
    public void Tous_les_noms_du_jeu_passent_par_la_regle()
    {
        string hud = Script("HudView.cs"), game = Script("EdsGame.cs");
        Assert.Contains("_names.Solve(NameBoard.ModeOf(Presence.Staged, Speaker, Presence[HudElement.Names]), TalkTo, Speaker, deltaTime, _nameBlocked);", hud, StringComparison.Ordinal);
        Assert.Contains("_names.Begin();", hud, StringComparison.Ordinal);
        Assert.Contains("_hud.TalkTo = _adventure?.NpcToShow(_companionPrompt.Shown)?.Id;", game, StringComparison.Ordinal);
        // Un nom ne se dessine que dans Names, à la fin de l'image.
        Assert.Equal(2, Regex.Matches(hud, @"\bDrawLabel\(").Count);
        Assert.Equal(2, Regex.Matches(hud, @"\bDrawPlate\(").Count);
        foreach (string file in new[] { "WorldMarkers.cs", "StageFiguresView.cs", "SpaceView.Residents.cs", "EdsGame.cs" })
            Assert.Matches(@"hud\.Label\(.*(NameRole\.| role, )", Script(file));
    }

    // --- La vitrine de la mercerie ----------------------------------------------------------------------------------------------------------

    [Fact]
    public void La_vitrine_s_allume_au_souper_et_le_shader_la_lit_comme_l_apercu()
    {
        Assert.Equal(4, FacadeLooks.Windows["mercerie_vallons"]);
        string atelier = Path.Combine(Lot93UnityPackageTests.Root, "scripts", "atelier", "facades");
        string cells = File.ReadAllText(Path.Combine(atelier, "ajouts.py")), masks = File.ReadAllText(Path.Combine(atelier, "masques.py"));
        // Le rang écrit dans ses cases : allumée au souper, éteinte au cœur de la nuit.
        Match cell = Regex.Match(cells, @"CASE = \((\d+), (\d+), (\d+), (\d+)\)");
        int u = (int.Parse(cell.Groups[1].Value) + int.Parse(cell.Groups[3].Value)) / 8, v = (int.Parse(cell.Groups[2].Value) + int.Parse(cell.Groups[4].Value)) / 8;
        var (w, h, _, pixels) = V3263FacadesTests.Png(Path.Combine(Lot93UnityPackageTests.Root, "unity", FacadeLooks.AssetFolder, "mercerie_vallons_matieres.png"));
        double rank = pixels[(h - 1 - (h / 2 + v)) * w + u] / 255.0;
        Assert.InRange(rank, FacadeLooks.LitShare(3 * 60) + 0.05, FacadeLooks.LitShare(20 * 60) - 0.05);
        Assert.Equal(15, pixels[(h - 1 - v) * w + u] & 15);   // ni grain de bois ni grain de pierre sur les étoffes
        Assert.Contains("return max(masque.r - 0.5h, 0.0h) * step(masque.g, 0.1h) * 1.8h;", Script("Facade.hlsl"), StringComparison.Ordinal);
        Assert.Contains("(min(masque.r, 0.5h) * 0.9h + FacadeVitrine(masque))", Script("Facade.shader"), StringComparison.Ordinal);
        Assert.Contains("vitrine = np.maximum(masque[..., 0] - 0.5, 0) * (masque[..., 1] <= 0.1) * 1.8", File.ReadAllText(Path.Combine(atelier, "apercu.py")), StringComparison.Ordinal);
        // Les faces ajoutées ne comptent pas dans les masques ; chaque bâtiment bouché a les siens.
        Assert.Contains("donnees[cle][:livres]", masks, StringComparison.Ordinal);
        string list = cells[cells.IndexOf("LIVRES = {", StringComparison.Ordinal)..cells.IndexOf('}')];
        MatchCollection mended = Regex.Matches(list, "\"([a-z0-9_]+)\": ");
        Assert.Equal(8, mended.Count);
        Assert.All(mended, m => Assert.True(FacadeLooks.Has(m.Groups[1].Value), m.Groups[1].Value));
    }
}
