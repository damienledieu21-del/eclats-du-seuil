using EdS.Data.Allies;
using EdS.Data.Saves;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.Simulation.Engine;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23.3 (essai en jeu du 14 décembre 2026, build de main ddc810c, sauvegarde d'essai « vallons-village » : Bastion niveau 25, Gaspard et
/// Cendre actifs, reprise place du village) : le panneau des compagnons montrait « cendre_v38 1/2 », le numéro montait sans cesse et Cendre
/// ne se voyait pas. La place d'entrée se cherchait pour une emprise de 0,4 m, mais Cendre (loup dressé) entre avec 0,6 m : à l'arrêt,
/// Gaspard (0,5 m) à 1 m de cette place la rendait occupée pour le moteur, qui refusait l'arrivée ; la même place était reprise chaque
/// seconde sous une identité nouvelle, jamais rendue : la session s'en vidait (1 023 → 65 en 17 min et demie), et le Grand Solitaire, les
/// événements, la corruption et les réapparitions n'y trouvaient plus de place. Sauvegarde d'essai copiée dans les données de test.
/// </summary>
[Trait("Category", "World")]
public sealed class V3233CendreTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v3233_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private AdventureSession Village()
    {
        Directory.CreateDirectory(_folder);
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Fixtures", "v3.23.3", "vallons-village.json"), Path.Combine(_folder, "partie.json"));
        return AdventureSession.Load(DataDirectory, Path.Combine(AppContext.BaseDirectory, "scenarios"), Path.Combine(_folder, "partie.json"));
    }

    private static void Idle(AdventureSession a, int ticks)
    {
        for (int i = 0; i < ticks; i++) a.Advance(0.05);
    }

    private static IEnumerable<string> Troop(CombatEngine e) =>
        e.CombatantIds.Where(id => id.StartsWith("cendre", StringComparison.Ordinal) || id.StartsWith("gaspard", StringComparison.Ordinal));

    [Fact]
    public void Cendre_entre_a_l_arret_a_cote_de_gaspard_sous_son_identite()
    {
        AdventureSession a = Village();
        Assert.Equal(new[] { "companion.gaspard", "companion.cendre" }, a.World.Companions.Active);
        Idle(a, 400);
        CombatEngine e = a.World.Zone.Engine;
        Assert.Equal(new[] { "gaspard", "cendre" }, a.World.CompanionsHere);
        Assert.Equal(new[] { "cendre", "gaspard" }, Troop(e).OrderBy(id => id, StringComparer.Ordinal));   // aucune « cendre_v2 », « cendre_v3 »…
        CombatantView cendre = e.View("cendre");
        Assert.True(cendre.IsPresent && !cendre.IsDead);
        Assert.Equal(0, a.World.CompanionRefusalsOf("companion.cendre"));
        // Sa place tient compte de son emprise (0,6 m) et de celle de Gaspard (0,5 m).
        CombatantView gaspard = e.View("gaspard");
        long dx = cendre.Position!.Value.X.Raw - gaspard.Position!.Value.X.Raw, dz = cendre.Position.Value.Z.Raw - gaspard.Position.Value.Z.Raw;
        Assert.True(dx * dx + dz * dz >= (long)(cendre.Radius!.Value.Raw + gaspard.Radius!.Value.Raw) * (cendre.Radius.Value.Raw + gaspard.Radius.Value.Raw));
        // Panneau : le nom du catalogue, jamais l'identifiant ; deux compagnons, « 1/2 ».
        IReadOnlyList<CompanionState> panel = a.Combat.Companions();
        Assert.Equal("Cendre 1/2", CompanionControls.Title(panel, 0, a.CompanionName));
        Assert.Equal("Gaspard 2/2", CompanionControls.Title(panel, 1, a.CompanionName));
    }

    [Fact]
    public void La_troupe_au_repos_ne_prend_plus_d_identite()
    {
        AdventureSession a = Village();
        Idle(a, 100);
        int left = a.World.Zone.Engine.IdentitiesLeft;
        Idle(a, 3000);   // deux minutes et demie à l'arrêt : avant, environ 140 identités prises par les essais de Cendre
        CombatEngine e = a.World.Zone.Engine;
        Assert.Equal(new[] { "cendre", "gaspard" }, Troop(e).OrderBy(id => id, StringComparer.Ordinal));
        Assert.Equal(left, e.IdentitiesLeft);
    }

    /// <summary>Une entrée de Cendre refusée par le moteur (posée sur le personnage : place occupée), suivie comme les siennes ; rend le tick de son entrée.</summary>
    private static long RefusedEntry(AdventureSession a, string fake)
    {
        WorldSession w = a.World;
        CombatEngine e = w.Zone.Engine;
        CompanionCatalog catalog = w.CompanionCatalog!;
        Assert.True(catalog.TryGet("companion.cendre", out CompanionSheet sheet));
        CombatantView me = e.View(w.CombatantId);
        long joined = e.CurrentTick;
        e.Join(CompanionCombat.Build(catalog, sheet, CompanionRules.LevelOf(w.Level), fake, w.CombatantId, me.Team, 0,
            new CombatantPlacement(me.Position!.Value, Fixed.FromRaw(6_000), me.Facing), checked(e.CurrentTick * e.TickMilliseconds)));
        w.TrackCompanionForTest(fake, "companion.cendre");
        for (int guard = 0; w.CompanionOfCombatant(fake) != null; guard++)
        {
            Assert.True(guard < 10, "refus relevé");
            a.Advance(0.05);
        }
        Assert.False(e.View(fake).IsPresent);
        return joined;
    }

    [Fact]
    public void Apres_un_refus_cendre_revient_une_seconde_plus_tard_a_une_place_libre()
    {
        Assert.Equal(new[] { 20, 40, 80, 160, 320, 640, 1200, 1200 }, Enumerable.Range(1, 8).Select(WorldSession.CompanionRetryDelay));
        AdventureSession a = Village();
        a.Advance(0.05);   // Gaspard entre ; Cendre au pas suivant
        CombatEngine e = a.World.Zone.Engine;
        Assert.DoesNotContain(e.CombatantIds, id => id.StartsWith("cendre", StringComparison.Ordinal));
        long joined = RefusedEntry(a, "cendre_refus1");
        Assert.Equal(1, a.World.CompanionRefusalsOf("companion.cendre"));
        int seen = e.CombatantIds.Count;
        while (e.CombatantIds.Count == seen && e.CurrentTick < joined + 200) a.Advance(0.05);
        Assert.Equal("cendre", e.CombatantIds.Last());
        Assert.True(e.View("cendre").ArrivalTick >= joined + WorldSession.CompanionRetryDelay(1));
        Idle(a, 2);
        Assert.True(e.View("cendre").IsPresent);
        Assert.Equal(0, a.World.CompanionRefusalsOf("companion.cendre"));   // arrivée admise : l'attente repart d'une seconde
    }

    [Fact]
    public void Des_refus_de_suite_s_arretent_a_la_borne_sans_prendre_d_identite()
    {
        AdventureSession a = Village();
        a.Advance(0.05);
        CombatEngine e = a.World.Zone.Engine;
        for (int k = 1; k <= WorldSession.MaxCompanionRefusals; k++)
        {
            RefusedEntry(a, "cendre_refus" + k);
            Assert.Equal(k, a.World.CompanionRefusalsOf("companion.cendre"));
            // Le pas qui relève le dernier refus annonce qu'elle renonce (message « … n'arrive pas à te rejoindre ici »).
            Assert.Equal(k == WorldSession.MaxCompanionRefusals, a.World.CompanionsStranded.Contains("companion.cendre"));
        }
        Assert.Equal(CompanionArrival.GaveUp, a.World.CompanionArrivalOf("companion.cendre"));
        Assert.Equal("Cendre ne peut pas venir ici", a.CompanionWaitingNote());
        int left = e.IdentitiesLeft;
        Idle(a, 2 * WorldSession.CompanionRetryMaxTicks);
        Assert.DoesNotContain("cendre", e.CombatantIds);   // la session n'essaie plus : Cendre reviendra à la session suivante
        Assert.Equal(left, e.IdentitiesLeft);
        Assert.Equal(new[] { "gaspard" }, a.World.CompanionsHere);
    }

    [Fact]
    public void Panneau_des_compagnons_et_note_de_l_arene_dans_Unity()
    {
        // Le motif d'un refus de l'arène se lit même sur une épreuve déjà réussie (le bouton est alors grisé : aucun message sinon).
        Assert.Equal("Meilleur temps : 1 min · 2 victoires · Approchez-vous d'Edwige.",
            ArenaEntry.NoteOf("Meilleur temps : 1 min · 2 victoires", "Approchez-vous d'Edwige."));
        Assert.Equal("Approchez-vous d'Edwige.", ArenaEntry.NoteOf("", "Approchez-vous d'Edwige."));
        Assert.Equal("Meilleur temps : 1 min", ArenaEntry.NoteOf("Meilleur temps : 1 min", ""));
        // Sans nom du catalogue, le nom d'affichage de l'identifiant, sans sa vie suivante ; jamais l'identifiant brut.
        Assert.Equal("", CompanionControls.Title(Array.Empty<CompanionState>(), 0, null));
        var shown = new[] { new CompanionState(new CombatantView { Id = "cendre_v38" }), new CompanionState(new CombatantView { Id = "gaspard" }) };
        Assert.Equal("Cendre 1/2", CompanionControls.Title(shown, 0, _ => null));
        Assert.Equal("Gaspard 2/2", CompanionControls.Title(shown, 7, null));
        Assert.Equal("Cendre", CompanionControls.Title(shown.Take(1).ToList(), 0, _ => ""));
        string root = Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game");
        string hud = File.ReadAllText(Path.Combine(root, "HudView.cs"));
        Assert.Contains("_companionName.Value = CompanionControls.Title(companions, selected, names, note);", hud);
        Assert.Contains("_adventure.CompanionWaitingNote()", File.ReadAllText(Path.Combine(root, "EdsGame.cs")));
        // Revue Codex de la PR #376 : la note montre le panneau même sans compagnon au combat (disposition et panneau), dans l'en-tête.
        Assert.Contains("|| !string.IsNullOrEmpty(_adventure?.CompanionWaitingNote()));", File.ReadAllText(Path.Combine(root, "EdsGame.cs")));
        Assert.Contains("bool shown = _layout != null && _layout.CompanionShown && (fighting || waits || noted);", hud);
        Assert.Contains("_companionName.Value = noted ? note : \"\";", hud);
        Assert.DoesNotContain("? c.Id + \" \"", hud);
        Assert.Contains("_adventure.CompanionName(id)", File.ReadAllText(Path.Combine(root, "EdsGame.cs")));
        Assert.Contains("row.Note.Value = e.Note;", File.ReadAllText(Path.Combine(root, "AdventureBook.Arena.cs")));
    }

    [Fact]
    public void Chaque_compagnon_a_son_attente_cendre_refusee_ne_retient_pas_gaspard()
    {
        AdventureSession a = Village();
        WorldSession w = a.World;
        SavedCompanions troop = w.Companions;
        w.SetCompanionsForTest(new SavedCompanions(troop.Slots, troop.Recruited, new[] { "companion.cendre", "companion.gaspard" }, troop.Former));
        for (int k = 0; k < 5; k++) w.MissCompanionForTest("companion.cendre", CompanionArrival.NoPlace);   // Cendre attend 320 ticks
        Assert.Equal(CompanionArrival.NoPlace, w.CompanionArrivalOf("companion.cendre"));
        Idle(a, 2);
        Assert.Equal(new[] { "gaspard" }, w.CompanionsHere);   // Gaspard entre tout de suite, sans attendre Cendre
        Assert.Equal("Cendre cherche une place près de toi", a.CompanionWaitingNote());
        Assert.Equal("Gaspard · Cendre cherche une place près de toi", CompanionControls.Title(a.Combat.Companions(), 0, a.CompanionName, a.CompanionWaitingNote()));
        Idle(a, WorldSession.CompanionRetryDelay(5) + 5);
        Assert.Equal(new[] { "gaspard", "cendre" }, w.CompanionsHere);
        Assert.Equal(CompanionArrival.Ready, w.CompanionArrivalOf("companion.cendre"));
        Assert.Null(a.CompanionWaitingNote());
    }

    [Fact]
    public void Un_mercenaire_renvoye_puis_reengage_repart_de_zero()
    {
        AdventureSession a = Village();
        WorldSession w = a.World;
        Idle(a, 3);
        // V3.23.21 : une place libre (sinon l'engagement est refusé, places prises).
        SavedCompanions troop = w.Companions;
        if (w.NoFreeCompanionPlace) w.SetCompanionsForTest(new SavedCompanions(troop.Slots, troop.Recruited, troop.Active.Take(troop.Slots - 1), troop.Former));
        (CompanionSheet Sheet, string? Refusal) offer = w.GuildMercenaries().First(m => m.Refusal is null);
        string id = offer.Sheet.Id;
        Assert.Null(w.HireMercenary(id));
        for (int k = 0; k < WorldSession.MaxCompanionRefusals; k++) w.MissCompanionForTest(id, CompanionArrival.Refused);
        Assert.Equal(CompanionArrival.GaveUp, w.CompanionArrivalOf(id));
        Assert.Null(w.DismissMercenary(id));
        Assert.Equal(0, w.CompanionRefusalsOf(id));
        Assert.Equal(CompanionArrival.Ready, w.CompanionArrivalOf(id));
        Assert.Null(w.HireMercenary(id));
        Assert.Equal(0, w.CompanionRefusalsOf(id));
    }

    [Fact]
    public void Seule_dans_la_troupe_cendre_sans_place_a_sa_note_sans_compagnon_au_combat()
    {
        AdventureSession a = Village();
        WorldSession w = a.World;
        SavedCompanions troop = w.Companions;
        w.SetCompanionsForTest(new SavedCompanions(troop.Slots, troop.Recruited, new[] { "companion.cendre" }, troop.Former));
        for (int k = 0; k < 5; k++) w.MissCompanionForTest("companion.cendre", CompanionArrival.NoPlace);
        Idle(a, 2);
        Assert.Empty(w.CompanionsHere);
        Assert.Empty(a.Combat.Companions());   // aucun compagnon au combat : le panneau ne tient qu'à la note
        Assert.Equal("Cendre cherche une place près de toi", a.CompanionWaitingNote());
    }
}
