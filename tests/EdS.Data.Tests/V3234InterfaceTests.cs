using System.Text.Json;
using EdS.Runtime;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23.4 : les deux défauts d'affichage du jeu vus le 14 décembre 2026 : entrées de la colonne « Découvertes » du journal qui se
/// chevauchent, récompense d'une épreuve de la Fosse qui passe sous le bouton. Règles portables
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
