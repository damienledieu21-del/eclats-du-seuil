using System.Text.Json;
using EdS.Runtime;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23.4 : les trois défauts d'affichage vus en jeu le 14 décembre 2026 : entrées de la colonne « Découvertes » du journal qui se
/// chevauchent, bouton « Pêche » sans réaction à la souris, récompense d'une épreuve de la Fosse qui passe sous le bouton. Règles portables
/// (<see cref="BookLayout"/>) et structure du code Unity (rien n'est vu dans Unity depuis le cloud).
/// </summary>
[Trait("Category", "World")]
public sealed class V3234InterfaceTests
{
    private static string Game(string file) => File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", file));

    private static List<string> DiscoveryTexts()
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "data", "v0", "world", "texts", "fr.json")));
        var found = new List<string>();
        void Walk(JsonElement e)
        {
            if (e.ValueKind != JsonValueKind.Object) return;
            foreach (JsonProperty p in e.EnumerateObject())
            {
                if (p.Value.ValueKind == JsonValueKind.String && p.Name.Contains(".discovery.") || p.Name.StartsWith("text.discovery.", StringComparison.Ordinal))
                    if (p.Value.ValueKind == JsonValueKind.String) found.Add(p.Value.GetString()!);
                Walk(p.Value);
            }
        }
        Walk(doc.RootElement);
        return found;
    }

    // --- 1. Découvertes ---------------------------------------------------------------------------------------------------------

    [Fact]
    public void Une_decouverte_longue_prend_la_place_de_ses_lignes()
    {
        List<string> texts = DiscoveryTexts();
        string memory = texts.First(t => t.StartsWith("Souvenir de la Rupture", StringComparison.Ordinal));
        string seal = texts.First(t => t.StartsWith("Le sceau d'ambre", StringComparison.Ordinal));
        // Vu en jeu : huit lignes pour le souvenir ; l'ancienne hauteur fixe (64) en tenait trois.
        Assert.True(BookLayout.LinesFor("– " + memory) >= 8);
        Assert.True(BookLayout.EntryHeight("– " + memory) >= 8 * BookLayout.DiscoveryLine);
        Assert.True(BookLayout.EntryHeight("– " + seal) > 64);
        Assert.True(BookLayout.EntryHeight("– " + memory) > BookLayout.EntryHeight("– " + seal));
        // Une entrée courte garde une ligne ; la hauteur mesurée par le moteur de texte prime si elle est plus grande ; jamais plus que la colonne.
        Assert.Equal(BookLayout.DiscoveryLine, BookLayout.EntryHeight("– Court."));
        Assert.Equal(BookLayout.DiscoveryLine, BookLayout.EntryHeight(null));
        Assert.Equal(200, BookLayout.EntryHeight("– Court.", 200));
        Assert.Equal(BookLayout.DiscoveryAvailable, BookLayout.EntryHeight("– x", 5000));
        Assert.Equal(3, BookLayout.LinesFor("a\nb\nc"));
    }

    [Fact]
    public void Les_pages_ne_chevauchent_jamais_et_gardent_toutes_les_entrees()
    {
        List<double> heights = DiscoveryTexts().Select(t => BookLayout.EntryHeight("– " + t)).ToList();
        Assert.True(heights.Count >= 6);
        // Les vraies découvertes, puis une liste longue (trois fois, pour forcer plusieurs pages).
        foreach (List<double> list in new[] { heights, heights.Concat(heights).Concat(heights).ToList() })
        {
            List<int> starts = BookLayout.Pages(list, BookLayout.DiscoveryAvailable, BookLayout.DiscoveryGap, 16);
            Assert.Equal(0, starts[0]);
            for (int p = 0; p < starts.Count; p++)
            {
                int end = p + 1 < starts.Count ? starts[p + 1] : list.Count;
                Assert.True(end > starts[p], "une page n'est jamais vide");
                Assert.True(end - starts[p] <= 16);
                double top = BookLayout.DiscoveryTop;
                for (int i = starts[p]; i < end; i++)
                {
                    double bottom = top + list[i];
                    Assert.True(bottom <= BookLayout.DiscoveryBottom + 1e-9, "l'entrée " + i + " sort de la colonne");
                    top = BookLayout.NextTop(top, list[i], BookLayout.DiscoveryGap);
                    if (i + 1 < end) Assert.True(top >= bottom + BookLayout.DiscoveryGap - 1e-9, "deux entrées se chevauchent");
                }
            }
        }
        Assert.True(BookLayout.Pages(heights.Concat(heights).Concat(heights).ToList(), BookLayout.DiscoveryAvailable, BookLayout.DiscoveryGap, 16).Count > 1);
    }

    [Fact]
    public void La_pagination_des_decouvertes_aux_bornes()
    {
        Assert.Equal(new[] { 0 }, BookLayout.Pages(new List<double>(), 640, 10, 16));
        Assert.Equal(new[] { 0 }, BookLayout.Pages(new List<double> { 21 }, 640, 10, 16));
        // Au plus maxPerPage par page, même si tout tient.
        Assert.Equal(new[] { 0, 2, 4 }, BookLayout.Pages(new List<double> { 21, 21, 21, 21, 21 }, 640, 10, 2));
        // Pile la hauteur de la colonne : tient ; un pixel de plus : page suivante.
        Assert.Equal(new[] { 0 }, BookLayout.Pages(new List<double> { 315, 315 }, 640, 10, 16));
        Assert.Equal(new[] { 0, 1 }, BookLayout.Pages(new List<double> { 316, 315 }, 640, 10, 16));
        // Une entrée plus haute que la colonne prend sa page (jamais de page vide ni de boucle).
        Assert.Equal(new[] { 0, 1, 2 }, BookLayout.Pages(new List<double> { 700, 700, 20 }, 640, 10, 16));
        Assert.Equal(new[] { 0, 1 }, BookLayout.Pages(new List<double> { 21, 21 }, 640, 10, 0));
    }

    [Fact]
    public void Le_journal_pose_les_decouvertes_selon_leur_hauteur_sans_allouer_par_image()
    {
        string book = Game("AdventureBook.cs");
        string disc = Game("AdventureBook.Discoveries.cs");
        Assert.Contains("BuildDiscoveries(page);", book);
        Assert.Contains("RefreshDiscoveries(a);", book);
        Assert.Contains("HideDiscoveries();", book);
        Assert.DoesNotContain("196f + i * 70f", book);   // l'ancienne pose à pas fixe
        Assert.DoesNotContain("_discoveries[i].Value = i < found.Count", book);
        Assert.Contains("BookLayout.EntryHeight(text, ruler.PreferredHeight(", disc);
        Assert.Contains("BookLayout.Pages(_discoveryHeights", disc);
        Assert.Contains("new Pager(page, 1, 1390f, 168f, (float)BookLayout.TouchHeight)", disc);   // pages au doigt comme à la souris, 40 de haut
        Assert.Contains("_discoveryPager.Reset();", disc);   // liste changée : première page
        Assert.Contains("label != _discoveryLabel", disc);   // titre refait au changement de langue
        // Relue deux fois par seconde au plus, posée seulement si la liste ou la page change.
        Assert.Contains("Time.unscaledTime - _discoveryRead >= DiscoveryRefresh", disc);
        Assert.Contains("if (!_discoveryDirty && _discoveryPager.Page == _discoveryAppliedPage && _discoveryVisible) return;", disc);
        Assert.Contains("public float PreferredHeight(float width, string text)", Game("UiText.cs"));
    }

    // --- 2. Bouton « Pêche » ---------------------------------------------------------------------------------------------------

    [Fact]
    public void Le_bouton_Peche_ne_touche_ni_la_zone_fermer_ni_les_onglets()
    {
        BookLayout.Box fishing = BookLayout.FishingButton;
        // Avant : (1270, 94) 180 x 36 contre la zone « fermer » (1134, 88) 312 x 36 : même bande, 176 de large en commun.
        var before = new BookLayout.Box(1270, 112 - 18, 180, 36);
        var oldClose = new BookLayout.Box(1440 - 300, 106 - 12, 300, 24).Grow(6);
        Assert.True(before.Overlaps(oldClose));
        // Maintenant : à gauche de la zone, sans la toucher.
        Assert.False(fishing.Overlaps(BookLayout.CloseZone));
        Assert.True(fishing.Right + BookLayout.FishingGap <= BookLayout.CloseZone.X + 1e-9);
        Assert.False(fishing.Overlaps(BookLayout.TabStrip));
        Assert.True(fishing.X >= 62 + BookLayout.SubtitleWidth, "il ne recouvre pas la case du sous-titre");
        Assert.True(fishing.Y >= 93 && fishing.Bottom < BookLayout.RuleTop, "dans la bande du titre, au-dessus du filet (132)");
        Assert.True(fishing.Height >= 38);
        Assert.True(fishing.Right < BookLayout.PanelWidth && fishing.X > 0);
        Assert.Equal(1446, BookLayout.CloseZone.Right);
    }

    [Fact]
    public void La_case_fermer_tient_le_plus_long_texte_reel()
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "data", "v0", "world", "texts", "fr.json")));
        string close = Find(doc.RootElement, "text.ui.close")!;
        Assert.Equal("Fermer (Échap)", close);
        // Les touches de KeyOf : « Échap » est la plus longue ; majuscules espacées (corps 20, crénelage 12), comme à l'écran.
        string longest = ("Échap" + " · " + close).ToUpperInvariant();
        Assert.True(HudTextsV21.EstimateWidth(longest, 20f, 12f) * 1.1f <= BookLayout.CloseWidth, longest);
        Assert.True(HudTextsV21.EstimateWidth(("J" + " · " + close).ToUpperInvariant(), 20f, 12f) < BookLayout.CloseWidth);
    }

    private static string? Find(JsonElement e, string key)
    {
        if (e.ValueKind != JsonValueKind.Object) return null;
        foreach (JsonProperty p in e.EnumerateObject())
        {
            if (p.Name == key && p.Value.ValueKind == JsonValueKind.String) return p.Value.GetString();
            string? inner = Find(p.Value, key);
            if (inner != null) return inner;
        }
        return null;
    }

    [Fact]
    public void Le_code_du_bouton_Peche_suit_la_regle()
    {
        string fishing = Game("AdventureBook.Fishing.cs");
        Assert.Contains("BookLayout.Box box = BookLayout.FishingButton;", fishing);
        Assert.Contains("Debug.Log(\"Pêche : clic reçu par le bouton du carnet", fishing);   // trace de diagnostic, une ligne par clic
        Assert.DoesNotContain("new Vector2(PanelWidth - 50f, 112f)", fishing);
        string book = Game("AdventureBook.cs");
        // La case du texte « fermer » du jeu a la largeur et la place de la règle (bord droit 1440, centre 106, 24 de haut).
        Assert.Contains("TextAnchor.MiddleRight, 1440f, 106f, (float)BookLayout.CloseWidth, 24f, 1f, 0.5f", book);
        Assert.Contains("UiKit.Fill(closeHit.rectTransform, -6f);", book);
        Assert.Contains("_close.ShrinksToFit = true;", book);
        Assert.Contains("(float)BookLayout.SubtitleWidth", book);
    }

    [Fact]
    public void Le_HUD_ne_capte_aucun_clic_sous_un_ecran_du_livre()
    {
        string hud = Game("HudView.cs"), game = Game("EdsGame.cs");
        Assert.Contains("_clicks = _canvas.gameObject.AddComponent<CanvasGroup>();", hud);
        Assert.Contains("public void Clickable(bool clickable)", hud);
        Assert.Contains("_clicks.blocksRaycasts != clickable", hud);   // une écriture seulement au changement
        Assert.Contains("_hud.Clickable(!AdventureCovered);", game);
        // Ce qui couvre : un écran du livre, un dialogue, l'arbre des Éclats, la table de cartes.
        Assert.Contains("_screens.Open != AdventureScreens.Panel.None || _adventure.Dialogue != null || TalentsOpen", game);
        // Le canevas du livre reste au-dessus de celui du HUD.
        Assert.Contains("CreateCanvas(\"Interface (V2.1)\", 10)", hud);
        Assert.Contains("CreateCanvas(\"Écrans de l'aventure\", 15)", Game("AdventureBook.cs"));
    }

    // --- 3. Fosse ------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Le_texte_d_une_carte_de_la_Fosse_s_arrete_avant_le_bouton_et_la_note()
    {
        const double card = 700;
        double textRight = BookLayout.CardTextLeft + BookLayout.CardTextWidth(card);
        double buttonLeft = BookLayout.CardButtonLeft(card);
        double noteLeft = card - BookLayout.CardButtonMargin - BookLayout.CardNoteWidth;
        Assert.Equal(480, BookLayout.CardTextWidth(card));
        Assert.True(textRight + BookLayout.CardTextGap <= buttonLeft + 1e-9);
        Assert.True(textRight + 8 <= noteLeft + 1e-9);
        // Une récompense réelle (première victoire, puis une fois par jour) tient en deux lignes à 14 : elle revient à la ligne au lieu de déborder.
        string reward = "Première victoire : 120 pièces d'or et un Éclat du Seuil. Ensuite, une fois par jour : 40 pièces d'or et une bourse de la Fosse.";
        int lines = BookLayout.CardLines(reward, 14, card);
        Assert.InRange(lines, 2, 3);
        Assert.True(JournalLayout.Lines(reward, 14, 5000) == 1, "sans retour à la ligne, elle ferait toute la largeur");
    }

    [Fact]
    public void Le_code_de_la_Fosse_reserve_la_largeur_du_bouton()
    {
        string arena = Game("AdventureBook.Arena.cs");
        Assert.Contains("FitArenaCard(row, 700f);", arena);
        Assert.Contains("BookLayout.CardTextWidth(cardWidth)", arena);
        Assert.Contains("row.Reward.ShrinksToFit = true;", arena);
        Assert.Contains("ArenaCardHeight", arena);
        Assert.DoesNotContain("700f, 92f, () => ArenaRow(index)", arena);
        // Six cartes de 98 tous les 100 : la dernière finit avant le bouton « Parler » (812), avec 4 de marge en bas de carte.
        Assert.True(192 + 5 * 100 + 98 < 812);
        Assert.Contains("new Vector2(14f, 80f), new Vector2(width, 28f)", arena);
    }
}
