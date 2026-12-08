using System.Text.Json;
using EdS.Runtime;

namespace EdS.Data.Tests;

/// <summary>
/// V3.07 : les trois petits défauts restés de l'essai joué du 8 décembre 2026 (défauts 7, 8 et 9 du rapport) : texte de la quête de la
/// porte (touche K), étiquettes des PNJ gardées entières dans l'écran, aucun muret de pierres sèches à travers l'eau.
/// </summary>
[Trait("Category", "World")]
public sealed class V307EssaiTests
{
    private static string Root => Lot93UnityPackageTests.Root;

    [Fact]
    public void Le_texte_de_la_porte_dit_que_K_ouvre_l_atelier()
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "data", "v0", "world", "texts", "fr.json")));
        string text = Find(doc.RootElement, "text.quest.traces.passage")!;
        Assert.Contains("la touche K ouvre l'atelier", text);
        Assert.Contains("bouton Atelier", text);
        Assert.DoesNotContain("(K)", text);
    }

    private static string? Find(JsonElement e, string key)
    {
        if (e.ValueKind == JsonValueKind.Object)
            foreach (JsonProperty p in e.EnumerateObject())
            {
                if (p.Name == key && p.Value.ValueKind == JsonValueKind.String) return p.Value.GetString();
                string? inner = Find(p.Value, key);
                if (inner != null) return inner;
            }
        return null;
    }

    [Fact]
    public void Le_journal_laisse_la_place_d_un_long_texte_d_etape()
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "data", "v0", "world", "texts", "fr.json")));
        string passage = Find(doc.RootElement, "text.quest.traces.passage")!;
        // Le texte de la porte prend cinq lignes (vu dans le jeu construit) : sa quête grandit, la suivante descend.
        Assert.True(JournalLayout.Lines(passage, JournalLayout.StepFont, JournalLayout.StepWidth) >= 5);
        Assert.True(JournalLayout.StepHeight(passage) >= 5 * JournalLayout.LineHeight);
        // Un texte court garde la place d'avant (deux lignes, 48).
        Assert.Equal(JournalLayout.MinStepHeight, JournalLayout.StepHeight("Parle à Odile, sur la place du village."));
        Assert.Equal(JournalLayout.MinStepHeight, JournalLayout.StepHeight(null));
        Assert.Equal(3, JournalLayout.Lines("a\nb\nc", 18, 640));
        string book = File.ReadAllText(Path.Combine(Root, "unity", "Assets", "EdS", "Game", "AdventureBook.cs"));
        Assert.Contains("JournalLayout.StepHeight(block.Step.Value)", book);
        Assert.Contains("top += 108f + extra;", book);
    }

    [Theory]
    [InlineData(5, 200, 1280, 8, 108)]       // au bord gauche (« …NTIE DE MAËLLE ») : décalée vers l'intérieur
    [InlineData(1275, 200, 1280, 8, 1172)]   // au bord droit
    [InlineData(640, 200, 1280, 8, 640)]     // au milieu : inchangée
    [InlineData(300, 2000, 1280, 8, 640)]    // plus large que l'écran : centrée
    public void Une_etiquette_reste_entiere_dans_l_ecran(double x, double width, double screen, double margin, double expected)
    {
        double kept = LabelLayout.KeepInside(x, width, screen, margin);
        Assert.Equal(expected, kept, 6);
        if (width + 2 * margin <= screen)
        {
            Assert.True(kept - width / 2 >= margin - 1e-9);
            Assert.True(kept + width / 2 <= screen - margin + 1e-9);
        }
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1281)]
    [InlineData(double.NaN)]
    public void Une_etiquette_dont_le_point_est_hors_de_l_ecran_n_est_pas_montree(double x) =>
        Assert.True(double.IsNaN(LabelLayout.KeepInside(x, 200, 1280, 8)));

    [Fact]
    public void Le_HUD_garde_les_etiquettes_dans_l_ecran()
    {
        string hud = File.ReadAllText(Path.Combine(Root, "unity", "Assets", "EdS", "Game", "HudView.cs"));
        Assert.Contains("LabelLayout.KeepInside(lx,", hud);
        Assert.Contains("At(label.Rect, lx, ly,", hud);
        // Les noms des PNJ sont décalés avant leur mise en place (deux noms voisins ne se chevauchent pas une fois décalés).
        string markers = File.ReadAllText(Path.Combine(Root, "unity", "Assets", "EdS", "Game", "WorldMarkers.cs"));
        int keep = markers.IndexOf("LabelLayout.KeepInside(screen.x,", StringComparison.Ordinal);
        Assert.True(keep > 0 && keep < markers.IndexOf("_layout.Add(m.Data.Id", StringComparison.Ordinal));
    }

    [Fact]
    public void Decaler_deux_fois_ne_bouge_plus()
    {
        // HudView.Label décale à nouveau un nom déjà décalé par WorldMarkers.Labels : il ne doit plus bouger.
        double once = LabelLayout.KeepInside(3, 300, 1280, LabelLayout.EdgeMargin);
        Assert.Equal(once, LabelLayout.KeepInside(once, 300, 1280, LabelLayout.EdgeMargin), 9);
        Assert.Equal(1.1, LabelLayout.EdgeWidthFactor);
    }

    /// <summary>Aucun muret (obstacle « haie… », hors roselières) ne passe sur l'eau (obstacle « riviere… ») dans les zones livrées.</summary>
    [Fact]
    public void Aucun_muret_ne_traverse_l_eau()
    {
        int checkedWalls = 0;
        foreach (string file in Directory.GetFiles(Path.Combine(Root, "scenarios", "zones"), "*.json"))
        {
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(file));
            if (!doc.RootElement.TryGetProperty("data", out JsonElement data) || data.ValueKind != JsonValueKind.Object
                || !data.TryGetProperty("space", out JsonElement space) || !space.TryGetProperty("obstacles", out JsonElement obstacles))
                continue;
            var all = obstacles.EnumerateArray().Select(o => (Id: o.GetProperty("id").GetString()!,
                Points: o.GetProperty("points").EnumerateArray().Select(p => (X: p[0].GetDouble(), Z: p[1].GetDouble())).ToArray())).ToList();
            var waters = all.Where(o => o.Id.StartsWith("riviere", StringComparison.Ordinal)).ToList();
            foreach (var wall in all.Where(o => o.Id.StartsWith("haie", StringComparison.Ordinal) && !o.Id.StartsWith("haie_roseliere", StringComparison.Ordinal)))
            {
                checkedWalls++;
                double x0 = wall.Points.Min(p => p.X), x1 = wall.Points.Max(p => p.X), z0 = wall.Points.Min(p => p.Z), z1 = wall.Points.Max(p => p.Z);
                bool alongX = x1 - x0 >= z1 - z0;
                for (int i = 1; i < 400; i++)
                {
                    double t = i / 400.0;
                    (double X, double Z) at = alongX ? (x0 + (x1 - x0) * t, (z0 + z1) / 2) : ((x0 + x1) / 2, z0 + (z1 - z0) * t);
                    foreach (var water in waters)
                        Assert.False(Inside(at, water.Points), $"{Path.GetFileName(file)} : {wall.Id} passe sur {water.Id} en ({at.X} ; {at.Z})");
                }
            }
        }
        Assert.True(checkedWalls > 10);
    }

    [Fact]
    public void Le_muret_pres_du_gue_s_arrete_aux_deux_berges()
    {
        foreach (string name in new[] { "vallons.json", "vallons_chef.json" })
        {
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "scenarios", "zones", name)));
            var ids = doc.RootElement.GetProperty("data").GetProperty("space").GetProperty("obstacles").EnumerateArray()
                .ToDictionary(o => o.GetProperty("id").GetString()!, o => o.GetProperty("points").EnumerateArray().Select(p => p[0].GetDouble()).ToArray());
            Assert.Equal(7, ids["haie_est"].Min());              // rive est
            Assert.Equal(4, ids["haie_est_rive_ouest"].Max());   // rive ouest : la rivière (x de 4 à 7) les sépare
            Assert.Equal(0, ids["haie_est_rive_ouest"].Min());   // le passage entre haie_ouest et haie_est reste le même
        }
    }

    private static bool Inside((double X, double Z) p, (double X, double Z)[] polygon)
    {
        bool inside = false;
        for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
            if ((polygon[i].Z > p.Z) != (polygon[j].Z > p.Z)
                && p.X < polygon[i].X + (p.Z - polygon[i].Z) * (polygon[j].X - polygon[i].X) / (polygon[j].Z - polygon[i].Z))
                inside = !inside;
        return inside;
    }
}
