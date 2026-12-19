using System.Text;
using EdS.Data.Saves;
using EdS.Runtime;
using EdS.Tools.Saves;
using EdS.World;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23.21 (demandes de Damien du 18 décembre 2026, 23 h 48) : (1) le texte du souvenir passé (la légende longue du milieu bas de l'écran)
/// se ferme tout de suite avec X ou Échap, et les sauvegardes d'essai ne proposent plus le souvenir de la Rupture à chaque reprise (il y est
/// vécu) ; (3) la cascade de glace sculptée est teintée de bleu glacé pâle et son rideau a la largeur de la nappe d'été à mi-hauteur.
/// Affichage et outil d'essai seulement : aucune règle, donnée, sauvegarde ni journal ne change.
/// </summary>
[Trait("Category", "World")]
public class V32321PetitLotTests
{
    private static readonly string Data = Path.Combine(AppContext.BaseDirectory, "data", "v0");
    private static readonly string Scenarios = Path.Combine(AppContext.BaseDirectory, "scenarios");
    private const string Start = "fact.ch1.souvenir.a_revivre", End = "fact.ch1.souvenir.vecu";

    private static string Read(params string[] parts) => File.ReadAllText(Path.Combine(new[] { Lot93UnityPackageTests.Root }.Concat(parts).ToArray()));

    private static AdventureSession Open(string? lieu) => Open(lieu is null ? EssaiSave.Build(Data, Scenarios) : EssaiSave.Build(Data, Scenarios, lieu));

    private static AdventureSession Open(EssaiSaveResult result, long? civil = null)
    {
        string folder = Path.Combine(Path.GetTempPath(), "eds_v32321_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "essai.json");
        File.WriteAllText(path, result.Text, new UTF8Encoding(false));
        AdventureSession a = civil is long c ? AdventureSession.LoadAt(Data, Scenarios, path, c) : AdventureSession.Load(Data, Scenarios, path);
        a.Advance(0.1);
        return a;
    }

    /// <summary>23 h 20 à Paris un soir d'hiver (même instant que <c>V32314EssaiTests</c>).</summary>
    private const long At2320 = 1797546000;

    [Theory]
    [InlineData(null)]
    [InlineData("village")]
    [InlineData("machefer")]
    public void La_sauvegarde_d_essai_a_vecu_le_souvenir_et_ne_le_propose_plus(string? lieu)
    {
        AdventureSession a = Open(lieu);
        Narrative story = a.World.Narrative!;
        Assert.True(story.Knows(Start));
        Assert.True(story.Knows(End));
        Assert.Null(a.PendingScene);   // ni « Un souvenir remonte », ni son texte de repli
        Assert.False(a.SkipScene());
        Assert.Contains("discovery.souvenir_de_la_rupture", story.Discoveries);   // le texte reste lisible au journal
    }

    [Fact]
    public void Chaque_scene_commencee_par_l_histoire_rejouee_est_vecue()
    {
        AdventureSession a = Open(null);
        Assert.NotEmpty(a.World.Narrative!.Book.Scenes);
        foreach (var scene in a.World.Narrative!.Book.Scenes)
            if (a.World.Narrative.Knows(scene.Start)) Assert.True(a.World.Narrative.Knows(scene.End), scene.Id);
    }

    [Fact]
    public void La_legende_du_souvenir_se_ferme_avec_X_ou_Echap()
    {
        string stage = Read("unity", "Assets", "EdS", "Game", "StoryStage.cs"), game = Read("unity", "Assets", "EdS", "Game", "EdsGame.cs");
        // X : après la proposition (qui garde V et X pour elle) et le souvenir en cours (X le passe), X ferme la légende longue.
        Assert.Contains("if (CaptionShown && Input.GetKeyDown(KeyCode.X)) DismissCaption();", stage, StringComparison.Ordinal);
        Assert.True(stage.IndexOf("else if (Input.GetKeyDown(KeyCode.X)) Skip(a);", StringComparison.Ordinal)
            < stage.IndexOf("if (CaptionShown && Input.GetKeyDown(KeyCode.X)) DismissCaption();", StringComparison.Ordinal));
        // La légende longue seulement (pas le titre d'entrée du souvenir), et le bouton « Fermer » au doigt.
        Assert.Contains("public bool CaptionShown => _captionText != null && _captionTitle == null", stage, StringComparison.Ordinal);
        Assert.Contains("\"Fermer\", true)) DismissCaption();", stage, StringComparison.Ordinal);
        // Échap : avant la pause (la légende se ferme, le jeu ne se met pas en pause).
        string escape = "else if (_stage != null && !_paused && _stage.CaptionShown && Input.GetKeyDown(KeyCode.Escape) && !_touch.PausePressed) _stage.DismissCaption();";
        Assert.Contains(escape, game, StringComparison.Ordinal);
        Assert.True(game.IndexOf(escape, StringComparison.Ordinal) < game.IndexOf("else if (Input.GetKeyDown(KeyCode.Escape) || _touch.PausePressed) _paused = !_paused;", StringComparison.Ordinal));
    }

    private static Waterfall Fall(double width) => new Waterfall("falaise_x", "riviere_x", 100, 50, 0, -1, width, 15.5, 5, 1.2);

    [Theory]
    [InlineData(WaterfallLooks.MinWidth)]
    [InlineData(4.2)]
    [InlineData(WaterfallLooks.MaxWidth)]
    public void Le_rideau_de_glace_a_la_largeur_de_la_nappe_a_mi_hauteur(double width)
    {
        Waterfall fall = Fall(width);
        double sheet = IceFallLooks.SheetWidthAtMidHeight(fall);
        // La nappe d'été à mi-hauteur : t = √½ sur la parabole Lip × (1 − t²).
        Assert.Equal(width * (1 + WaterfallLooks.Widen * Math.Sqrt(0.5)), sheet, 9);
        Assert.True(sheet > width && sheet < width * (1 + WaterfallLooks.Widen));
        IceFallPose pose = IceFallLooks.Pose(fall, IceFallLooks.ModelSize);
        Assert.Equal(sheet, pose.Width * IceFallLooks.CurtainShare, 9);
        // Le V3.23.17 mettait tout le modèle à la largeur de la nappe à t = ½ : son rideau était nettement plus étroit que la nappe.
        double before = width * (1 + WaterfallLooks.Widen / 2) * IceFallLooks.CurtainShare;
        Assert.True(before < 0.6 * sheet);
        // Toujours d'aplomb : de la lèvre à Sink sous l'eau, épaisseur à la plus petite échelle, l'avant du pied au pied de la nappe.
        Assert.Equal(15.5 + IceFallLooks.Sink, pose.Height, 9);
        double k = Math.Min(pose.Width / IceFallLooks.ModelSize.Long, pose.Height / IceFallLooks.ModelSize.Height);
        Assert.Equal(IceFallLooks.ModelSize.Short * k, pose.Depth, 9);
        Assert.Equal(fall.FootZ, pose.Z - pose.Depth / 2, 9);
    }

    [Fact]
    public void La_glace_est_teintee_d_un_bleu_glace_pale()
    {
        (double r, double g, double b) = IceFallLooks.Tint;
        Assert.True(b >= g && g > r, "bleu : plus de bleu que de vert, plus de vert que de rouge");
        Assert.True(r >= 0.7 && b <= 1.0, "pâle : jamais sombre ni saturé");
        Assert.True(IceFallLooks.CurtainShare > 0.4 && IceFallLooks.CurtainShare < 1);
        string cascade = Read("unity", "Assets", "EdS", "Editor", "EdsStyle.Cascade.cs"), build = Read("unity", "Assets", "EdS", "Editor", "EdsStyle.Construction.cs");
        Assert.Contains("IceFallLooks.Tint.R", cascade, StringComparison.Ordinal);
        Assert.Contains("\"_BaseColor\", \"_Color\"", cascade, StringComparison.Ordinal);
        // Préparation avant construction : une matière déjà faite reçoit aussi la teinte (sans refaire l'étape ni le modèle).
        Assert.Contains("changed |= IceFallTintForBuild(notes);", build, StringComparison.Ordinal);
    }

    // --- 4. Engager un mercenaire ------------------------------------------------------------------------------------------------

    [Fact]
    public void Places_prises_l_engagement_est_refuse_avec_un_message_clair_et_rien_ne_change()
    {
        // Sauvegarde d'essai par défaut : Gaspard et Cendre tiennent les deux places (Brisecanne recruté attend).
        AdventureSession a = Open((string?)null);
        SavedCompanions before = a.World.Companions;
        Assert.Equal(2, before.Slots);
        Assert.Equal(new[] { "companion.gaspard", "companion.cendre" }, before.Active);
        long money = a.World.Money;
        Assert.True(a.World.NoFreeCompanionPlace);
        // Relecture indépendante de la PR #393 : aucun mercenaire actif (Gaspard, Cendre) : le motif ne promet pas un renvoi impossible.
        string expected = "Tes places sont prises (Gaspard, Cendre) : ouvre la Troupe (G) pour libérer une place.";   // V3.23.22 : renvoie à l'écran Troupe
        Assert.All(a.Mercenaries(), m => Assert.Equal(expected, m.Refusal));   // boutons grisés, motif sur chaque carte (noms, pas « {0} »)
        a.DrainMessages();
        Assert.False(a.HireMercenary("companion.aveline"));
        Assert.Equal(money, a.World.Money);
        Assert.Same(before, a.World.Companions);   // refus atomique
        Assert.Equal(expected, a.MercenaryNote);
        Assert.Contains(expected, a.DrainMessages());
    }

    [Fact]
    public void Au_lieu_de_la_Guilde_une_place_est_libre_et_le_mercenaire_engage_suit()
    {
        AdventureSession a = Open("guilde");
        SavedCompanions troop = a.World.Companions;
        Assert.Equal(new[] { "companion.gaspard" }, troop.Active);   // Cendre attend, toujours recrutée
        Assert.NotNull(troop.Find("companion.cendre"));
        long money = a.World.Money;
        Assert.Null(a.Mercenaries().First(m => m.Id == "companion.aveline").Refusal);
        Assert.True(a.HireMercenary("companion.aveline"));
        Assert.Equal(money - 300, a.World.Money);
        Assert.Equal(new[] { "companion.gaspard", "companion.aveline" }, a.World.Companions.Active);
        Assert.Equal("Aveline Dorne rejoint ta troupe (300 cuivre de paie). Il te suit dès maintenant.", a.MercenaryNote);
        Assert.True(a.Mercenaries().First(m => m.Id == "companion.aveline").Hired);
        // Les deux places prises : le suivant est refusé, avec les noms.
        Assert.False(a.HireMercenary("companion.hadrien"));
        Assert.Equal("Tes places sont prises (Gaspard, Aveline Dorne) : ouvre la Troupe (G) pour libérer une place, ou renvoie un mercenaire.",
            a.MercenaryNote);   // un mercenaire actif peut être renvoyé : le motif le propose
        // Renvoyée : sa place se libère, le message le dit aussi.
        Assert.True(a.DismissMercenary("companion.aveline"));
        Assert.StartsWith("Aveline Dorne quitte ta troupe.", a.MercenaryNote, StringComparison.Ordinal);
        Assert.False(a.World.NoFreeCompanionPlace);
    }

    [Fact]
    public void Le_tableau_ecrit_le_resultat_de_l_engagement()
    {
        string merc = Read("unity", "Assets", "EdS", "Game", "AdventureBook.Mercenaries.cs");
        Assert.Contains("_mercNote = _session.MercenaryNote;", merc, StringComparison.Ordinal);
        Assert.Contains("_boardHint.Value = noted ? _mercNote", merc, StringComparison.Ordinal);
    }

    // --- 5. Le texte des cartes du tableau -----------------------------------------------------------------------------------------

    [Fact]
    public void Les_descriptions_des_mercenaires_tiennent_dans_leur_carte()
    {
        AdventureSession a = Open((string?)null);
        foreach (MercenaryOffer m in a.Mercenaries())
            Assert.True(BookLayout.CardLines(m.Summary, 13, 700) <= 2, m.Name + " : " + BookLayout.CardLines(m.Summary, 13, 700) + " lignes");
        Assert.True(BookLayout.CardTextLeft + BookLayout.CardTextWidth(700) + BookLayout.CardTextGap <= BookLayout.CardButtonLeft(700) + 1e-9);
        string merc = Read("unity", "Assets", "EdS", "Game", "AdventureBook.Mercenaries.cs"), guild = Read("unity", "Assets", "EdS", "Game", "AdventureBook.Guild.cs");
        Assert.Contains("FitGuildCard(row, 700f, MercenaryCardHeight);", merc, StringComparison.Ordinal);
        Assert.Contains("FitGuildCard(row, 700f, 92f);", guild, StringComparison.Ordinal);
        Assert.Contains("float width = (float)BookLayout.CardTextWidth(cardWidth);", merc, StringComparison.Ordinal);
        Assert.Contains("row.Objective.ShrinksToFit = true;", merc, StringComparison.Ordinal);
        Assert.Contains("bool used = !_mercShown && index < _boardData.Count;", guild, StringComparison.Ordinal);
    }

    // --- 6. Le lieu d'essai d'une rare pose ses faits ----------------------------------------------------------------------------

    [Fact]
    public void Le_lieu_du_Heraut_sans_visage_pose_le_fait_qu_il_demande()
    {
        Assert.Equal(new[] { "fact.chef.vaincu" }, EssaiSave.RareFacts(Data, "heraut_sans_visage"));
        Assert.Empty(EssaiSave.RareFacts(Data, "givre_crin"));
        EssaiSaveResult result = EssaiSave.Build(Data, Scenarios, "rare-heraut_sans_visage", At2320);
        Assert.Contains("fact.chef.vaincu", result.Save.Character!.Story.Facts);
        Assert.Contains(result.Summary, l => l.StartsWith("Rare « heraut_sans_visage » : présente", StringComparison.Ordinal));
    }

    [Fact]
    public void Le_motif_places_prises_ne_propose_le_renvoi_que_s_il_est_possible()
    {
        Assert.Equal("text.ui.v323.companion.refused.no_free_slot", AdventureSession.NoFreeSlotKey(mercenaryActive: true));
        Assert.Equal("text.ui.v323.companion.refused.no_free_slot_no_mercenary", AdventureSession.NoFreeSlotKey(mercenaryActive: false));
        string game = Read("unity", "Assets", "EdS", "Game", "EdsGame.cs"), stage = Read("unity", "Assets", "EdS", "Game", "StoryStage.cs");
        // En pause, Échap reprend le jeu (la légende ne passe pas avant) ; X n'agit qu'hors pause (free).
        Assert.Contains("_stage != null && !_paused && _stage.CaptionShown", game, StringComparison.Ordinal);
        Assert.Contains("bool calm = !TalentsOpen && !_paused", game, StringComparison.Ordinal);
        Assert.True(stage.IndexOf("if (!free || _wake >= 0f && _wake < StandAt) return;", StringComparison.Ordinal)
            < stage.IndexOf("if (CaptionShown && Input.GetKeyDown(KeyCode.X)) DismissCaption();", StringComparison.Ordinal));
    }
}
