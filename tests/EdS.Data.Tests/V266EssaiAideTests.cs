using EdS.Data.Items;
using EdS.Data.Json;
using EdS.Data.Story;
using EdS.Data.Zones;
using EdS.Runtime;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// Sous-lot V2.66 (essai automatique du 29 novembre 2026 et demande de Damien : « tout passer au peigne fin ») : libellés de l'aide qui
/// tiennent dans leur colonne, état du monde qui tient dans sa ligne, essai qui revient seul dans les Vallons, diagnostic des saccades,
/// décors des portes coupés entre la caméra et le héros.
/// </summary>
public class V266EssaiAideTests
{
    private static readonly Lazy<IReadOnlyList<ZoneDefinition>> Zones = new(() =>
    {
        ItemCatalog items = ItemJsonReader.ReadFile(ItemJsonReader.PathIn(DataDirectory), ShippedData).Catalog!;
        WorldZonesLoadResult zones = ZoneJsonReader.ReadLinked(DataDirectory, "zone.vallons", Path.Combine(AppContext.BaseDirectory, "scenarios"), ShippedData, items);
        Assert.True(zones.IsValid, zones.Report.ToString());
        return zones.Zones;
    });

    private static TextCatalog Texts => StoryJsonReader.ReadTextsFile(StoryJsonReader.TextsPathIn(DataDirectory)).Texts!;

    [Theory]
    [InlineData("Carte", 17f, false)]                                                 // court : taille normale
    [InlineData("Ordres au compagnon", 17f, false)]
    [InlineData("Parler, commercer, récolter ou passer une porte", 13f, true)]       // le libellé qui débordait sur « Personnage et équipement »
    [InlineData("Maison (chez soi, ou rentrer depuis un point sûr)", 13f, true)]
    public void Libelle_de_l_aide_taille_et_retour(string action, float size, bool wrap)
    {
        (float s, bool w) = HelpKeys.LabelFit(action);
        Assert.Equal(wrap, w);
        Assert.Equal(size, s, 3);
    }

    [Fact]
    public void Tous_les_libelles_de_l_aventure_tiennent_dans_leur_colonne()
    {
        IReadOnlyList<HelpKey> rows = HelpKeys.Adventure(Texts.Entries["text.ui.help"]);
        Assert.Contains(rows, r => r.Action.StartsWith("Parler, commercer", StringComparison.Ordinal));
        foreach (HelpKey row in rows)
        {
            (float size, bool wrap) = HelpKeys.LabelFit(row.Action);
            float capacity = (wrap ? 2f : 1f) * HelpKeys.LabelWidth / (0.5f * size);
            Assert.True(row.Action.Length <= capacity + 0.001f, $"« {row.Action} » ne tient pas ({size}, {(wrap ? 2 : 1)} ligne(s))");
            Assert.True(size >= TextFit.Smallest, row.Action);
        }
        // Les deux colonnes et leurs libellés tiennent dans le panneau.
        Assert.True(22f + HelpKeys.ColumnStride + 74f + HelpKeys.LabelWidth <= HelpKeys.PanelWidth);
        Assert.True(74f + HelpKeys.LabelWidth <= HelpKeys.ColumnStride);
        Assert.Contains("TextFit.Smallest", File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "HudView.cs")));   // téléphone : une ligne
    }

    [Fact]
    public void Ajustement_d_un_texte()
    {
        Assert.Equal((16f, false), TextFit.Fit("Jour 2, 12 h 37", 600f, 16f, 12f, 12f));
        Assert.Equal((16f, false), TextFit.Fit(null, 600f, 16f, 12f, 12f));
        Assert.Equal((16f, false), TextFit.Fit("", 600f, 16f, 12f, 12f));
        // Long : plus petit sur une ligne tant que ça reste lisible, puis deux lignes, jamais sous la plus petite taille.
        (float s1, bool w1) = TextFit.Fit(new string('a', 90), 600f, 16f, 12f, 12f);
        Assert.False(w1);
        Assert.Equal(2f * 600f / 90f, s1, 3);
        (float s2, bool w2) = TextFit.Fit(new string('a', 120), 600f, 16f, 12f, 12f);
        Assert.True(w2);
        Assert.Equal(12f, s2, 3);
        Assert.Equal((TextFit.Smallest, true), TextFit.Fit(new string('a', 1000), 600f, 16f, 12f, 12f));
        Assert.Throws<ArgumentOutOfRangeException>(() => TextFit.Fit("x", 0f, 16f, 12f, 12f));
    }

    [Fact]
    public void Etat_du_monde_qui_debordait_tient_dans_sa_ligne()
    {
        string market = string.Format(Texts.Entries["text.v214.market.open"], "17 h");
        string line = "Égouts du Bourg : grand collecteur · " + market;
        (float size, bool wrap) = TextFit.Fit(line, 600f, 16f, 12f, 12f);
        float capacity = (wrap ? 2f : 1f) * 600f / (0.5f * size);
        Assert.True(line.Length <= capacity + 0.001f, line);
    }

    [Fact]
    public void Retour_dans_les_vallons_depuis_chaque_zone_du_parcours()
    {
        Assert.Empty(EssaiRoutes.WayBack(EssaiRoutes.Start, Zones.Value)!);
        Assert.Null(EssaiRoutes.WayBack("zone.inconnue", Zones.Value));
        // Chaque zone visitée par le parcours complet a un chemin de retour, et ce chemin, suivi porte par porte, finit dans les Vallons.
        var visited = new HashSet<string>();
        string here = EssaiRoutes.Start;
        foreach (EssaiStep step in EssaiRoutes.Route(EssaiRoutes.Full))
        {
            if (step.Door is null) continue;
            Door door = Zones.Value.First(z => z.Id == here).DoorOf(step.Door)!;
            here = door.To;
            visited.Add(here);
        }
        Assert.True(visited.Count > 5);
        foreach (string zone in visited.Where(z => z != EssaiRoutes.Start))
        {
            IReadOnlyList<string>? back = EssaiRoutes.WayBack(zone, Zones.Value);
            Assert.NotNull(back);
            Assert.NotEmpty(back!);
            string at = zone;
            foreach (string id in back!) at = Zones.Value.First(z => z.Id == at).DoorOf(id)!.To;
            Assert.Equal(EssaiRoutes.Start, at);
        }
    }

    [Fact]
    public void Ligne_des_saccades()
    {
        Assert.Null(EssaiRoutes.HitchLine(0, 0, 0));
        Assert.Equal("   saccades : 11, dont 9 pendant un ramassage de la mémoire (GC) · ramassages pendant la mesure : 12", EssaiRoutes.HitchLine(11, 9, 12));
        Assert.NotNull(EssaiRoutes.HitchLine(0, 0, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => EssaiRoutes.HitchLine(2, 3, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => EssaiRoutes.HitchLine(-1, 0, 0));
    }

    [Fact]
    public void Le_code_unity_branche_les_corrections()
    {
        string Read(string relative) => File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, relative.Replace('/', Path.DirectorySeparatorChar)));
        string hud = Read("unity/Assets/EdS/Game/HudView.cs");
        Assert.Contains("HelpKeys.LabelFit(rows[i].Action)", hud, StringComparison.Ordinal);
        Assert.Contains("TextFit.Fit(_clock.Value", hud, StringComparison.Ordinal);
        Assert.DoesNotContain("new Vector2(400f, 92f", hud, StringComparison.Ordinal);
        string trial = Read("unity/Assets/EdS/Editor/EdsAutoTrial.cs");
        Assert.Contains("EssaiRoutes.WayBack(start, zones)", trial, StringComparison.Ordinal);
        Assert.Contains("EssaiRoutes.HitchLine(", trial, StringComparison.Ordinal);
        foreach (string door in new[] { "SpaceView.Drowned.cs", "SpaceView.Sewer.cs", "SpaceView.Gallery.cs", "SpaceView.Envers.cs" })
            Assert.Contains("occludes: true", Read("unity/Assets/EdS/Game/" + door), StringComparison.Ordinal);
    }

    [Fact]
    public void Ligne_sous_la_carte_coupee_si_elle_ne_tient_pas()
    {
        Assert.Equal("Bourg", TextFit.Clip("Bourg", 200f, 14f, 1));
        Assert.Equal("", TextFit.Clip(null, 200f, 14f, 1));
        string clipped = TextFit.Clip(new string('a', 100), 200f, 14f, 1);   // 28 caractères tiennent
        Assert.Equal(28, clipped.Length);
        Assert.EndsWith("…", clipped);
        Assert.Equal(57, TextFit.Clip(new string('a', 100), 200f, 14f, 2).Length);
        Assert.Throws<ArgumentOutOfRangeException>(() => TextFit.Clip("x", 200f, 14f, 0));
        // Une seule ligne : rétrécit jusqu'à la plus petite taille avant de couper (relevé de Codex : 90 caractères dans 360).
        Assert.Equal(16f, TextFit.OneLine("court", 360f, 16f));
        Assert.Equal(TextFit.Smallest, TextFit.OneLine(new string('a', 90), 360f, 16f));
        Assert.Equal(72, TextFit.Clip(new string('a', 90), 360f, TextFit.OneLine(new string('a', 90), 360f, 16f), 1).Length);
        Assert.Equal(2f * 360f / 50f, TextFit.OneLine(new string('a', 50), 360f, 16f), 3);
        Assert.Contains("TextFit.OneLine(_placeSubText", File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "HudView.cs")));
        string hud = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "HudView.cs"));
        Assert.Contains("TextFit.Clip(_placeSubText, _placeSubWidth, size, 1)", hud, StringComparison.Ordinal);
        Assert.Contains("m.W * 1.5f, meta * 1.3f);", hud, StringComparison.Ordinal);   // une ligne : le panneau de quête est juste dessous
        Assert.DoesNotContain("_placeSub.Value = zone +", hud, StringComparison.Ordinal);
    }
}
