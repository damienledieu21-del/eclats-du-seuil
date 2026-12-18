using System.Text;
using System.Text.Json.Nodes;
using EdS.Data.Saves;
using EdS.Data.Zones;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.Tools.Saves;
using EdS.World;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23.14 (essai en jeu du 17 décembre 2026 et demandes du même soir) : outil d'essai (Grand Solitaire selon l'heure réelle, étapes du
/// procès de Mâchefer, rares nommées), porte des galeries sous les pierres avant le défi de la source, glace du lac dessinée, note des
/// cartes de la Fosse.
/// </summary>
[Trait("Category", "World")]
public sealed class V32314EssaiTests
{
    private static readonly string Data = Path.Combine(AppContext.BaseDirectory, "data", "v0");
    private static readonly string Scenarios = Path.Combine(AppContext.BaseDirectory, "scenarios");

    /// <summary>Jeudi 17 décembre 2026 (heure de Paris) : 23 h 10 (signes de 23 h 08 min 49 s), 23 h 20 (il erre), 22 h (rien).</summary>
    private const long At2310 = 1797545400, At2320 = 1797546000, At2200 = 1797541200;

    /// <summary>15 juillet 2027, midi à Paris : l'été (glace non praticable).</summary>
    private static readonly long Summer = EssaiSave.ParisToUtc(new DateTime(2027, 7, 15, 12, 0, 0));

    private static AdventureSession Open(EssaiSaveResult result, long? civil)
    {
        string folder = Path.Combine(Path.GetTempPath(), "eds_v32314e_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "essai.json");
        File.WriteAllText(path, result.Text, new UTF8Encoding(false));
        return civil is long c ? AdventureSession.LoadAt(Data, Scenarios, path, c) : AdventureSession.Load(Data, Scenarios, path);
    }

    private static double Distance(GroundVector a, GroundVector b) => Math.Sqrt(Math.Pow((a.X.Raw - b.X.Raw) / 1e4, 2) + Math.Pow((a.Z.Raw - b.Z.Raw) / 1e4, 2));

    private static void Steps(AdventureSession a, long civil, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            a.SetCivilTime(civil);
            a.Advance(0.05);
        }
    }

    // --- 3. Le Grand Solitaire ------------------------------------------------------------------------------------------------------

    /// <summary>Pendant ses signes (23 h 10) : à plus de 30 m de son point d'émergence (pré des loups), face à lui ; il y apparaît bien.</summary>
    [Fact]
    public void Solitaire_pendant_les_signes_au_dela_de_la_garde_du_point_d_emergence()
    {
        EssaiSaveResult result = EssaiSave.Build(Data, Scenarios, EssaiSave.SolitairePlace, At2310);
        SavedResumePosition spot = result.Save.Resume!.Position!;
        var site = new GroundVector(EdS.Domain.Numerics.Fixed.FromInt(-10), EdS.Domain.Numerics.Fixed.FromInt(30));
        Assert.InRange(Distance(spot.At, site), 31.9, 38.1);
        Assert.Contains(result.Summary, l => l.Contains("SIGNES en cours", StringComparison.Ordinal) && l.Contains("pre_des_loups", StringComparison.Ordinal));
        // Rejoué jusqu'à l'apparition, le héros immobile à sa place : il émerge au pré des loups, à plus de 30 m.
        AdventureSession a = Open(result, At2310);
        Steps(a, At2310, 20);
        Assert.Equal(spot.Facing, a.ResumedAtPlace);
        for (long t = At2310; t < 1797545515; t++) Steps(a, t, 20);
        WorldBossEvent e = a.World.WorldBossEvents[0]!;
        Assert.Equal(WorldBossStage.Roaming, e.Stage);
        Assert.Equal("pre_des_loups", e.Site.Id);
    }

    /// <summary>Pendant qu'il erre (23 h 20) : à environ 25 m de lui, face à lui ; sa forme entre dans le moteur au chargement.</summary>
    [Fact]
    public void Solitaire_qui_erre_le_heros_a_25_m_et_le_combat_s_engage()
    {
        EssaiSaveResult result = EssaiSave.Build(Data, Scenarios, EssaiSave.SolitairePlace, At2320);
        Assert.Contains(result.Summary, l => l.StartsWith("Grand Solitaire : Roaming", StringComparison.Ordinal) && l.Contains("combat engagé au chargement", StringComparison.Ordinal));
        AdventureSession a = Open(result, At2320);
        Steps(a, At2320, 20);
        WorldBossEvent e = a.World.WorldBossEvents[0]!;
        Assert.True(e.Engaged, "forme engagée");
        Assert.NotNull(a.World.WorldBossForm("grand_solitaire"));
        GroundVector hero = a.World.Zone.Engine.View(a.World.CombatantId).Position!.Value;
        Assert.InRange(Distance(hero, e.Position), 15, 30);
        // Aucune créature hostile à moins de 15 m (hors le boss).
        Assert.DoesNotContain(EssaiSave.Hostiles(a), h => Distance(h, hero) < EssaiSave.CreatureClearMeters);
    }

    /// <summary>Sans venue en cours ni proche : l'outil le dit et donne la prochaine (ici 23 h 08), sans rien écrire.</summary>
    [Fact]
    public void Solitaire_sans_venue_proche_la_prochaine_est_dite()
    {
        var error = new StringWriter();
        string path = Path.Combine(Path.GetTempPath(), "eds_v32314_" + Guid.NewGuid().ToString("N"), "s.json");
        int code = EssaiSave.Run(new[] { path, "--lieu", "solitaire", "--heure", "2026-12-17T22:00", "--data", Data, "--scenarios", Scenarios }, new StringWriter(), error);
        Assert.Equal(1, code);
        Assert.Contains("Aucune venue du Grand Solitaire en cours ni proche", error.ToString(), StringComparison.Ordinal);
        Assert.Contains("Prochaine : signes jeudi 17 décembre 2026, 23 h 08", error.ToString(), StringComparison.Ordinal);
        Assert.False(File.Exists(path));
        Assert.Throws<ArgumentException>(() => EssaiSave.Build(Data, Scenarios, EssaiSave.SolitairePlace, null));
        _ = At2200;
    }

    // --- 7. Étapes du procès et rares nommées ----------------------------------------------------------------------------------------

    /// <summary>Le lieu « proces-doyen » : étape « bourse », bourse et lettre au sac, découverte de la cache, maître Josse à portée de parole.</summary>
    [Fact]
    public void Proces_doyen_a_la_bonne_etape_avec_ses_objets()
    {
        EssaiSaveResult result = EssaiSave.Build(Data, Scenarios, "proces-doyen");
        SavedStory story = result.Save.Character!.Story;
        Assert.Equal("bourse", story.Quests["quest.v323.proces_de_machefer"].Step);
        Assert.Equal("quest.v323.proces_de_machefer", story.Tracked);
        Assert.Contains("fact.v323.machefer.marche", story.Facts);
        Assert.Contains("fact.v323.machefer.parle", story.Facts);
        Assert.Contains("discovery.v323.cache_de_machefer", story.Discoveries);
        AdventureSession a = Open(result, null);
        a.Advance(0.5);
        Assert.Equal(1, a.World.Inventory.Count("item.v323.bourse_des_fermes"));
        Assert.Equal(1, a.World.Inventory.Count("item.v323.lettre_au_sceau"));
        Assert.Equal("npc.doyen", a.NpcInReach?.Id);
        // Les étapes « lettre » et « verdict » : la lettre seule, puis rien.
        Assert.Equal(new[] { ("item.v323.lettre_au_sceau", 1) }, EssaiSave.ActiveStepItems(a.World.Narrative!.Book, "quest.v323.proces_de_machefer", "lettre"));
        Assert.Empty(EssaiSave.ActiveStepItems(a.World.Narrative!.Book, "quest.v323.proces_de_machefer", "verdict"));
        foreach (string id in new[] { "proces-thibaut", "proces-doyen", "proces-capitaine", "proces-verdict", "proces-verdict-sans" })
            Assert.Contains(EssaiSave.Places, p => p.Id == id && p.ActiveStep != null);
    }

    /// <summary>Un lieu par rare nommée du catalogue ; « givre_crin » (hiver, la nuit) vient à l'heure choisie, la partie rechargée la montre.</summary>
    [Fact]
    public void Rare_givre_crin_presente_et_un_lieu_par_rare_du_catalogue()
    {
        var catalogue = JsonNode.Parse(File.ReadAllText(Path.Combine(Data, "world", "rares.json")))!["data"]!["rares"]!.AsArray().Select(r => r!["id"]!.GetValue<string>());
        Assert.Equal(catalogue, EssaiSave.RareIds);
        foreach (string r in EssaiSave.RareIds) Assert.Contains(EssaiSave.Places, p => p.Id == EssaiSave.RarePrefix + r);
        EssaiSaveResult result = EssaiSave.Build(Data, Scenarios, "rare-givre_crin", At2320);
        Assert.Contains(result.Summary, l => l.StartsWith("Rare « givre_crin » : présente", StringComparison.Ordinal));
        AdventureSession a = Open(result, At2320);
        for (int i = 0; i < 400 && !a.World.Zone.Engine.CombatantIds.Any(c => c.StartsWith("loup_rare_givre_crin", StringComparison.Ordinal)); i++) a.Advance(0.05);
        Assert.Contains(a.World.Zone.Engine.CombatantIds, c => c.StartsWith("loup_rare_givre_crin", StringComparison.Ordinal));
    }

    /// <summary>
    /// Ce qui manque est dit : la saison réelle (le Grand Groin ne vient qu'en automne). V3.23.21 : un fait demandé (le Héraut sans visage :
    /// <c>fact.chef.vaincu</c>) n'est plus un refus : le lieu de la rare le pose lui-même (<c>V32321PetitLotTests</c>).
    /// </summary>
    [Fact]
    public void Rare_impossible_l_outil_dit_ce_qui_manque()
    {
        var e1 = Assert.Throws<InvalidOperationException>(() => EssaiSave.Build(Data, Scenarios, "rare-grand_groin", At2320));
        Assert.Contains("il manque la saison : elle ne vient qu'en autumn", e1.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("le fait", e1.Message, StringComparison.Ordinal);
    }

    // --- 5. La porte des galeries avant le défi de la source -------------------------------------------------------------------------

    /// <summary>
    /// Sauvegarde « galeries » (devant la porte, dans le cercle de la source, 45 m) : F proposait toujours le défi ; la porte à portée passe
    /// maintenant avant lui : l'invite est celle de la porte, et F fait entrer dans les galeries.
    /// </summary>
    [Fact]
    public void Galeries_F_passe_la_porte_avant_le_defi_de_la_source()
    {
        AdventureSession a = Open(EssaiSave.Build(Data, Scenarios, "galeries"), null);
        a.Advance(0.5);
        Assert.True(a.SourceInReach, "dans le cercle de la source, à 2,5 m de la porte");
        // Un pas vers la porte (elle se passe à 2 m).
        Door door = a.World.Definition!.Doors.Single(d => d.To == "zone.galeries_seuil");
        for (int i = 0; i < 60 && a.DoorInReach is null; i++)
        {
            GroundVector me = a.World.Zone.Engine.View(a.World.CombatantId).Position!.Value;
            a.Combat.SetMove((door.Position.X.Raw - me.X.Raw) / 1e4, (door.Position.Z.Raw - me.Z.Raw) / 1e4);
            a.Advance(0.05);
        }
        a.Combat.SetMove(0, 0);
        Assert.NotNull(a.DoorInReach);
        Assert.True(a.DoorPassable(a.DoorInReach!));
        Assert.False(a.SourceInReach);
        Assert.Null(a.SourceHint);
        Assert.True(a.Interact());
        for (int i = 0; i < 40 && a.CurrentZone == AdventureSession.ZoneId; i++) a.Advance(0.05);
        Assert.Equal("zone.galeries_seuil", a.CurrentZone);
    }

    /// <summary>
    /// Relecture indépendante de la PR #386 : seule une porte qu'on peut passer passe avant le défi de la source ; une porte fermée (ici
    /// celles des lieux pas encore reconstruits des Vallons) ne l'est pas (<see cref="AdventureSession.DoorPassable"/>, mêmes refus que
    /// <c>UseDoor</c>).
    /// </summary>
    [Fact]
    public void Une_porte_fermee_ne_passe_pas_avant_le_defi()
    {
        AdventureSession a = Open(EssaiSave.Build(Data, Scenarios, "galeries"), null);
        a.Advance(0.5);
        var closed = a.World.Definition!.Doors.Where(d => a.World.DoorAwaitsRebuild(d.Id)).ToList();
        Assert.NotEmpty(closed);
        Assert.All(closed, d => Assert.False(a.DoorPassable(d), d.Id));
        Assert.Contains(a.World.Definition!.Doors, d => d.To == "zone.galeries_seuil" && a.DoorPassable(d));
    }

    /// <summary>
    /// Décision de Damien du 17 décembre 2026 : dans la ligne du haut, le Grand Solitaire passe en premier ; l'autre état du monde (ici la
    /// corruption des terres grises, devant les galeries) suit dans la même ligne au lieu de disparaître pendant la venue (relecture
    /// indépendante de la PR #386).
    /// </summary>
    [Fact]
    public void Ligne_du_haut_le_boss_puis_l_autre_etat_du_monde()
    {
        Assert.Equal("A · B", AdventureSession.StateLine("A", "B"));
        Assert.Equal("A", AdventureSession.StateLine("A", null));
        Assert.Equal("B", AdventureSession.StateLine(null, "B"));
        Assert.Null(AdventureSession.StateLine(null, null));
        AdventureSession a = Open(EssaiSave.Build(Data, Scenarios, "galeries"), At2310);
        Steps(a, At2310, 20);
        string boss = Assert.IsType<string>(a.WorldBossStatus);
        string other = Assert.IsType<string>(a.EventBanner ?? a.ScarLabel ?? a.CorruptionLabel);
        Assert.Equal(boss + " · " + other, a.WorldStateLine);
        Assert.StartsWith("Grand Solitaire : ", a.WorldStateLine, StringComparison.Ordinal);
        Assert.Same(a.WorldStateLine, a.WorldStateLine);   // même texte d'une image à l'autre
    }

    // --- 4. La glace du lac ------------------------------------------------------------------------------------------------------------

    /// <summary>La bande de glace contient le trou de pêche ; praticable l'hiver (nappe et trous montrés), pas l'été ; mailles de 2 m.</summary>
    [Fact]
    public void Glace_la_bande_est_dessinee_quand_le_passage_est_ouvert()
    {
        EssaiSaveResult result = EssaiSave.Build(Data, Scenarios, "glace");
        AdventureSession winter = Open(result, EssaiSave.WinterProbe);
        winter.Advance(0.2);
        var strip = Assert.Single(winter.IceStrips());
        Assert.True(winter.IceOpen);
        var cells = WinterLook.IceSheetCells(strip);
        Assert.Equal(10 * 181, cells.Count);   // 20 × 362 m
        Assert.Contains(cells, c => c.X0 <= 160 && 160 <= c.X1 && c.Z0 <= -1000 && -1000 <= c.Z1);
        Assert.True(WinterLook.IceHoleLift > WinterLook.IceSheetLift);
        AdventureSession summer = Open(result, Summer);
        summer.Advance(0.2);
        Assert.False(summer.IceOpen);
        string fishing = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "FishingView.cs"));
        Assert.Contains("BuildIceSheet(a)", fishing, StringComparison.Ordinal);
        Assert.Contains("(float)WinterLook.IceHoleLift", fishing, StringComparison.Ordinal);
    }

    // --- 6. La note des cartes de la Fosse ---------------------------------------------------------------------------------------------

    /// <summary>
    /// « Réussissez d'abord l'épreuve précédente. » tenait dans 36 de haut en corps 14 (deux lignes de 17 : la seconde coupée) ; la note
    /// prend maintenant toute la place sous le bouton (52 de haut, corps 12) : chaque motif de refus tient.
    /// </summary>
    [Fact]
    public void Fosse_chaque_note_tient_sous_le_bouton()
    {
        JsonObject texts = JsonNode.Parse(File.ReadAllText(Path.Combine(Data, "world", "texts", "fr.json")))!["data"]!["entries"]!.AsObject();
        var notes = texts.Where(t => t.Key.StartsWith("text.ui.v322.arena.refusal.", StringComparison.Ordinal)).Select(t => t.Value!.GetValue<string>()).ToList();
        Assert.True(notes.Count >= 10);
        string closed = texts["text.ui.v322.arena.refusal.notopened"]!.GetValue<string>();
        Assert.True(JournalLayout.Lines(closed, 14, BookLayout.CardNoteWidth) * BookLayout.CardLineHeight(14) > 36, "l'ancienne note (36 de haut, corps 14) coupait sa 2e ligne");
        Assert.Equal(52, BookLayout.CardNoteHeight(98));
        Assert.All(notes, n => Assert.True(BookLayout.CardNoteFits(n, 98), n));
        string arena = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "AdventureBook.Arena.cs"));
        Assert.Contains("BookLayout.CardNoteHeight(ArenaCardHeight)", arena, StringComparison.Ordinal);
    }
}
