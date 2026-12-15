using System.Text.Json.Nodes;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.Simulation.Engine;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23.12 (essai en jeu du 15 décembre 2026, 21 h 45 à 22 h 05, build de main 765c817, sauvegarde d'essai « vallons-village » : Bastion
/// niveau 25, Gaspard et Cendre actifs, héros immobile place du village ; le jeu n'était pas au premier plan de 21 h 47 à 21 h 58 environ).
/// Constats : au retour, le cadre de cible « Grand solitaire calme · 2400/2400 », Gaspard au combat, Cendre au point de repli ; une minute
/// plus tard, plus de cadre ni de repli, un « taureau noir » qui broute près du héros sans nom ni barre, ni Tab ni clic ; aucune ligne d'état,
/// aucun repère. Sauvegardes du jeu copiées dans <c>Fixtures/v3.23.12</c> (« solitaire-pendant » vers 21 h 57, « solitaire-apres » à 22 h 05) :
/// l'occurrence y est <b>vaincue</b> (étape 4, issue 1, 0/2 400, participation 2 400 au personnage), le trophée et le mantelet sont au sac,
/// la ligne du registre dit « won ». Rejoué ici sans Unity : c'est Gaspard qui l'a abattu, seul, pendant que le héros ne bougeait pas.
/// </summary>
[Trait("Category", "World")]
public sealed class V32312SolitaireTests : IDisposable
{
    /// <summary>Mardi 15 décembre 2026, 21 h 45 (heure de Paris), début de l'essai.</summary>
    private const long Start = 1797367500;

    /// <summary>Début des signes de l'occurrence vue en jeu (21 h 48 min 49 s), tel que sauvegardé par le jeu.</summary>
    private const long SignsMs = 1797367729000;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v32312_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private AdventureSession Load(string file)
    {
        Directory.CreateDirectory(_folder);
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Fixtures", "v3.23.12", file), Path.Combine(_folder, "partie.json"), true);
        return AdventureSession.Load(DataDirectory, Path.Combine(AppContext.BaseDirectory, "scenarios"), Path.Combine(_folder, "partie.json"));
    }

    private static JsonNode Saved(string file) =>
        JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "v3.23.12", file)))!["data"]!;

    /// <summary>Le jeu donne l'heure réelle à chaque image (<c>SeasonView</c>) : ici à chaque pas de 50 ms, depuis <see cref="Start"/>.</summary>
    private sealed class Clock
    {
        private readonly AdventureSession _a;
        public double Seconds { get; private set; }
        public Clock(AdventureSession a) { _a = a; a.SetCivilTime(Start); }
        public void Step()
        {
            _a.SetCivilTime(Start + (long)Seconds);
            _a.Combat.SetMove(0, 0);   // héros immobile
            _a.Advance(0.05);
            Seconds += 0.05;
        }
        public long Now => Start + (long)Seconds;
    }

    private static int Trophies(AdventureSession a) => a.World.Inventory.Stacks.Where(s => s.Item == "item.trophee_des_trois_bornes").Sum(s => s.Count);

    private static string Hhmmss(long unix) => DateTimeOffset.FromUnixTimeSeconds(unix).ToOffset(TimeSpan.FromHours(1)).ToString("HH:mm:ss");

    // --- 1. Ce qui s'est passé ---------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Rejeu de l'essai : signes à 21 h 48 min 49 s, apparition à 21 h 51 min 49 s aux champs du sud ; il erre et passe à moins de 30 m du héros
    /// immobile vers 21 h 55 min 42 s : sa forme calme entre dans le moteur (« Le Grand Solitaire te fait face », Gaspard combat, Cendre au
    /// repli) ; Gaspard l'abat seul (moitié de ses dégâts) ; à la victoire, la forme enragée reste dans le moteur, <b>morte</b> et présente, à la
    /// place exacte de la sauvegarde du jeu (−27,5 ; −21,1) : c'est le « taureau » sans nom ni barre (un mort n'a ni l'un ni l'autre et ne se
    /// cible pas). Avant la V3.23.12, plus rien ne disait l'issue : ni ligne d'état ni repère.
    /// </summary>
    [Fact]
    public void Gaspard_abat_le_boss_seul_et_la_forme_vaincue_reste_dans_le_moteur()
    {
        AdventureSession a = Load("vallons-village.json");
        var clock = new Clock(a);
        string hero = a.World.CombatantId;
        var said = new List<(string When, string Text)>();
        long heroDealt = 0, companionsDealt = 0;
        var sources = new HashSet<string>();
        string? engagedAt = null, defeatedAt = null, roamingStatus = null;
        bool waitingDuringFight = false, markerWhileRoaming = false;
        while (clock.Now < Start + 14 * 60)   // jusqu'à 21 h 59
        {
            clock.Step();
            foreach (string m in a.DrainMessages()) said.Add((Hhmmss(clock.Now), m));
            CombatEngine engine = a.World.Zone.Engine;
            foreach (DealtDamage d in engine.DealtLastTick)
                if (d.Target.StartsWith("grand_solitaire", StringComparison.Ordinal))
                {
                    if (d.Source == hero) heroDealt += d.Amount;
                    else { companionsDealt += d.Amount; sources.Add(d.Source); }
                }
            WorldBossEvent? e = a.World.WorldBossEvents.Count > 0 ? a.World.WorldBossEvents[0] : null;
            if (e is null) continue;
            if (e.Stage == WorldBossStage.Roaming && !e.Engaged)
            {
                roamingStatus ??= a.WorldBossStatus;
                markerWhileRoaming |= a.MapMarkers().Any(m => m.Kind == MapMarkerKind.WorldBoss && m.Name == "Le Grand Solitaire");
            }
            if (e.Engaged) { engagedAt ??= Hhmmss(clock.Now); waitingDuringFight |= a.CompanionsWaiting().Any(w => w.Name == "Cendre"); }
            if (e.Stage == WorldBossStage.Defeated) { defeatedAt ??= Hhmmss(clock.Now); }
        }
        string all = string.Join(" | ", said.Select(s => s.When + " " + s.Text));
        Assert.Contains(said, s => s.Text == "La terre tremble au sud-ouest : le Grand Solitaire s'éveille. Il sera là dans 3 min." && s.When == "21:48:49");
        Assert.Contains(said, s => s.Text.StartsWith("Le Grand Solitaire est sorti du Seuil.", StringComparison.Ordinal) && s.When == "21:51:49");
        Assert.Equal("21:55:42", engagedAt);
        Assert.Contains(said, s => s.Text == "Le Grand Solitaire te fait face." && s.When == "21:55:42");
        Assert.True(waitingDuringFight, "Cendre au point de repli pendant le combat (constat 1 : bien)");
        Assert.NotNull(defeatedAt);
        Assert.True(string.CompareOrdinal(defeatedAt, "21:57:12") <= 0, defeatedAt + " : vaincu avant la sauvegarde « pendant » du jeu");
        Assert.Contains(said, s => s.Text == "Le Grand Solitaire tombe. Les Vallons respirent.");
        Assert.Contains(said, s => s.Text == "Butin du Grand Solitaire : Trophée des Trois Bornes, Mantelet des Trois Bornes.");
        // Le héros n'a pas porté un coup : tout vient de Gaspard (compté dans la participation du personnage, revue Codex de la PR #370).
        Assert.Equal(0, heroDealt);
        Assert.True(companionsDealt >= 2400, companionsDealt.ToString());   // dégâts du moteur (le dernier coup peut dépasser)
        Assert.Equal(new[] { "gaspard" }, sources);
        WorldBossEvent done = a.World.WorldBossEvents[0]!;
        Assert.Equal((WorldBossOutcome.PlayersWon, 0L), (done.Outcome, done.Health));
        Assert.Equal(2400, done.Contributions.Where(c => c.Key == hero).Sum(c => c.Value));
        Assert.Null(a.World.WorldBossNow("grand_solitaire"));
        // La place de l'occurrence est celle de la sauvegarde écrite par le jeu (le rejeu suit l'essai).
        JsonNode occ = Saved("solitaire-pendant.json")["character"]!["worldBosses"]!["occurrences"]![0]!;
        Assert.Equal(SignsMs, occ["signsStartMs"]!.GetValue<long>());
        Assert.Equal((occ["at"]![0]!.GetValue<long>(), occ["at"]![1]!.GetValue<long>()), (done.Position.X.Raw, done.Position.Z.Raw));
        Assert.Equal((4, 1, 0L), (occ["stage"]!.GetValue<int>(), occ["outcome"]!.GetValue<int>(), occ["health"]!.GetValue<long>()));
        // Le « taureau » : la forme enragée, morte, toujours présente dans le moteur à cette place, sans être une forme engagée.
        CombatantView corpse = a.World.Zone.Engine.View("grand_solitaire_enrage");
        Assert.True(corpse.IsPresent && corpse.IsDead, all);
        Assert.Equal(done.Position, corpse.Position);
        Assert.Null(a.World.WorldBossForm("grand_solitaire"));
        Assert.Equal(WildlifeKind.Aurochs, Wildlife.KindOf(corpse.Id));   // habillée de l'aurochs dans Unity (le modèle « Bull » de Quaternius)
        // À 13 m du héros (place du village).
        GroundVector me = a.World.Zone.Engine.View(hero).Position!.Value;
        double dx = (me.X.Raw - corpse.Position!.Value.X.Raw) / 10000.0, dz = (me.Z.Raw - corpse.Position.Value.Z.Raw) / 10000.0;
        Assert.InRange(Math.Sqrt(dx * dx + dz * dz), 12, 14);
        // Après la victoire, Cendre revient (plus de repli) : constat 2.
        Assert.Empty(a.CompanionsWaiting());
        // V3.23.12 : pendant qu'il erre, un repère sur la mini-carte et la ligne d'état ; après la victoire, la ligne d'état le dit.
        Assert.Equal("Grand Solitaire : assaut dans 60 min", roamingStatus);
        Assert.True(markerWhileRoaming, "repère du Grand Solitaire pendant qu'il erre");
        Assert.DoesNotContain(a.MapMarkers(), m => m.Kind == MapMarkerKind.WorldBoss);
        Assert.Matches("^Le Grand Solitaire est vaincu (depuis [12] min )?: les Vallons respirent$", a.WorldBossStatus);
    }

    // --- 2. La partie reprise après la victoire ----------------------------------------------------------------------------------------

    /// <summary>
    /// La sauvegarde « pendant » (écrite par le jeu vers 21 h 57) : reprise à 21 h 58, l'occurrence vaincue ne revient pas ; la ligne d'état dit
    /// la victoire pendant 10 min de temps serveur (avant : rien), puis se tait ; aucun repère ; le butin n'est pas redonné.
    /// </summary>
    [Fact]
    public void Reprise_apres_la_victoire_la_ligne_d_etat_dit_l_issue_dix_minutes()
    {
        AdventureSession a = Load("solitaire-pendant.json");
        int trophies = Trophies(a);
        Assert.Equal(1, trophies);
        long defeatMs = Saved("solitaire-pendant.json")["character"]!["worldBosses"]!["occurrences"]![0]!["nowMs"]!.GetValue<long>();
        a.SetCivilTime(defeatMs / 1000 + 30);
        a.Advance(0.05);
        a.DrainMessages();
        Assert.Null(a.World.WorldBossNow("grand_solitaire"));
        Assert.Equal("Le Grand Solitaire est vaincu : les Vallons respirent", a.WorldBossStatus);
        Assert.DoesNotContain(a.MapMarkers(), m => m.Kind == MapMarkerKind.WorldBoss);
        a.SetCivilTime(defeatMs / 1000 + 7 * 60 + 5);
        a.Advance(0.05);
        Assert.Equal("Le Grand Solitaire est vaincu depuis 7 min : les Vallons respirent", a.WorldBossStatus);
        a.SetCivilTime(defeatMs / 1000 + 10 * 60 + 1);
        a.Advance(0.05);
        Assert.Null(a.WorldBossStatus);
        Assert.Empty(a.WorldBossesShown());
        Assert.DoesNotContain(a.DrainMessages(), m => m.StartsWith("Butin du Grand Solitaire", StringComparison.Ordinal));
        Assert.Equal(trophies, Trophies(a));
    }

    /// <summary>Avant toute occurrence (21 h 45), ni ligne d'état ni repère.</summary>
    [Fact]
    public void Sans_boss_du_monde_ou_avant_lui_rien_n_est_dit()
    {
        AdventureSession a = Load("vallons-village.json");
        a.SetCivilTime(Start);
        a.Advance(0.05);
        Assert.Null(a.WorldBossStatus);
        Assert.DoesNotContain(a.MapMarkers(), m => m.Kind == MapMarkerKind.WorldBoss);
        Assert.Equal(600_000, AdventureSession.VictoryStatusMs);
    }

    // --- 3. Le corps dans Unity -----------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Le modèle de l'aurochs (« Bull » de Quaternius : clips « AnimalArmature|… ») : vivant, sa marche (sinon son attente, jamais « manger ») ;
    /// mort, sa mort, jouée une fois et tenue (avant : la marche ou l'attente en boucle, debout, assombrie : le « taureau noir qui broute »).
    /// </summary>
    [Fact]
    public void Clips_de_l_aurochs_vivant_et_mort()
    {
        string[] bull = { "AnimalArmature|Attack_Headbutt", "AnimalArmature|Death", "AnimalArmature|Eating", "AnimalArmature|Gallop",
            "AnimalArmature|Idle", "AnimalArmature|Idle_2", "AnimalArmature|Walk" };
        Assert.Equal("AnimalArmature|Walk", Wildlife.AurochsClip(bull, false));
        Assert.Equal("AnimalArmature|Death", Wildlife.AurochsClip(bull, true));
        Assert.Equal("Idle", Wildlife.AurochsClip(new[] { "Eating", "Idle", "Idle_2" }, false));
        Assert.Equal("Bull|Die", Wildlife.AurochsClip(new[] { "Bull|Walk", "Bull|Die" }, true));
        Assert.Null(Wildlife.AurochsClip(new[] { "Eating", "Gallop" }, false));   // ni marche ni attente : pas de clip imposé
        Assert.Null(Wildlife.AurochsClip(new[] { "Walk", "Idle" }, true));         // sans clip de mort : couché sur le flanc par l'appelant
        Assert.Throws<ArgumentNullException>(() => Wildlife.AurochsClip(null!, true));
    }

    /// <summary>Le branchement dans Unity (rien n'est vu depuis le nuage : seulement compilé contre <c>EdS.Unity.CompileCheck</c>).</summary>
    [Fact]
    public void Unity_fait_tomber_la_forme_vaincue_et_montre_le_repere()
    {
        string Unity(string f) => File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", f));
        string arena = Unity("ArenaView.cs");
        Assert.Contains("else _aurochs[id] = model;", arena);
        Assert.Contains("other.View.IsDead && _aurochs.TryGetValue(other.Id, out GameObject fallen) && _aurochsFallen.Add(other.Id)) AurochsModel.Fall(fallen);", arena);
        string boss = Unity("WorldBossView.cs");
        Assert.Contains("Wildlife.AurochsClip(names, false)", boss);
        Assert.Contains("Wildlife.AurochsClip(names, true)", boss);
        Assert.Contains("case MapMarkerKind.WorldBoss: Marker(\"repere_ennemi\"", Unity("HudView.cs"));
        Assert.Contains("case MapMarkerKind.WorldBoss:", Unity("AdventureBook.cs"));
    }
}
