using System.Text;
using EdS.Data.Allies;
using EdS.Data.Saves;
using EdS.Runtime;
using EdS.Tools.Saves;
using EdS.World;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23.22 (décision de Damien du 19 décembre 2026, 0 h 45) : un écran « Troupe » pour choisir qui suit le héros, au lieu d'un bouton
/// « Engager à la place de… » à la Guilde. Constat de l'essai : avec Gaspard et Cendre sur les deux places, on ne pouvait ni engager un
/// mercenaire ni prendre Brisecanne, et aucun écran ne choisissait qui suit. Règles pures (suivre, attendre, refus atomiques), session
/// du monde (combat, sortie de la session), écran (lignes, places, textes qui tiennent), touche G, lieu d'essai « troupe ». Aucun changement
/// de format : la troupe active était déjà sauvegardée (<c>companions.active</c>, sauvegarde v20).
/// </summary>
[Trait("Category", "World")]
public class V32322TroupeTests
{
    private static readonly string Data = Path.Combine(AppContext.BaseDirectory, "data", "v0");
    private static readonly string Scenarios = Path.Combine(AppContext.BaseDirectory, "scenarios");
    private const string Gaspard = "companion.gaspard", Cendre = "companion.cendre", Brisecanne = "companion.brisecanne", Aveline = "companion.aveline";

    private static string Read(params string[] parts) => File.ReadAllText(Path.Combine(new[] { Lot93UnityPackageTests.Root }.Concat(parts).ToArray()));

    private static SavedCompanion C(string id, bool down = false) => new SavedCompanion(id, 7, 3, null, down);

    private static SavedCompanions Full() =>
        new SavedCompanions(2, new[] { C(Gaspard), C(Cendre), C(Brisecanne) }, new[] { Gaspard, Cendre });

    private static (AdventureSession Adventure, string Path) Open(string? lieu)
    {
        EssaiSaveResult result = lieu is null ? EssaiSave.Build(Data, Scenarios) : EssaiSave.Build(Data, Scenarios, lieu);
        string folder = Path.Combine(Path.GetTempPath(), "eds_v32322_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "essai.json");
        File.WriteAllText(path, result.Text, new UTF8Encoding(false));
        AdventureSession a = AdventureSession.Load(Data, Scenarios, path);
        a.Advance(0.1);
        return (a, path);
    }

    // --- 1. Règles pures -----------------------------------------------------------------------------------------------------------

    [Fact]
    public void Attendre_libere_la_place_et_garde_le_compagnon_dans_la_troupe()
    {
        SavedCompanions troop = Full();
        RosterResult r = CompanionRules.Wait(troop, Gaspard);
        Assert.True(r.Accepted);
        Assert.Equal(new[] { Cendre }, r.Roster.Active);
        Assert.Equal(troop.Recruited, r.Roster.Recruited);   // lien, estime, trait gardés
        Assert.Equal(troop.Slots, r.Roster.Slots);           // le nombre de places ne change jamais ici
        RosterResult f = CompanionRules.Follow(r.Roster, Brisecanne);
        Assert.True(f.Accepted);
        Assert.Equal(new[] { Cendre, Brisecanne }, f.Roster.Active);   // la place libre est prise à la fin
        Assert.Equal(troop.Slots, f.Roster.Slots);
    }

    [Theory]
    [InlineData("follow", Brisecanne, "noFreeSlot")]
    [InlineData("follow", Gaspard, CompanionRules.AlreadyFollowing)]
    [InlineData("follow", Aveline, "notRecruited")]
    [InlineData("wait", Brisecanne, CompanionRules.AlreadyWaiting)]
    [InlineData("wait", Aveline, "notRecruited")]
    public void Refus_atomiques_de_la_troupe(string op, string id, string reason)
    {
        SavedCompanions troop = Full();
        RosterResult r = op == "follow" ? CompanionRules.Follow(troop, id) : CompanionRules.Wait(troop, id);
        Assert.Equal(reason, r.Reason);
        Assert.Same(troop, r.Roster);
    }

    [Fact]
    public void A_terre_il_ne_suit_pas_mais_peut_attendre()
    {
        var troop = new SavedCompanions(2, new[] { C(Gaspard, down: true), C(Brisecanne, down: true) }, new[] { Gaspard });
        RosterResult follow = CompanionRules.Follow(troop, Brisecanne);
        Assert.Equal(CompanionRules.CompanionDown, follow.Reason);   // une place est libre, mais il est à terre jusqu'à la halte
        Assert.Same(troop, follow.Roster);
        RosterResult wait = CompanionRules.Wait(troop, Gaspard);
        Assert.True(wait.Accepted);
        Assert.Empty(wait.Roster.Active);
        Assert.True(wait.Roster.Find(Gaspard)!.Down);   // attendre ne relève personne : seule la halte le fait
    }

    [Fact]
    public void Une_place_seulement_avant_la_deuxieme()
    {
        var troop = new SavedCompanions(1, new[] { C(Gaspard), C(Cendre) }, new[] { Gaspard });
        Assert.Equal("noFreeSlot", CompanionRules.Follow(troop, Cendre).Reason);
        SavedCompanions swapped = CompanionRules.Follow(CompanionRules.Wait(troop, Gaspard).Roster, Cendre).Roster;
        Assert.Equal(new[] { Cendre }, swapped.Active);
        Assert.Equal(1, swapped.Slots);
    }

    // --- 2. Lignes de l'écran (règle pure) -----------------------------------------------------------------------------------------

    [Fact]
    public void Lignes_de_l_ecran_etats_boutons_et_motifs()
    {
        (AdventureSession a, _) = Open(null);
        CompanionCatalog catalog = a.Companions!;
        var troop = new SavedCompanions(2, new[] { C(Brisecanne), C(Gaspard), C(Cendre, down: true) }, new[] { Gaspard, Cendre });
        IReadOnlyList<TroopMember> rows = TroopRoster.Build(catalog, troop, inCombat: false, a.Text);
        // V3.23.23 : ordre stable de la troupe sauvegardée (par identifiant), plus « ceux qui suivent d'abord ».
        Assert.Equal(new[] { Brisecanne, Cendre, Gaspard }, rows.Select(r => r.Id));
        Assert.Equal(new[] { TroopState.Waits, TroopState.Down, TroopState.Follows }, rows.Select(r => r.State));
        Assert.Equal(new[] { "Suivre", "Attendre", "Attendre" }, rows.Select(r => r.Action));
        Assert.Equal(new[] { "Attend", "À terre jusqu'à la halte", "Te suit · place 1" }, rows.Select(r => r.StateText));
        Assert.Equal("Héros · contrôle de passage", rows[2].Kind);
        Assert.Equal("Bête · chien de chasse", rows[0].Kind);
        Assert.True(rows[2].CanAct);
        Assert.True(rows[1].CanAct);   // à terre, il peut attendre (sa place se libère)
        Assert.Equal("Places prises : fais d'abord attendre un compagnon.", rows[0].Refusal);
        IReadOnlyList<TroopMember> fight = TroopRoster.Build(catalog, troop, inCombat: true, a.Text);
        Assert.All(fight, r => Assert.Equal("Pas pendant un combat : éloigne-toi des ennemis.", r.Refusal));
        var free = new SavedCompanions(2, new[] { C(Gaspard), C(Brisecanne, down: true) }, new[] { Gaspard });
        Assert.Equal("À terre : il se relèvera à la prochaine halte.", TroopRoster.Build(catalog, free, false, a.Text).Single(r => r.Id == Brisecanne).Refusal);
    }

    [Fact]
    public void Les_textes_tiennent_dans_les_cartes()
    {
        (AdventureSession a, _) = Open(null);
        foreach (string key in new[] { "text.ui.v32322.troop.no_free_slot", "text.ui.v323.companion.refused.in_combat", "text.ui.v323.companion.refused.companion_down" })
            Assert.True(BookLayout.CardNoteFits(a.Text(key), 98), key);   // note sous le bouton, corps 12, sans rétrécir
        foreach (CompanionSheet s in a.Companions!.Companions)
        {
            Assert.True(BookLayout.CardLines(s.Summary, 13, 700) <= 2, s.Name + " : " + BookLayout.CardLines(s.Summary, 13, 700) + " lignes");
            string kind = string.Format(a.Text("text.ui.v32322.troop.kind"), a.Text(TroopRoster.KindKey(s.Kind)), s.Role);
            Assert.True(BookLayout.CardLines(kind, 13, 700) == 1, kind);
        }
        foreach (string key in new[] { "text.ui.v32322.troop.follows", "text.ui.v32322.troop.waits", "text.ui.v32322.troop.down" })
            Assert.True(BookLayout.CardLines(a.Text(key), 13, 700) == 1, key);
        Assert.True(BookLayout.CardLines(string.Format(a.Text("text.ui.v32323.troop.follows_slot"), 2), 13, 700) == 1);   // V3.23.23
        Assert.True(BookLayout.CardTextLeft + BookLayout.CardTextWidth(700) + BookLayout.CardTextGap <= BookLayout.CardButtonLeft(700) + 1e-9);
        // Relecture indépendante de la PR #394 : l'aide ne rétrécit pas ; deux lignes au plus en corps 16 dans 1 376.
        Assert.True(JournalLayout.Lines(a.Text("text.ui.v32322.troop.hint"), 16, 1376) <= 2);
        string troop = Read("unity", "Assets", "EdS", "Game", "AdventureBook.Troop.cs");
        Assert.Contains("TroopHintFont = 16f, TroopHintWidth = 1376f", troop, StringComparison.Ordinal);
        Assert.DoesNotContain("_troopHint.ShrinksToFit", troop, StringComparison.Ordinal);
    }

    [Fact]
    public void Decision_du_19_decembre_a_la_halte_seuls_ceux_qui_suivent_gagnent_du_lien()
    {
        (AdventureSession a, _) = Open(null);
        CompanionCatalog catalog = a.Companions!;
        SavedCompanions camped = CompanionRules.Camp(catalog, Full());
        Assert.Equal(7 + catalog.Bond.CampGain, camped.Find(Gaspard)!.Bond);
        Assert.Equal(7 + catalog.Bond.CampGain, camped.Find(Cendre)!.Bond);
        Assert.Equal(7, camped.Find(Brisecanne)!.Bond);   // il attend : pas de lien
        Assert.Contains("seuls ceux qui te suivent gagnent du lien", a.Text("text.ui.v32322.troop.hint"), StringComparison.Ordinal);
    }

    // --- 3. Session du monde et sauvegarde -----------------------------------------------------------------------------------------

    [Fact]
    public void Lieu_troupe_troupe_pleine_puis_on_choisit_qui_suit_et_c_est_sauvegarde()
    {
        (AdventureSession a, string path) = Open(EssaiSave.TroopPlace);
        SavedCompanions start = a.World.Companions;
        Assert.Equal(2, start.Slots);
        Assert.Equal(new[] { Gaspard, Cendre }, start.Active);
        Assert.NotNull(start.Find(Brisecanne));
        Assert.NotNull(start.Find(Aveline));
        Assert.False(a.World.InCombat);
        Assert.Equal("Places : 2/2", a.TroopSlotsText);
        IReadOnlyList<TroopMember> rows = a.Troop();
        Assert.Equal(new[] { Aveline, Brisecanne, Cendre, Gaspard }, rows.Select(r => r.Id));   // V3.23.23 : ordre stable de la troupe sauvegardée
        Assert.Equal(start.Recruited.Select(c => c.Id), rows.Select(r => r.Id));
        Assert.Equal("Mercenaire · lame", rows.First(r => r.Id == Aveline).Kind);
        Assert.All(rows.Where(r => !r.Following), r => Assert.False(r.CanAct));
        Assert.Same(rows, a.Troop());   // gardée tant que la troupe ne change pas

        // Places prises : Suivre est refusé sans rien changer, avec le motif.
        a.DrainMessages();
        Assert.False(a.FollowCompanion(Brisecanne));
        Assert.Same(start, a.World.Companions);
        Assert.Equal("Places prises : fais d'abord attendre un compagnon.", a.TroopNote);
        Assert.Contains(a.TroopNote, a.DrainMessages());
        // La Guilde renvoie vers la Troupe.
        Assert.Equal("Tes places sont prises (Gaspard, Cendre) : ouvre la Troupe (G) pour libérer une place.", a.Mercenaries().First(m => m.Id == "companion.hadrien").Refusal);

        // Cendre attend, Brisecanne suit.
        a.Advance(1);
        Assert.Contains(a.World.CompanionsHere, c => a.World.CompanionOfCombatant(c) == Cendre);
        Assert.True(a.WaitCompanion(Cendre));
        Assert.Equal("Cendre attend : sa place est libre.", a.TroopNote);
        Assert.DoesNotContain(a.World.CompanionsHere, c => a.World.CompanionOfCombatant(c) == Cendre);   // elle quitte la session
        Assert.Equal("Places : 1/2", a.TroopSlotsText);
        Assert.True(a.FollowCompanion(Brisecanne));
        Assert.Equal("Brisecanne te suit.", a.TroopNote);
        Assert.Equal(new[] { Gaspard, Brisecanne }, a.World.Companions.Active);
        a.Advance(3);
        Assert.Contains(a.World.CompanionsHere, c => a.World.CompanionOfCombatant(c) == Brisecanne);   // il entre derrière le héros

        // Gaspard attend : le PNJ retourne à son poste ; Aveline (mercenaire engagée) prend sa place.
        Assert.True(a.WaitCompanion(Gaspard));
        Assert.True(a.FollowCompanion(Aveline));
        Assert.Equal(new[] { Brisecanne, Aveline }, a.World.Companions.Active);
        Assert.Equal(CompanionRules.AlreadyWaiting, a.World.WaitCompanion(Cendre));

        // Sauvegardé tel quel (companions.active, sans changement de format), relu à l'identique.
        a.Save();
        AdventureSession again = AdventureSession.Load(Data, Scenarios, path);
        Assert.Equal(new[] { Brisecanne, Aveline }, again.World.Companions.Active);
        Assert.Equal(4, again.World.Companions.Recruited.Count);
    }

    [Fact]
    public void Compagnon_inconnu_refuse()
    {
        (AdventureSession a, _) = Open(null);
        SavedCompanions before = a.World.Companions;
        Assert.Equal("unknownCompanion", a.World.FollowCompanion("companion.personne"));
        Assert.Equal("unknownCompanion", a.World.WaitCompanion("companion.personne"));
        Assert.Same(before, a.World.Companions);
    }

    // --- 4. Unity : onglet, touche, écran ------------------------------------------------------------------------------------------

    [Fact]
    public void Onglet_Troupe_touche_G_et_ecran()
    {
        Assert.Equal("G", KeyBindings.TroopKey);
        Assert.Contains(("G", "troupe"), KeyBindings.In(KeyContext.Exploration));
        Assert.Contains(("G", "troupe"), KeyBindings.In(KeyContext.Panel));
        Assert.Equal(2, HudTextsV21.BookTabs.ToList().IndexOf("text.ui.tab.troop"));   // à côté de Personnage et Compétences
        string game = Read("unity", "Assets", "EdS", "Game", "EdsGame.cs"), book = Read("unity", "Assets", "EdS", "Game", "AdventureBook.cs"),
            troop = Read("unity", "Assets", "EdS", "Game", "AdventureBook.Troop.cs"), screens = Read("unity", "Assets", "EdS", "Game", "AdventureScreens.cs");
        Assert.Contains("Enum.Parse(typeof(KeyCode), KeyBindings.TroopKey)", game, StringComparison.Ordinal);
        Assert.Contains("if (Input.GetKeyDown(TroopKeyCode)) _screens.Toggle(AdventureScreens.Panel.Troop);", game, StringComparison.Ordinal);
        Assert.Contains("Arena, Troop, Chronicle }", screens, StringComparison.Ordinal);
        Assert.Contains("BuildTroop(Page(AdventureScreens.Panel.Troop));", book, StringComparison.Ordinal);
        Assert.Contains("case AdventureScreens.Panel.Troop: RefreshTroop(a); break;", book, StringComparison.Ordinal);
        Assert.Contains("FitGuildCard(row, TroopCardWidth, TroopCardHeight);", troop, StringComparison.Ordinal);
        Assert.Contains("if (m.Following) _session.WaitCompanion(m.Id);", troop, StringComparison.Ordinal);
        Assert.Contains("row.Note.Value = m.Refusal ?? \"\";", troop, StringComparison.Ordinal);
    }
}
