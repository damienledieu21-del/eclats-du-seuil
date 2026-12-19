using System.Text;
using EdS.Data.Allies;
using EdS.Data.Saves;
using EdS.Runtime;
using EdS.Tools.Saves;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23.23 (essai en jeu du 19 décembre 2026, 11 h 10, build de <c>main</c> 9cb91b2, sauvegarde d'essai <c>troupe</c>) : deux défauts de
/// l'écran « Troupe ». 1. La liste se retriait sous le curseur (ceux qui suivent d'abord) : « Attendre » sur Gaspard (1re ligne), puis
/// « Suivre » visé sur Aveline Dorne (3e ligne) faisait suivre Brisecanne, passée à cette ligne. L'ordre est maintenant celui de la troupe
/// sauvegardée, quoi qu'il arrive. 2. Le motif sous un bouton grisé était coupé : le fond sombre de la barre d'avancée, jamais caché, passait
/// en travers de la note. Aucun changement de règle, de sauvegarde ni de journal ; textes 0.66.0 (« Te suit · place 1 »).
/// </summary>
[Trait("Category", "World")]
public class V32323TroupeTests
{
    private static readonly string Data = Path.Combine(AppContext.BaseDirectory, "data", "v0");
    private static readonly string Scenarios = Path.Combine(AppContext.BaseDirectory, "scenarios");
    private const string Gaspard = "companion.gaspard", Cendre = "companion.cendre", Brisecanne = "companion.brisecanne", Aveline = "companion.aveline";
    private static readonly string[] All = { Aveline, Brisecanne, Cendre, Gaspard };

    private static string Read(params string[] parts) => File.ReadAllText(Path.Combine(new[] { Lot93UnityPackageTests.Root }.Concat(parts).ToArray()));

    private static AdventureSession Open(string? lieu)
    {
        EssaiSaveResult result = lieu is null ? EssaiSave.Build(Data, Scenarios) : EssaiSave.Build(Data, Scenarios, lieu);
        string folder = Path.Combine(Path.GetTempPath(), "eds_v32323_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "essai.json");
        File.WriteAllText(path, result.Text, new UTF8Encoding(false));
        AdventureSession a = AdventureSession.Load(Data, Scenarios, path);
        a.Advance(0.1);
        return a;
    }

    /// <summary>Toutes les façons de placer 0 à 2 compagnons parmi quatre (dans l'ordre des places).</summary>
    private static IEnumerable<string[]> Actives()
    {
        yield return Array.Empty<string>();
        foreach (string a in All)
        {
            yield return new[] { a };
            foreach (string b in All)
                if (b != a) yield return new[] { a, b };
        }
    }

    // --- 1. Ordre stable (règle pure) ---------------------------------------------------------------------------------------------

    [Fact]
    public void L_ordre_des_lignes_ne_depend_ni_de_qui_suit_ni_des_chutes_ni_du_combat()
    {
        CompanionCatalog catalog = Open(null).Companions!;
        AdventureSession a = Open(null);
        int cases = 0;
        foreach (string[] active in Actives())
            for (int down = 0; down < 16; down++)
                foreach (bool fight in new[] { false, true })
                {
                    var roster = new SavedCompanions(2, All.Select((id, i) => new SavedCompanion(id, 3, 1, null, (down & (1 << i)) != 0)), active);
                    IReadOnlyList<TroopMember> rows = TroopRoster.Build(catalog, roster, fight, a.Text);
                    Assert.Equal(All, rows.Select(r => r.Id));   // toujours le même ordre : celui de la troupe sauvegardée
                    cases++;
                }
        Assert.Equal((1 + 4 + 4 * 3) * 16 * 2, cases);   // 17 façons de suivre, 16 chutes, combat ou non
    }

    [Fact]
    public void La_place_de_ceux_qui_suivent_se_lit_dans_leur_etat()
    {
        AdventureSession a = Open(null);
        CompanionCatalog catalog = a.Companions!;
        var two = new SavedCompanions(2, All.Select(id => new SavedCompanion(id, 3, 1, null, false)), new[] { Gaspard, Aveline });
        IReadOnlyList<TroopMember> rows = TroopRoster.Build(catalog, two, false, a.Text);
        Assert.Equal(new[] { "Te suit · place 2", "Attend", "Attend", "Te suit · place 1" }, rows.Select(r => r.StateText));
        Assert.Equal(1, TroopRoster.SlotOf(two, Gaspard));
        Assert.Equal(2, TroopRoster.SlotOf(two, Aveline));
        Assert.Equal(0, TroopRoster.SlotOf(two, Cendre));
        // Une seule place ouverte : pas de numéro (il n'y a pas de choix).
        var one = new SavedCompanions(1, new[] { new SavedCompanion(Gaspard, 3, 1, null, false) }, new[] { Gaspard });
        Assert.Equal("Te suit", TroopRoster.Build(catalog, one, false, a.Text)[0].StateText);
    }

    // --- 2. Le geste de l'essai, rejoué sur le lieu « troupe » ---------------------------------------------------------------------

    [Fact]
    public void Attendre_sur_Gaspard_puis_Suivre_sur_la_ligne_d_Aveline_fait_suivre_Aveline()
    {
        AdventureSession a = Open(EssaiSave.TroopPlace);
        IReadOnlyList<TroopMember> before = a.Troop();
        int gaspard = before.ToList().FindIndex(r => r.Id == Gaspard), aveline = before.ToList().FindIndex(r => r.Id == Aveline);
        // Comme l'écran : le clic d'une ligne lit la liste du moment, à l'indice de la ligne.
        Assert.True(a.WaitCompanion(a.Troop()[gaspard].Id));
        a.Advance(2);
        IReadOnlyList<TroopMember> after = a.Troop();
        Assert.NotSame(before, after);   // la liste est refaite (Gaspard attend)…
        Assert.Equal(before.Select(r => r.Id), after.Select(r => r.Id));   // …mais aucune ligne ne bouge
        TroopMember clicked = after[aveline];
        Assert.Equal(Aveline, clicked.Id);
        Assert.True(a.FollowCompanion(clicked.Id));
        Assert.Equal(new[] { Cendre, Aveline }, a.World.Companions.Active);
        Assert.DoesNotContain(Brisecanne, a.World.Companions.Active);
        Assert.Equal(before.Select(r => r.Id), a.Troop().Select(r => r.Id));
        Assert.Equal("Te suit · place 2", a.Troop()[aveline].StateText);
    }

    // --- 3. Motif sous le bouton grisé (Unity) -------------------------------------------------------------------------------------

    [Fact]
    public void Le_fond_de_la_barre_d_avancee_se_cache_avec_elle_et_ne_couvre_plus_le_motif()
    {
        // Le fond de la barre (160 × 8, 174 du bord droit, 74 du haut) est dans la zone de la note sous le bouton (de 42 à 94 du haut,
        // 180 de large depuis 14 du bord droit) : affiché seul, il barrait la deuxième ligne du motif.
        const double trackTop = 74, trackBottom = 82, trackLeft = 174, trackRight = 14;
        double noteBottom = BookLayout.CardNoteTop + BookLayout.CardNoteHeight(98);
        Assert.True(trackTop < noteBottom && trackBottom > BookLayout.CardNoteTop);
        Assert.True(trackRight < 14 + BookLayout.CardNoteWidth && trackLeft > 14);
        AdventureSession a = Open(null);
        Assert.True(BookLayout.CardNoteFits(a.Text("text.ui.v32322.troop.no_free_slot"), 98));

        string guild = Read("unity", "Assets", "EdS", "Game", "AdventureBook.Guild.cs");
        Assert.Contains("public Image Track;", guild, StringComparison.Ordinal);
        Assert.Contains("row.Track = UiKit.Image(row.Row, \"Fond\"", guild, StringComparison.Ordinal);
        Assert.Contains("UiKit.Show(row.Bar, shown);\n            UiKit.Show(row.Track, shown);", guild.Replace("\r\n", "\n"), StringComparison.Ordinal);
        foreach (string file in new[] { "AdventureBook.Guild.cs", "AdventureBook.Troop.cs", "AdventureBook.Mercenaries.cs", "AdventureBook.Arena.cs" })
        {
            string code = Read("unity", "Assets", "EdS", "Game", file);
            Assert.DoesNotContain("UiKit.Show(row.Bar, false)", code, StringComparison.Ordinal);
            Assert.DoesNotContain("UiKit.Show(row.Bar, true)", code, StringComparison.Ordinal);
        }
        string troop = Read("unity", "Assets", "EdS", "Game", "AdventureBook.Troop.cs");
        Assert.Contains("ShowBar(row, false);", troop, StringComparison.Ordinal);
    }

    [Fact]
    public void Textes_0_66_0()
    {
        AdventureSession a = Open(null);
        Assert.Equal("0.68.0-provisoire", a.Texts!.ContentVersion);   // V3.23.26 : 0.67.0
        Assert.Equal("Te suit · place {0}", a.Text("text.ui.v32323.troop.follows_slot"));
    }
}
