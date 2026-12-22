using System.Text.Json.Nodes;
using EdS.Data.Dungeons;
using EdS.Data.Exploration;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Validation;
using EdS.Data.Zones;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>
/// Essai joué du 21 décembre 2026 (docs/ESSAI_JOUE_2026-12-21.md), partie jeu : la touche d'action va au plus proche entre découvertes et
/// donjons, l'indication dit toujours ce qu'elle fait ; la pierre de l'Héroïque de chaque donjon se lance vraiment ; un compagnon qui suit la
/// troupe se tait au combat, le seau à la main et pendant une course héroïque.
/// </summary>
[Trait("Category", "World")]
public sealed class Essai2112Tests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_e2112_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private static DungeonBook Book => V321DonjonsTests.Book;

    private static ZoneDefinition Zone(string id) => V321DonjonsTests.Linked.Single(z => z.Id == id);

    private static GroundVector V(double x, double z) => new(Fixed.FromRaw((long)Math.Round(x * 10_000)), Fixed.FromRaw((long)Math.Round(z * 10_000)));

    private static double Meters(GroundVector a, GroundVector b) => Math.Sqrt(Math.Pow((a.X.Raw - b.X.Raw) / 1e4, 2) + Math.Pow((a.Z.Raw - b.Z.Raw) / 1e4, 2));

    /// <summary>L'aventure ouverte dans <paramref name="zone"/>, le héros exactement en (<paramref name="x"/> ; <paramref name="z"/>), données livrées.</summary>
    private AdventureSession At(string zone, double x, double z, params string[] consumed)
    {
        Directory.CreateDirectory(_folder);
        string path = Path.Combine(_folder, Guid.NewGuid().ToString("N") + ".json");
        ZoneDefinition def = Zone(zone);
        var resume = new SavedResume(def.SafePoints[0].Id, null, new SavedResumePosition(V(x, z), V(0, 1)));
        SaveStore.Write(path, new WorldSave(zone, 0, 0, new[] { PlayerCharacters.PlacesKey }.Concat(consumed), V321DonjonsMondeTests.HeroAt(20), resume: resume));
        AdventureSession a = AdventureSession.Load(DataDirectory, ScenariosDirectory, path);
        a.Advance(0.05);
        a.DrainMessages();
        GroundVector me = a.World.Zone.Engine.View(a.World.CombatantId).Position!.Value;
        Assert.True(Meters(me, V(x, z)) < 0.05, $"{zone} : le héros est en {me}, pas en ({x} ; {z}).");
        return a;
    }

    private static bool Free(CombatSpace space, double x, double z)
    {
        const double r = 0.5;
        if (x < space.Min.X.Raw / 1e4 + r || x > space.Max.X.Raw / 1e4 - r || z < space.Min.Z.Raw / 1e4 + r || z > space.Max.Z.Raw / 1e4 - r) return false;
        GroundVector p = V(x, z);
        return !space.Obstacles.Any(o => new ConvexPolygon(o.Points).OverlapsCircle(p.X.Raw, p.Z.Raw, (long)(r * 10_000)));
    }

    /// <summary>Places (pas de 0,5 m) où l'on va à pied depuis le premier point sûr de la zone.</summary>
    private static HashSet<(int X, int Z)> Walkable(ZoneDefinition zone)
    {
        CombatSpace space = zone.Setup.Space!;
        GroundVector from = zone.SafePoints[0].Position;
        var start = ((int)Math.Round(from.X.Raw / 5e3), (int)Math.Round(from.Z.Raw / 5e3));
        var seen = new HashSet<(int X, int Z)> { start };
        var queue = new Queue<(int X, int Z)>(seen);
        while (queue.Count > 0)
        {
            (int x, int z) = queue.Dequeue();
            foreach ((int dx, int dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                if (!seen.Contains((x + dx, z + dz)) && Free(space, (x + dx) / 2.0, (z + dz) / 2.0))
                {
                    seen.Add((x + dx, z + dz));
                    queue.Enqueue((x + dx, z + dz));
                }
        }
        return seen;
    }

    public static IEnumerable<object[]> Dungeons() => V321DonjonsTests.Book.Dungeons.Select(d => new object[] { d.Id });

    // --- 1. La pierre de l'Héroïque ---------------------------------------------------------------------------------------------------

    [Fact]
    public void Les_sept_donjons_ont_une_pierre() => Assert.Equal(7, Book.Dungeons.Count(d => d.Heroic != null));

    [Theory]
    [MemberData(nameof(Dungeons))]
    public void Devant_chaque_pierre_une_place_libre_et_accessible_ou_F_lance_la_course(string id)
    {
        Dungeon d = Book.DungeonOf(id)!;
        ZoneDefinition zone = Zone(d.SealZone);
        GroundVector stone = d.Heroic!.Stone;
        double sx = stone.X.Raw / 1e4, sz = stone.Z.Raw / 1e4;
        HashSet<(int X, int Z)> walkable = Walkable(zone);
        // Les places à pied devant la pierre (0,7 à 2 m), où rien d'autre à toucher n'est plus près qu'elle.
        List<GroundVector> others = zone.Secrets.Select(s => s.Position).Append(d.Seal)
            .Concat(Book.TrapsIn(zone.Id).Select(t => t.Disarm.Position))
            .Concat(V321DonjonsTests.Exploration.All.Where(x => x.Zone == zone.Id).SelectMany(Places)).ToList();
        (int X, int Z)[] places = walkable.Where(c => Meters(V(c.X / 2.0, c.Z / 2.0), stone) is >= 0.7 and <= 2.0
                && others.All(o => Meters(V(c.X / 2.0, c.Z / 2.0), o) > Meters(V(c.X / 2.0, c.Z / 2.0), stone) + 0.05))
            .OrderBy(c => Math.Abs(Meters(V(c.X / 2.0, c.Z / 2.0), stone) - 1.3)).ThenBy(c => c.X).ThenBy(c => c.Z).ToArray();
        Assert.True(places.Length >= 4, $"{id} : {places.Length} place(s) seulement devant la pierre ({sx} ; {sz}).");

        // En jeu, avec les créatures de la zone et le dernier chef déjà vaincu : l'indication propose la course, et F la lance.
        AdventureSession a = At(zone.Id, places[0].X / 2.0, places[0].Z / 2.0, d.ChiefZone + "/boss/" + d.Chief);
        Assert.Equal((ActionKind.HeroicStone, id), (a.NearestAction!.Kind, a.NearestAction.Id));
        Assert.Null(a.ExplorationHint);
        Assert.Equal(string.Format(Texts.Get("text.ui.v3244.heroic.ready_hint"), a.HeroicStone!.Rules), a.DungeonHint);
        // Une bête déjà engagée tout près (le feu follet de la grotte, un bandit de la mine) : on la vainc d'abord, F le dit ; rien d'autre.
        if (a.Interact()) Assert.Equal(id, a.World.HeroicRun?.Dungeon);
        else
        {
            Assert.Contains(id, new[] { "cascade", "mine" });
            Assert.Equal(new[] { Texts.Get("text.ui.v3244.heroic.in_combat") }, a.DrainMessages());
        }
    }

    private static IEnumerable<GroundVector> Places(Discovery d) => d switch
    {
        Puzzle p => p.Elements.Select(e => e.Position),
        Hunt h => h.Steps.Append(h.Den).Select(s => s.Position),
        _ => new[] { d.Position },
    };

    [Fact]
    public void Validateur_refuse_une_pierre_a_portee_de_l_exploration_ou_collee_a_un_levier()
    {
        void Refused(int dungeon, double x, double z, string what)
        {
            DungeonLoadResult r = Read(root => root["data"]!["dungeons"]![dungeon]!["heroic"]!["stone"] = new JsonArray(x, z));
            Assert.False(r.IsValid, what);
            Assert.Contains(r.Report.Errors, e => e.Path == $"$.data.dungeons[{dungeon}].heroic.stone" && e.Code == ValidationCode.InvalidValue && e.Message.Contains(what, StringComparison.Ordinal));
        }
        Refused(3, -1.5, 5, "cierges_du_sacristain");   // la place d'avant, au milieu des cierges
        Refused(2, 0, 9, "gisants_de_la_galerie");   // la place d'avant, à 1,1 m du gisant de l'abbesse
        Refused(1, 1, 7.5, "fil_des_pilleurs");   // la place d'avant, à 0,7 m du levier
        // Frontière : à 3 m tout juste du quatrième cierge (−1 ; 7), acceptée ; à un dix-millième de moins, refusée.
        DungeonLoadResult edge = Read(root => root["data"]!["dungeons"]![3]!["heroic"]!["stone"] = new JsonArray(-1, 10));
        Assert.True(edge.IsValid, edge.Report.ToString());
        Refused(3, -1, 9.9999, "cierges_du_sacristain");
    }

    private static DungeonLoadResult Read(Action<JsonObject> change)
    {
        JsonObject root = JsonNode.Parse(File.ReadAllText(DungeonJsonReader.PathIn(DataDirectory)))!.AsObject();
        change(root);
        return DungeonJsonReader.Read(root.ToJsonString(), V321DonjonsTests.Linked, ItemsCatalog, Texts, ScenariosDirectory, ShippedData, V321DonjonsTests.Exploration);
    }

    // --- 1 bis. Le plus proche gagne ---------------------------------------------------------------------------------------------------

    /// <summary>
    /// Galeries du Seuil : le symbole « faille » (−5 ; 9,5) à 0,7 m du levier des lames (−4,5 ; 9) ; à la même distance
    /// des deux, l'énigme (premier genre).
    /// </summary>
    [Theory]
    [InlineData("zone.galeries_eclats", -5.5, 10.0, ActionKind.PuzzleElement, "symboles_de_l_envers/faille")]
    [InlineData("zone.galeries_eclats", -4.0, 8.6, ActionKind.Trap, "lames_de_cristal")]   // avant : l'énigme, toujours
    [InlineData("zone.galeries_eclats", -5.25, 8.75, ActionKind.PuzzleElement, "symboles_de_l_envers/faille")]   // à la même distance des deux
    [InlineData("zone.galeries_eclats", -5.2, 8.75, ActionKind.Trap, "lames_de_cristal")]   // cinq centimètres plus près du levier
    [InlineData("zone.crypte_chapelle", 4.5, 3.5, ActionKind.Seal, "chapelle")]   // avant : le levier, à 1,8 m, passait devant le sceau à 1,4 m
    [InlineData("zone.crypte_chapelle", 5.0, 4.0, ActionKind.Trap, "flechettes_du_caveau")]
    public void Le_plus_proche_gagne_et_l_indication_dit_ce_que_fait_la_touche(string zone, double x, double z, ActionKind kind, string id)
    {
        AdventureSession a = At(zone, x, z);
        ActionTarget target = a.NearestAction!;
        Assert.Equal((kind, id), (target.Kind, target.Id));
        // Une seule des deux indications parle : celle de la cible.
        Assert.Equal(target.IsDiscovery, a.ExplorationHint != null);
        Assert.Equal(target.IsDiscovery, a.DungeonHint == null);
        Assert.Equal((target.IsDiscovery, !target.IsDiscovery), (a.DiscoveryInReach, a.DungeonInReach));
        // Et la touche agit sur la cible, et sur rien d'autre.
        PuzzleState? before = kind == ActionKind.PuzzleElement ? a.World.PuzzleStateOf(id.Split('/')[0]) : null;
        int armed = a.Traps.Count(t => t.Armed);
        a.Interact();
        if (kind == ActionKind.Trap) Assert.False(a.Traps.Single(t => t.Trap.Id == id).Armed);
        else Assert.Equal(armed, a.Traps.Count(t => t.Armed));
        if (before != null) Assert.NotSame(before, a.World.PuzzleStateOf(id.Split('/')[0]));
    }

    [Fact]
    public void Ordre_des_genres_stable_et_un_seul_choix_pour_l_indication_et_la_touche()
    {
        Assert.Equal(new[] { "Treasure", "EngravedStone", "PuzzleElement", "Trace", "Bell", "Echo", "Trap", "HeroicStone", "Seal" }, Enum.GetNames<ActionKind>());
        string game = Source("EdsGame.cs"), core = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "src", "EdS.Runtime", "AdventureSession.cs"));
        Assert.Contains("a.ExplorationHint ?? a.DungeonHint", game, StringComparison.Ordinal);
        Assert.Contains("if (NearestAction is ActionTarget near) return near.IsDiscovery ? InteractDiscovery() : InteractDungeon();", core, StringComparison.Ordinal);
    }

    // --- 1 ter. Le compagnon qui suit se tait --------------------------------------------------------------------------------------------

    /// <summary>La partie « vallons-village » (Gaspard et Cendre actifs), changée par <paramref name="change"/>.</summary>
    private AdventureSession Village(Func<WorldSave, WorldSave>? change = null, Action<JsonObject>? raw = null)
    {
        Directory.CreateDirectory(_folder);
        JsonObject root = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "v3.23.3", "vallons-village.json")))!.AsObject();
        raw?.Invoke(root);
        string path = Path.Combine(_folder, Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(path, root.ToJsonString());
        SaveLoadResult read = SaveJsonReader.ReadFile(path);
        Assert.True(read.IsValid, read.Report.ToString());
        if (change != null) SaveStore.Write(path, change(read.Save!));
        AdventureSession a = AdventureSession.Load(DataDirectory, ScenariosDirectory, path);
        for (int i = 0; i < 400; i++) a.Advance(0.05);
        a.DrainMessages();
        return a;
    }

    private static WorldSave Racing(WorldSave s) => new(s.Zone, s.WorldTick, s.Sessions, s.Consumed,
        s.Character!.WithHeroic(new SavedHeroic(Array.Empty<SavedHeroicRecord>(), new SavedHeroicRun("chapelle", "noir_complet", 0), Array.Empty<string>())),
        sectors: s.Sectors, resume: s.Resume);

    private static void Awaited(JsonObject root)
    {
        // La piste des rôdeurs à son retour : « parle à Gaspard » (comme V32310EssaiTests).
        JsonObject quests = root["data"]!["character"]!["story"]!["quests"]!.AsObject();
        const string quest = "quest.v27.piste_des_rodeurs";
        var all = quests.Select(q => (q.Key, Value: q.Value!.DeepClone())).Where(q => q.Key != quest)
            .Append((Key: quest, Value: (JsonNode)new JsonObject { ["step"] = "retour", ["progress"] = 0 })).OrderBy(q => q.Key, StringComparer.Ordinal).ToList();
        quests.Clear();
        foreach ((string key, JsonNode value) in all) quests[key] = value;
    }

    private static double ToGaspard(AdventureSession a) =>
        Meters(a.World.Zone.Engine.View(a.World.CombatantId).Position!.Value, a.World.NpcPosition(a.World.Narrative!.Book.Npc("npc.gaspard")));

    [Fact]
    public void Compagnon_actif_hors_combat_en_dernier_sauf_une_quete_a_finir()
    {
        AdventureSession calm = Village();
        Assert.Equal(TroopSilence.None, calm.Silence);
        Assert.Null(calm.TroopSilenceText);
        Assert.False(calm.World.Narrative!.HasQuestBusiness("npc.gaspard"));
        Assert.NotEqual("npc.gaspard", calm.NpcInReach?.Id);   // jamais avant le reste
        Assert.Equal("npc.gaspard", calm.TroopNpcInReach?.Id);   // mais on lui parle quand rien d'autre n'est à portée

        AdventureSession awaited = Village(raw: Awaited);
        Assert.True(awaited.World.Narrative!.HasQuestBusiness("npc.gaspard"));
        Assert.Equal("npc.gaspard", awaited.NpcInReach?.Id);   // sa place normale
    }

    /// <summary>La même partie, le héros à l'entrée de la crypte de la chapelle (Gaspard et Cendre avec lui).</summary>
    private static void InCrypt(JsonObject root)
    {
        JsonObject data = root["data"]!.AsObject();
        data["zone"] = "zone.crypte_chapelle";
        data.Remove("resume");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]   // même attendu par une quête : F dit pourquoi
    public void Course_heroique_dans_son_donjon_F_ne_parle_pas_au_compagnon_et_dit_pourquoi(bool awaited)
    {
        // À l'écart de la porte et du sceau : rien d'autre à toucher.
        var aside = new SavedResume("sous_la_dalle", null, new SavedResumePosition(V(3.2, -0.8), V(0, 1)));
        AdventureSession a = Village(s => { WorldSave r = Racing(s); return new WorldSave(r.Zone, r.WorldTick, r.Sessions, r.Consumed, r.Character, sectors: r.Sectors, resume: aside); },
            root => { InCrypt(root); if (awaited) Awaited(root); });
        Assert.True(a.World.HeroicHere);
        Assert.NotNull(a.World.HeroicRun);
        Assert.True(a.World.NpcWithTroop(a.World.Narrative!.Book.Npc("npc.gaspard")));
        Assert.True(ToGaspard(a) <= 3, "Gaspard est bien à portée de parole");
        Assert.Equal(TroopSilence.Heroic, a.Silence);
        Assert.NotEqual("npc.gaspard", a.NpcInReach?.Id);
        Assert.Null(a.TroopNpcInReach);
        string why = string.Format(Texts.Get("text.ui.talk.troop.heroic"), "à Gaspard, le vieux garde");
        Assert.Equal(awaited ? why : null, a.TroopSilenceText);
        // La touche dit la même chose que l'indication.
        Assert.Null(a.NearestAction);
        Assert.Null(a.DoorInReach);
        Assert.False(a.Interact());
        Assert.Null(a.Dialogue);
        Assert.Equal(new[] { awaited ? why : Texts.Get("text.ui.nothing_here") }, a.DrainMessages());
    }

    [Fact]
    public void Course_heroique_hors_de_son_donjon_le_compagnon_attendu_repond()
    {
        AdventureSession a = Village(Racing, Awaited);
        Assert.NotNull(a.World.HeroicRun);
        Assert.False(a.World.HeroicHere);
        Assert.Equal(TroopSilence.None, a.Silence);
        Assert.Equal("npc.gaspard", a.NpcInReach?.Id);
        Assert.True(a.Interact());
        Assert.Equal("npc.gaspard", a.Dialogue?.Npc);
    }

    [Fact]
    public void A_qui_parle_la_touche_est_garde_un_tick_sans_rien_allouer_puis_refait()
    {
        AdventureSession a = Village(raw: Awaited);
        Assert.Equal("npc.gaspard", a.NpcInReach?.Id);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 200; i++) { _ = a.NpcInReach; _ = a.TroopNpcInReach; _ = a.Silence; _ = a.TroopSilenceText; }
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        // La troupe change entre deux ticks : le choix gardé ne ment pas.
        SavedCompanions troop = a.World.Companions;
        a.World.SetCompanionsForTest(new SavedCompanions(troop.Slots, troop.Recruited.Select(c => c.Id == "companion.gaspard" ? c.With(down: true) : c), troop.Active, troop.Former));
        Assert.NotEqual("npc.gaspard", a.NpcInReach?.Id);
        foreach (string key in new[] { "combat", "bucket", "heroic" }) Assert.Contains("{0}", Texts.Get("text.ui.talk.troop." + key), StringComparison.Ordinal);
        Assert.Contains("if (a.TroopSilenceText is string silent) return silent;", Source("EdsGame.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void En_plein_combat_F_ne_parle_pas_au_compagnon_meme_attendu()
    {
        AdventureSession a = Village(raw: Awaited);
        Assert.Equal("npc.gaspard", a.NpcInReach?.Id);
        // Le héros marche vers la bête la plus proche, jusqu'à être en plein combat, Gaspard sur ses talons.
        bool fought = false, said = false;
        for (int i = 0; i < 6000 && !a.World.IsDefeated; i++)
        {
            GroundVector me = a.World.Zone.Engine.View(a.World.CombatantId).Position!.Value;
            CombatantHere? beast = Beasts(a).OrderBy(b => Meters(me, b.At)).Cast<CombatantHere?>().FirstOrDefault();
            if (beast is CombatantHere b0)
            {
                double dx = (b0.At.X.Raw - me.X.Raw) / 1e4, dz = (b0.At.Z.Raw - me.Z.Raw) / 1e4, n = Math.Sqrt(dx * dx + dz * dz);
                if (n > 2) a.Combat.SetMove(dx, dz);
            }
            a.Advance(0.05);
            if (!a.World.InCombatForTravel) continue;
            fought = true;
            Assert.Equal(TroopSilence.Combat, a.Silence);
            Assert.NotEqual("npc.gaspard", a.NpcInReach?.Id);
            Assert.Null(a.TroopNpcInReach);
            if (ToGaspard(a) > 2.9) continue;
            Assert.Equal(string.Format(Texts.Get("text.ui.talk.troop.combat"), "à Gaspard, le vieux garde"), a.TroopSilenceText);
            said = true;
            break;
        }
        Assert.True(fought && said, "aucun combat atteint avec Gaspard à deux pas : l'essai ne prouve rien");
    }

    private readonly record struct CombatantHere(string Id, GroundVector At);

    private static IEnumerable<CombatantHere> Beasts(AdventureSession a) =>
        CombatDisplay.Others(a.World.Zone.Engine, a.World.CombatantId).Where(o => o.IsEnemy && o.View.IsPresent && !o.View.IsDead && o.View.Position != null)
            .Select(o => new CombatantHere(o.Id, o.View.Position!.Value));

    private static string Source(string file) => File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", file));

    // --- 5. L'Écho ---------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Scene_d_un_echo_l_indication_se_cache_l_aide_est_dans_la_fenetre()
    {
        Assert.Contains("if (a.Dialogue != null || a.EchoScene != null || _screens.Open", Source("EdsGame.cs"), StringComparison.Ordinal);
        string view = Source("EchoSceneView.cs");
        Assert.DoesNotContain("y + h + 4f", view, StringComparison.Ordinal);
        Assert.Contains("y + h - 54f, w - 540f, 32f), _hint", view, StringComparison.Ordinal);
        Assert.InRange(MemoryEchoLooks.Alpha(true), 0.4, 0.5);
        Assert.True(MemoryEchoLooks.Alpha(false) - MemoryEchoLooks.Alpha(true) >= 0.1, "regardé ou non, la différence se voit");
    }

    // --- 4. « Noir complet » ----------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Noir_complet_le_fond_tombe_l_entourage_du_heros_reste()
    {
        // Lumière sans source (ambiante, remplissage) : exposition comprise, un dixième au plus de celle d'avant.
        double far = HeroicLooks.DarkFill * Math.Pow(2, -HeroicLooks.DarkExposure);
        Assert.InRange(far, 0.03, 0.12);
        // La lanterne du héros : au moins aussi claire qu'avant près de lui, sur 8 m au moins.
        Assert.InRange(HeroicLooks.DarkLampIntensity * Math.Pow(2, -HeroicLooks.DarkExposure), 0.95, 1.2);
        Assert.InRange(CaveLooks.LampRange * HeroicLooks.DarkLampRange, 8, 12);
        // La brume noire ferme au-delà de la lanterne : les bêtes proches (12 m : la portée de combat) se devinent encore.
        Assert.InRange(CaveLooks.FogEnd * HeroicLooks.DarkFog, 12, 16);
        Assert.InRange(CaveLooks.FogStart * HeroicLooks.DarkFog, 2, 5);
        string world = Source("StyleWorld.cs");
        Assert.Contains("(float)CaveLooks.FillIntensity * fill", world, StringComparison.Ordinal);
        Assert.Contains("HeroicLooks.DarkLampRange", world, StringComparison.Ordinal);
    }
}
