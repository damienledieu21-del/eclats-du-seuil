using System.Text.Json.Nodes;
using EdS.Data.Allies;
using EdS.Data.Items;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.Simulation.Engine;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23.10 (essai en jeu du 15 décembre 2026, build de main 765c817) : bouton « Retirer » de la forge qui débordait, Gaspard en double au
/// feu de camp, chenil et Brisecanne absents de la ferme, juge et rivaux absents du concours de pêche. Le texte du souvenir par-dessus les
/// panneaux et le titre de la colonne des mercenaires sont dans Unity (OnGUI, uGUI) : vus à la compilation seulement ; le bouton de
/// l'épreuve de la Guilde est vérifié dans <see cref="V17GuildeTests"/>. Sauvegarde d'essai « vallons-village » de la V3.23.3 (Gaspard et
/// Cendre actifs, Brisecanne recruté), modifiée au besoin.
/// </summary>
[Trait("Category", "World")]
public sealed class V32310EssaiTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v32310_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    /// <summary>La partie « vallons-village », modifiée par <paramref name="change"/> (racine du fichier).</summary>
    private AdventureSession Village(Action<JsonObject>? change = null)
    {
        Directory.CreateDirectory(_folder);
        JsonObject root = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "v3.23.3", "vallons-village.json")))!.AsObject();
        change?.Invoke(root);
        string path = Path.Combine(_folder, "partie.json");
        File.WriteAllText(path, root.ToJsonString());
        var read = Data.Json.SaveJsonReader.ReadFile(path);
        Assert.True(read.IsValid, read.Report.ToString());   // une partie refusée deviendrait une nouvelle partie
        return AdventureSession.Load(DataDirectory, Path.Combine(AppContext.BaseDirectory, "scenarios"), path);
    }

    private static JsonObject Character(JsonObject root) => root["data"]!["character"]!.AsObject();

    private static void Idle(AdventureSession a, int ticks)
    {
        for (int i = 0; i < ticks; i++) a.Advance(0.05);
    }

    private static bool Inside(SpaceObstacle o, double x, double z)
    {
        bool inside = false;
        IReadOnlyList<GroundVector> p = o.Points;
        for (int i = 0, j = p.Count - 1; i < p.Count; j = i++)
        {
            double xi = p[i].X.Raw / 10000.0, zi = p[i].Z.Raw / 10000.0, xj = p[j].X.Raw / 10000.0, zj = p[j].Z.Raw / 10000.0;
            if ((zi > z) != (zj > z) && x < (xj - xi) * (z - zi) / (zj - zi) + xi) inside = !inside;
        }
        return inside;
    }

    /// <summary>Aucun obstacle de l'aire (eau du lac comprise) sous un disque de <paramref name="radius"/> m en (x ; z).</summary>
    private static void Clear(AdventureSession a, double x, double z, double radius, string what)
    {
        CombatSpace area = a.World.AreaSpace ?? a.World.Zone.Setup.Space!;
        for (int k = 0; k < 8; k++)
        {
            double px = x + radius * Math.Cos(k * Math.PI / 4), pz = z + radius * Math.Sin(k * Math.PI / 4);
            SpaceObstacle? hit = area.Obstacles.FirstOrDefault(o => Inside(o, px, pz) || Inside(o, x, z));
            Assert.True(hit is null, $"{what} en ({x} ; {z}) touche l'obstacle « {hit?.Id} »");
        }
    }

    // --- 1. Forge poussée : « Retirer » et « Briser » côte à côte, dans la ligne --------------------------------------------------------

    [Fact]
    public void Forge_retirer_et_briser_cote_a_cote_dans_la_ligne()
    {
        double w = ForgeLayout.SocketRowWidth;
        // De gauche à droite : le nom, « Briser », « Retirer » ; rien ne se chevauche, tout tient dans la ligne (et donc dans le cadre).
        Assert.True(ForgeLayout.NameWidth(w) >= 160, "le nom de la pierre garde de la place");
        Assert.True(ForgeLayout.TextLeft + ForgeLayout.NameWidth(w) <= ForgeLayout.BreakLeft(w));
        Assert.True(ForgeLayout.BreakLeft(w) + ForgeLayout.BreakWidth <= ForgeLayout.RemoveLeft(w));
        Assert.True(ForgeLayout.RemoveLeft(w) + ForgeLayout.RemoveWidth <= w);
        // La colonne de l'écran (AdventureBook.Home : ChestWidth) a la largeur de la règle.
        string home = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "AdventureBook.Home.cs"));
        Assert.Contains("ChestWidth = 460f", home, StringComparison.Ordinal);
        Assert.Equal(460, w);
        // Le défaut : l'ancien texte sur une ligne, dans l'ancien bouton de 110 px, ne tenait pas.
        Assert.False(ForgeLayout.Fits("Retirer · 1 argent 80 cuivre", 13, 110));
        Assert.True(ForgeLayout.Fits("Briser", ForgeLayout.BreakFont, ForgeLayout.BreakWidth));
        Assert.True(ForgeLayout.Fits("Sûr ?", ForgeLayout.BreakFont, ForgeLayout.BreakWidth));
    }

    [Fact]
    public void Forge_le_prix_de_chaque_pierre_tient_et_le_plus_long_possible_aussi()
    {
        AdventureSession a = Village();
        Assert.NotEmpty(ItemsCatalog.Forge.Gems);
        foreach (GemDefinition gem in ItemsCatalog.Forge.Gems)
        {
            string label = a.RemoveButtonText(gem.Item);
            Assert.StartsWith("Retirer\n", label, StringComparison.Ordinal);
            Assert.True(ForgeLayout.Fits(label, ForgeLayout.RemoveFont, ForgeLayout.RemoveWidth), $"« {label} » à sa taille");
        }
        Assert.Equal("Retirer\n1 ar 80 cu", a.RemoveButtonText(ItemsCatalog.Forge.Gems.First(g => g.RemoveMoney == 180).Item));
        // Le prix le plus long que le validateur accepte (int.MaxValue cuivre) tient, au plus petit du texte qui rétrécit.
        string longest = "Retirer\n" + ForgeLayout.ShortPrice(ForgeLayout.LongestRemovePrice, a.Text("text.ui.money.short.gold"),
            a.Text("text.ui.money.short.silver"), a.Text("text.ui.money.short.copper"));
        Assert.Equal("Retirer\n214748 or 36 ar 47 cu", longest);
        Assert.True(ForgeLayout.Fits(longest, ForgeLayout.RemoveFont, ForgeLayout.RemoveWidth, ForgeLayout.ShrinkFloor));
    }

    // --- 4. Un seul Gaspard : le PNJ suit la troupe quand le compagnon est actif --------------------------------------------------------

    [Fact]
    public void Gaspard_actif_un_seul_gaspard_le_pnj_suit_la_troupe()
    {
        AdventureSession a = Village();
        Idle(a, 400);
        WorldSession w = a.World;
        Assert.Contains("gaspard", w.CompanionsHere);
        Data.Story.Npc gaspard = a.World.Narrative!.Book.Npc("npc.gaspard");
        Assert.True(w.NpcWithTroop(gaspard));
        // Le PNJ est là où est le corps du compagnon, et n'a pas de corps de PNJ (pas « à son poste »).
        CombatantView body = w.Zone.Engine.View("gaspard");
        Assert.Equal(body.Position!.Value, w.NpcPosition(gaspard));
        Assert.True(w.NpcHere(gaspard));
        WorldMarker stage = Assert.Single(a.NpcStage(), n => n.Id == "npc.gaspard");
        Assert.False(stage.Present);
        // F ne lui parle pas avant le reste (aucune étape ne l'attend) ; à deux pas, rien d'autre à portée, F lui parle.
        Assert.NotEqual("npc.gaspard", a.NpcInReach?.Id);
        Assert.True(Distance(a, body.Position.Value) <= 2.9, "le compagnon attend à deux pas du héros arrêté");
        Assert.Equal("npc.gaspard", a.TroopNpcInReach?.Id);

        // Tombé (jusqu'à la halte) : il n'est plus dans la troupe active ; le PNJ est de nouveau à son poste, avec son corps.
        SavedCompanions roster = w.Companions;
        w.SetCompanionsForTest(new SavedCompanions(roster.Slots, roster.Recruited.Select(c => c.Id == "companion.gaspard" ? c.With(down: true) : c), roster.Active,
            roster.Former));
        Assert.False(w.NpcWithTroop(gaspard));
        Assert.NotEqual(body.Position.Value, w.NpcPosition(gaspard));
        Assert.Null(a.TroopNpcInReach);
    }

    private static double Distance(AdventureSession a, GroundVector at)
    {
        Assert.True(a.TryPlayerPosition(out double x, out double z));
        double dx = at.X.Raw / 10000.0 - x, dz = at.Z.Raw / 10000.0 - z;
        return Math.Sqrt(dx * dx + dz * dz);
    }

    /// <summary>Ajoute (ou remplace) une quête de la sauvegarde à l'étape <paramref name="step"/>, en gardant l'ordre ordinal des quêtes.</summary>
    private static void SetQuest(JsonObject root, string quest, string step)
    {
        JsonObject quests = Character(root)["story"]!["quests"]!.AsObject();
        var all = quests.Select(q => (q.Key, Value: q.Value!.DeepClone())).Where(q => q.Key != quest).ToList();
        all.Add((quest, new JsonObject { ["step"] = step, ["progress"] = 0 }));
        quests.Clear();
        foreach ((string key, JsonNode value) in all.OrderBy(q => q.Key, StringComparer.Ordinal)) quests[key] = value;
    }

    [Theory]
    [InlineData(false)]   // inactif : la seconde place est à Cendre
    [InlineData(true)]   // renvoyé : il a quitté la troupe
    public void Gaspard_inactif_ou_renvoye_est_a_son_poste(bool dismissed)
    {
        AdventureSession a = Village(root =>
        {
            JsonObject troop = Character(root)["companions"]!.AsObject();
            troop["active"] = new JsonArray("companion.cendre");
            if (!dismissed) return;
            JsonArray recruited = troop["recruited"]!.AsArray();
            JsonNode gaspard = recruited.First(n => (string)n!["id"]! == "companion.gaspard")!;
            recruited.Remove(gaspard);
            troop["former"] = new JsonArray(new JsonObject { ["id"] = "companion.gaspard", ["approval"] = 0, ["trait"] = null });
        });
        Idle(a, 400);
        Data.Story.Npc gaspard = a.World.Narrative!.Book.Npc("npc.gaspard");
        Assert.Equal(dismissed, a.World.Companions.FindFormer("companion.gaspard") != null);
        Assert.DoesNotContain("gaspard", a.World.CompanionsHere);
        Assert.False(a.World.NpcWithTroop(gaspard));
        Assert.Null(a.TroopNpcInReach);
        Assert.True(Assert.Single(a.NpcStage(), n => n.Id == "npc.gaspard").Present);   // son corps de PNJ, à son poste
    }

    [Fact]
    public void Gaspard_attendu_par_une_etape_F_lui_parle_avant_le_reste()
    {
        // La piste des rôdeurs à son retour : « parle à Gaspard ». Il suit la troupe ; F lui parle avant récolte, pêche, portes et fouille.
        AdventureSession a = Village(root => SetQuest(root, "quest.v27.piste_des_rodeurs", "retour"));
        Idle(a, 400);
        Assert.True(a.World.Narrative!.StepAwaits("npc.gaspard"));
        Assert.Equal("npc.gaspard", a.NpcInReach?.Id);
        Assert.True(a.Interact());
        Assert.NotNull(a.Dialogue);
    }

    [Fact]
    public void Gaspard_suit_la_troupe_jusque_dans_un_interieur()
    {
        // Relecture indépendante de la PR #381 : dans un lieu où il ne passe jamais (la salle de l'auberge), il est là, et on lui parle.
        AdventureSession a = Village(root =>
        {
            JsonObject data = root["data"]!.AsObject();
            data["zone"] = "zone.auberge";
            data.Remove("resume");
        });
        Assert.True(a.Indoors);
        Idle(a, 400);
        Data.Story.Npc gaspard = a.World.Narrative!.Book.Npc("npc.gaspard");
        Assert.Contains(a.World.CompanionsHere, id => a.World.CompanionOfCombatant(id) == "companion.gaspard");
        Assert.True(a.World.NpcHere(gaspard));
        Assert.Contains(a.Npcs(), n => n.Id == "npc.gaspard");
        Assert.True(Distance(a, a.World.NpcPosition(gaspard)) <= 3);
        Assert.Contains(a.TroopNpcInReach?.Id, new[] { "npc.gaspard" });
        Assert.Equal(DialogueRefusal.None, a.World.Talk("npc.gaspard", out DialogueView? view));
        // Revue Codex de la PR #381 (P1) : la zone gardée à l'ouverture était celle de son poste (dehors) ; chaque choix était refusé « trop loin ».
        Assert.NotEmpty(view!.Options);
        Assert.Equal("zone.auberge", a.World.NpcZone(gaspard));
        Assert.Equal(DialogueRefusal.None, a.World.Choose(view.Options[0].Index, out _, out _));
    }

    [Fact]
    public void Gaspard_suit_la_troupe_mais_pas_encore_entre_n_est_nulle_part()
    {
        AdventureSession a = Village();   // au premier pas, le compagnon n'est pas encore entré dans la session
        Data.Story.Npc gaspard = a.World.Narrative!.Book.Npc("npc.gaspard");
        Assert.True(a.World.NpcWithTroop(gaspard));
        if (!a.World.CompanionsHere.Contains("gaspard"))
        {
            Assert.False(a.World.NpcHere(gaspard));
            Assert.DoesNotContain(a.Npcs(), n => n.Id == "npc.gaspard");
        }
        Assert.False(Assert.Single(a.NpcStage(), n => n.Id == "npc.gaspard").Present);
    }

    // --- 5. Brisecanne au chenil de la ferme -----------------------------------------------------------------------------------------

    /// <summary>La partie sans Brisecanne : ni recruté, ni son fait, son dressage à l'étape <paramref name="step"/> (null : pas commencé).</summary>
    private AdventureSession WithoutBrisecanne(string? step) => Village(root =>
    {
        JsonObject c = Character(root);
        JsonArray recruited = c["companions"]!["recruited"]!.AsArray();
        recruited.Remove(recruited.First(n => (string)n!["id"]! == FarmKennel.Companion));
        JsonArray facts = c["story"]!["facts"]!.AsArray();
        facts.Remove(facts.First(n => (string)n! == FarmKennel.Fact));
        JsonObject quests = c["story"]!["quests"]!.AsObject();
        // En place (les quêtes de la sauvegarde sont rangées dans l'ordre ordinal).
        if (step != null) quests[FarmKennel.Quest] = new JsonObject { ["step"] = step, ["progress"] = 0 };
        else quests.Remove(FarmKennel.Quest);
    });

    [Fact]
    public void Chenil_a_la_ferme_hors_des_obstacles_pres_de_la_maison_paysanne()
    {
        AdventureSession a = WithoutBrisecanne(null);
        Assert.True(a.KennelHere);
        Clear(a, FarmKennel.X, FarmKennel.Z, 1.5, "le chenil");
        Clear(a, FarmKennel.DogX, FarmKennel.DogZ, 0.5, "Brisecanne");
        MapPlace champs = a.Map.Places.Single(p => p.Id == "champs");
        Assert.InRange(FarmKennel.X, champs.MinX, champs.MaxX);
        Assert.InRange(FarmKennel.Z, champs.MinZ, champs.MaxZ);
        // Dans le dégagement de la porte de la maison paysanne (5 m : aucun champ cultivé n'y est posé).
        Data.Zones.Door door = a.World.Definition!.Doors.Single(d => d.Id == "porte_chaumiere");
        double dx = FarmKennel.X - door.Position.X.Raw / 10000.0, dz = FarmKennel.Z - door.Position.Z.Raw / 10000.0;
        Assert.True(dx * dx + dz * dz < 4.5 * 4.5);
    }

    [Fact]
    public void Brisecanne_au_chenil_puis_sur_les_talons_puis_compagnon()
    {
        // Pas encore dressé : couché devant sa niche.
        StageFigure dog = Assert.Single(WithoutBrisecanne(null).StageFigures(), f => f.Id == "figure.brisecanne");
        Assert.Equal((FarmKennel.DogX, FarmKennel.DogZ, false, FigureKind.Dog, "Brisecanne"), (dog.X, dog.Z, dog.Follows, dog.Kind, dog.Name));
        // Pendant le dressage : il suit le personnage.
        foreach (string step in new[] { "piste", "rappel", "retour" })
            Assert.True(Assert.Single(WithoutBrisecanne(step).StageFigures(), f => f.Id == "figure.brisecanne").Follows);
        // Recruté (la partie d'essai) : seul le compagnon se montre ; le chenil reste.
        AdventureSession recruited = Village();
        Assert.DoesNotContain(recruited.StageFigures(), f => f.Id == "figure.brisecanne");
        Assert.True(recruited.KennelHere);
    }

    // --- 6. Concours de pêche : le juge derrière sa table, les rivaux aux postes -------------------------------------------------------

    /// <summary>La partie le jour de concours suivant (jour du monde ≡ 6 modulo 7) à <paramref name="minute"/>, ou la veille.</summary>
    private AdventureSession Contest(int minute, bool dayBefore = false) => Village(root =>
    {
        JsonObject data = root["data"]!.AsObject();
        long now = (long)data["worldTick"]!;
        long day = now / WorldEventSchedule.TickAt(new WorldClock(50), 1440) + 7;
        day -= (day % 7 + 7 - 6) % 7;
        if (dayBefore) day--;
        data["worldTick"] = WorldEventSchedule.TickAt(new WorldClock(50), day * 1440 + minute);
    });

    [Fact]
    public void Concours_le_juge_et_les_quatre_rivaux_se_montrent()
    {
        AdventureSession a = Contest(380);   // 6 h 20, le jour du concours (l'heure de l'essai)
        Assert.True(a.World.FishingContestNow!.Open);
        IReadOnlyList<StageFigure> figures = a.StageFigures();
        StageFigure judge = Assert.Single(figures, f => f.Id == "figure.juge_concours");
        GroundVector table = a.World.FishingBook!.Contest!.Judge;
        Assert.Equal((table.X.Raw / 10000.0, table.Z.Raw / 10000.0 + ContestStage.JudgeBehind), (judge.X, judge.Z));
        Assert.True(judge.FaceZ < judge.Z, "le juge regarde le lac (au sud)");
        Assert.Equal(FigureKind.Person, judge.Kind);
        Assert.Equal("Maître Eudes, juge du concours", judge.Name);
        Clear(a, judge.X, judge.Z, 0.4, "le juge");
        // Fulbert et Perrine, la lavandière, à leur poste, sur la rive (hors de l'eau du lac), à moins de 3,5 m du poste.
        // Décision de Damien du 15 décembre 2026 : les quatre rivaux du tirage se montrent ; Aubry et Isaure remplacent Anselme et Jeannot.
        string[] rivals = figures.Where(f => f.Id.StartsWith("figure.rival.", StringComparison.Ordinal)).Select(f => f.Name).ToArray();
        Assert.Equal(new[] { "Fulbert, le pêcheur du lac", "Aubry, le coupeur de joncs", "Perrine, la lavandière", "Isaure, la ravaudeuse de filets" }, rivals);
        Assert.Equal(a.World.FishingBook!.Contest!.Rivals.Select(r => r.Name).OrderBy(n => n, StringComparer.Ordinal),
            ContestStage.ShownRivals.Select(r => r.Name).OrderBy(n => n, StringComparer.Ordinal));
        Assert.All(figures.Where(f => f.Line != null), f => Assert.NotEqual(f.Line, a.Text(f.Line!)));   // chaque réplique a son texte
        foreach ((string _, string spotId, double x, double z) in ContestStage.ShownRivals)
        {
            Clear(a, x, z, 0.4, "un rival");
            GroundVector spot = a.World.FishingBook.Spots.Single(s => s.Id == spotId).Position;
            double dx = x - spot.X.Raw / 10000.0, dz = z - spot.Z.Raw / 10000.0;
            Assert.InRange(Math.Sqrt(dx * dx + dz * dz), 1.5, 3.5);
        }
        // Loin de la table (place du village), le juge ne dit rien.
        Assert.Null(a.JudgeNote());
        // Le héros marche jusqu'à la table : l'invite du juge, et F la dit.
        WalkTo(a, -1, -41.5);
        Assert.Equal("Maître Eudes : « La plus belle prise des postes du lac, de 06 h 00 à 10 h 00. Reviens me la montrer après. »", a.JudgeNote());
        Assert.Equal(a.JudgeNote(), a.FishingHint);
        a.DrainMessages();
        Assert.False(a.Interact());
        Assert.Contains(a.JudgeNote(), a.DrainMessages());
    }

    /// <summary>Le héros marche droit vers (x ; z), en contournant au plus simple (pas de côté), jusqu'à moins d'un mètre.</summary>
    private static void WalkTo(AdventureSession a, double x, double z)
    {
        for (int i = 0; i < 2400; i++)
        {
            if (!a.TryPlayerPosition(out double px, out double pz))
            {
                a.Advance(0.05);   // arrivée ou passage d'un secteur à l'autre : le corps n'est pas encore là
                continue;
            }
            double dx = x - px, dz = z - pz;
            if (dx * dx + dz * dz < 1) break;
            a.Combat.SetMove(dx, dz);
            a.Advance(0.05);
        }
        a.Combat.SetMove(0, 0);
        Idle(a, 4);
        for (int i = 0; i < 100 && !a.TryPlayerPosition(out _, out _); i++) a.Advance(0.05);
        Assert.True(a.TryPlayerPosition(out double ex, out double ez));
        Assert.True((x - ex) * (x - ex) + (z - ez) * (z - ez) < 2.5, $"arrivé en ({ex:0.0} ; {ez:0.0})");
    }

    [Fact]
    public void Concours_apres_l_heure_le_juge_reste_les_rivaux_partent_et_la_veille_personne()
    {
        IReadOnlyList<StageFigure> after = Contest(700).StageFigures();   // 11 h 40 : le concours est fini, le prix se demande au juge
        Assert.Contains(after, f => f.Id == "figure.juge_concours");
        Assert.DoesNotContain(after, f => f.Id.StartsWith("figure.rival.", StringComparison.Ordinal));
        Assert.DoesNotContain(Contest(380, dayBefore: true).StageFigures(), f => f.Id == "figure.juge_concours");
    }
}
