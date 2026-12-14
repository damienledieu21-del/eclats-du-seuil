using EdS.Data.Allies;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;
using EdS.Data.WorldBosses;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23.1 (décision de Damien du 14 décembre 2026) : le second compagnon qui attend au point de repli pendant le combat contre le Grand
/// Solitaire est montré (corps posé à <see cref="WorldSession.CompanionFallback"/>, ligne grisée « Nom — attend au point de repli » dans le
/// panneau des compagnons). Règles portables (<see cref="WaitingCompanions"/>), textes épinglés, et structure des scripts Unity (rien ne se
/// voit depuis les tests : mêmes contrôles de texte que pour les autres vues, par exemple <c>FishingView</c>).
/// </summary>
[Trait("Category", "World")]
public class V3231CompagnonRepliTests
{
    private static string Unity(string file) => File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", file));

    private static TextCatalog Texts => StoryJsonReader.ReadTextsFile(StoryJsonReader.TextsPathIn(DataDirectory)).Texts!;

    /// <summary>Corps d'une méthode ou d'un membre : du premier <paramref name="from"/> jusqu'au premier <paramref name="to"/> qui le suit.</summary>
    private static string Between(string source, string from, string to)
    {
        int a = source.IndexOf(from, StringComparison.Ordinal);
        Assert.True(a >= 0, from);
        int b = source.IndexOf(to, a + from.Length, StringComparison.Ordinal);
        Assert.True(b > a, to);
        return source.Substring(a, b - a);
    }

    [Fact]
    public void Textes_la_ligne_du_repli_et_la_version_du_contenu()
    {
        Assert.Equal("{0} — attend au point de repli", Texts.Get("text.ui.v323.companion.waiting"));
        Assert.Equal("0.57.0-provisoire", Texts.ContentVersion);
    }

    [Fact]
    public void Le_second_compagnon_attend_au_point_de_repli_et_la_regle_le_nomme()
    {
        CompanionCatalog catalog = V323SolitaireMondeTests.Companions.Value;
        RosterResult one = CompanionRules.Recruit(catalog, new SavedCompanions(2, null, null), "companion.aveline", new RecruitContext(false, "g", 10_000, _ => 0));
        RosterResult two = CompanionRules.Recruit(catalog, one.Roster, "companion.hadrien", new RecruitContext(false, "sss", 10_000, _ => 0));
        Assert.True(two.Accepted, two.Reason);
        (WorldBossOccurrence occ, string safePoint) = V323SolitaireMondeTests.OnHisWayForTest();
        SavedCharacter hero = PlayerCharacters.Create("bastion", "class.bastion", Progression).WithCompanions(two.Roster);
        WorldSession w = GrandSolitaireMondeTests.Open(new WorldSave("zone.vallons", 0, 0, new[] { PlayerCharacters.PlacesKey }, hero), safePoint);
        w.UseCompanions(catalog);
        GrandSolitaireMondeTests.At(w, occ.SignsStartMs + 1000);
        for (int k = 0; k < 6; k++) w.Step();
        // Avant le combat : personne n'attend, rien à montrer.
        Assert.Null(w.CompanionFallback);
        Assert.Empty(WaitingCompanions.Build(catalog, w.CompanionsAtFallback, new GroundVector(Fixed.Zero, Fixed.Zero), "{0}"));
        WorldBossEvent e = w.WorldBossNow("grand_solitaire")!;
        long t = e.AppearMs;
        while (w.WorldBossForm("grand_solitaire") is null && t < e.LimitAtMs) GrandSolitaireMondeTests.At(w, t += 1000);
        for (int k = 0; k < 3; k++) w.Step();
        Assert.Equal(new[] { "companion.hadrien" }, w.CompanionsAtFallback);
        GroundVector fallback = w.CompanionFallback!.Value;
        Assert.Equal(GrandSolitaireMondeTests.Boss.Fallback, fallback);
        IReadOnlyList<WaitingCompanion> waiting = WaitingCompanions.Build(catalog, w.CompanionsAtFallback, fallback, Texts.Get("text.ui.v323.companion.waiting"));
        WaitingCompanion hadrien = Assert.Single(waiting);
        Assert.Equal(("companion.hadrien", "hadrien", "Hadrien Fosse"), (hadrien.Id, hadrien.CombatantId, hadrien.Name));
        Assert.Equal("Hadrien Fosse — attend au point de repli", hadrien.Line);
        Assert.Equal((fallback.X.Raw / 10000.0, fallback.Z.Raw / 10000.0), (hadrien.X, hadrien.Z));
        // Le même corps qu'au combat : le genre vient de l'identifiant de combattant ; celui qui attend ne combat pas, donc ne reçoit aucun ordre.
        Assert.Equal(StyleRules.ForCombatant(hadrien.CombatantId, false), StyleRules.ForCombatant("hadrien", false));
        Assert.DoesNotContain(hadrien.CombatantId, w.CompanionsHere);
        Assert.DoesNotContain(w.Zone.Engine.CombatantIds, id => id == hadrien.CombatantId && w.Zone.Engine.View(id).IsPresent);
        // Un identifiant inconnu du catalogue est ignoré, l'ordre de la troupe est gardé.
        Assert.Equal(new[] { "companion.hadrien", "companion.aveline" },
            WaitingCompanions.Build(catalog, new[] { "companion.hadrien", "companion.inconnu", "companion.aveline" }, fallback, "{0}").Select(x => x.Id));
    }

    [Fact]
    public void Unity_corps_pose_au_repli_meme_modele_sans_materiau_par_instance_ni_allocation_par_image()
    {
        string view = Unity("CompanionFallbackView.cs");
        // Même modèle qu'au combat : le genre du combattant (ForCombatant) puis StyleLook.Dress, comme l'arène et la foule des secteurs.
        Assert.Contains("StyleRules.ForCombatant(id, false)", view, StringComparison.Ordinal);
        Assert.Contains("StyleLook.Dress(body, slot, id,", view, StringComparison.Ordinal);
        // Un matériau partagé par tous, jamais une copie par instance.
        Assert.DoesNotContain("new Material(", view, StringComparison.Ordinal);
        Assert.DoesNotContain(".material ", view, StringComparison.Ordinal);
        Assert.DoesNotContain(".materials", view, StringComparison.Ordinal);
        Assert.Contains("private static Material _shared;", view, StringComparison.Ordinal);
        Assert.Contains("sharedMaterial = _shared", view, StringComparison.Ordinal);
        // Posé à CompanionFallback (par la session), immobile : le corps n'est déplacé que si son rang change ; pas de Rigidbody ni de collision.
        Assert.Contains("a.CompanionsWaiting()", view, StringComparison.Ordinal);
        Assert.Contains("(float)w.X", view, StringComparison.Ordinal);
        Assert.Contains("Object.Destroy(body.GetComponent<Collider>())", view, StringComparison.Ordinal);
        Assert.DoesNotContain("Rigidbody", view, StringComparison.Ordinal);
        // Sans allocation par image : aucun new/ToString/Format/concaténation dans Sync ni de LINQ.
        string sync = Between(view, "public void Sync(", "private Shown Make(");
        Assert.DoesNotContain("new List", sync, StringComparison.Ordinal);
        Assert.DoesNotContain("new Dictionary", sync, StringComparison.Ordinal);
        Assert.DoesNotContain("ToString(", sync, StringComparison.Ordinal);
        Assert.DoesNotContain("string.Format", sync, StringComparison.Ordinal);
        Assert.DoesNotContain("Instantiate", sync, StringComparison.Ordinal);
        Assert.DoesNotContain(".Where(", sync, StringComparison.Ordinal);
        Assert.DoesNotContain("foreach (WaitingCompanion", sync, StringComparison.Ordinal);   // boucle indexée sur l'interface
        // Il disparaît quand il n'attend plus (corps caché, gardé), et à la zone suivante les corps sont rendus.
        Assert.Contains("s.Body.SetActive(false)", sync, StringComparison.Ordinal);
        Assert.Contains("public void Forget()", view, StringComparison.Ordinal);
        Assert.Contains("Object.Destroy(_bodies[id].Body)", view, StringComparison.Ordinal);
    }

    [Fact]
    public void Unity_branchement_dans_le_jeu_changement_de_zone_et_fin_de_partie()
    {
        string game = Unity("EdsGame.cs");
        Assert.Contains("private CompanionFallbackView _companionFallback;", game, StringComparison.Ordinal);
        Assert.Contains("_companionFallback.Sync(a, _arena.Player, GameDelta);", game, StringComparison.Ordinal);
        int forget = game.IndexOf("_companionFallback?.Forget();", StringComparison.Ordinal);
        Assert.True(forget > 0 && forget < game.IndexOf("SpaceView.ForgetZoneModels();", StringComparison.Ordinal), "cache vidé au changement de zone");
        Assert.Contains("_companionFallback?.Destroy();", game, StringComparison.Ordinal);
        Assert.Contains("_adventure?.CompanionsWaitingText", game, StringComparison.Ordinal);
    }

    [Fact]
    public void Unity_ligne_grisee_non_selectionnable_dans_le_panneau_des_compagnons()
    {
        string hud = Unity("HudView.cs");
        string panel = Between(hud, "public void Companions(", "/// <summary>Clé de comparaison");
        // Un texte (jamais une case de l'ordre, un bouton ou une image cliquable), grisé, montré seulement menu fermé (la place des cases).
        Assert.Contains("_companionWaiting = Text(_screen,", panel, StringComparison.Ordinal);
        Assert.Contains("UiKit.Alpha(UiV21Art.Parchment, 0.55f)", panel, StringComparison.Ordinal);
        Assert.Contains("shown && !menuOpen && !string.IsNullOrEmpty(waiting)", panel, StringComparison.Ordinal);
        Assert.DoesNotContain("_companionWaiting.Rect.gameObject.AddComponent", panel, StringComparison.Ordinal);
        // Il n'entre pas dans la sélection : le compte des compagnons, le « 1/2 » et les cases ne regardent que la liste des combattants.
        Assert.Contains("companions.Count >= 2", panel, StringComparison.Ordinal);
        Assert.DoesNotContain("waiting.", panel.Replace("string.IsNullOrEmpty(waiting)", ""), StringComparison.Ordinal);
        string session = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "src", "EdS.Runtime", "AdventureSession.Companions.cs"));
        Assert.Contains("text.ui.v323.companion.waiting", session, StringComparison.Ordinal);
    }
}
