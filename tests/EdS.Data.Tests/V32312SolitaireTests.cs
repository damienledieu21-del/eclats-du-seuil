using System.Text.Json.Nodes;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Validation;
using EdS.Data.WorldBosses;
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
        public void Step(Action? act = null)
        {
            _a.SetCivilTime(Start + (long)Seconds);
            if (act is null) _a.Combat.SetMove(0, 0);   // héros immobile
            else act();
            _a.Advance(0.05);
            Seconds += 0.05;
        }
        public long Now => Start + (long)Seconds;
    }

    private static int Trophies(AdventureSession a) => a.World.Inventory.Stacks.Where(s => s.Item == "item.trophee_des_trois_bornes").Sum(s => s.Count);

    private static string Hhmmss(long unix) => DateTimeOffset.FromUnixTimeSeconds(unix).ToOffset(TimeSpan.FromHours(1)).ToString("HH:mm:ss");

    // --- 1. Ce qui s'est passé, et la décision de Damien ------------------------------------------------------------------------------

    private enum Hero { Idle, OneHit, Fights }

    /// <summary>Ce qu'un rejeu a vu.</summary>
    private sealed class Seen
    {
        public readonly List<(string When, string Text)> Said = new List<(string, string)>();
        public long HeroDealt, CompanionsDealt, CompanionsBeforeHero, WeakBonus;
        public readonly HashSet<string> Sources = new HashSet<string>(StringComparer.Ordinal);
        public string? EngagedAt, DefeatedAt, RoamingStatus;
        public int MostWaiting;
        public bool MarkerWhileRoaming;
        public string All => string.Join(" | ", Said.Select(s => s.When + " " + s.Text));
    }

    /// <summary>
    /// Rejoue l'essai jusqu'à <paramref name="until"/> (heure Unix) : héros immobile (<see cref="Hero.Idle"/>), qui frappe une fois la forme
    /// puis ne bouge plus (<see cref="Hero.OneHit"/>), ou qui la combat (<see cref="Hero.Fights"/>, coups de base au contact).
    /// </summary>
    private static Seen Replay(AdventureSession a, Hero mode, long until)
    {
        var clock = new Clock(a);
        string hero = a.World.CombatantId;
        var seen = new Seen();
        while (clock.Now < until)
        {
            WorldBossEvent? now = a.World.WorldBossEvents.Count > 0 ? a.World.WorldBossEvents[0] : null;
            bool attack = mode == Hero.Fights || (mode == Hero.OneHit && (now is null || now.OwnDamage(hero) == 0));
            string? form = a.World.WorldBosses is null ? null : a.World.WorldBossForm("grand_solitaire");
            if (attack && form != null && a.World.Zone.Engine.View(form) is { IsPresent: true, IsDead: false, Position: GroundVector fp }
                && a.World.Zone.Engine.View(hero).Position is GroundVector hp)
            {
                double dx = (fp.X.Raw - hp.X.Raw) / 10000.0, dz = (fp.Z.Raw - hp.Z.Raw) / 10000.0;
                try { a.Combat.SelectTarget(form); } catch (ArgumentException) { }
                clock.Step(() =>
                {
                    if (Math.Sqrt(dx * dx + dz * dz) > 4.2) a.Combat.SetMove(dx, dz);
                    else { a.Combat.SetMove(0, 0); if (!a.Combat.UseSlot(0)) a.Combat.UseSlot(1); }
                });
            }
            else clock.Step();
            foreach (string m in a.DrainMessages()) seen.Said.Add((Hhmmss(clock.Now), m));
            if (a.World.WorldBosses != null)
                foreach (WorldBossNotice n in a.World.WorldBossNotices)
                    if (n.Kind == WorldBossNoticeKind.WeakPointHit) seen.WeakBonus += long.Parse(n.Items[1], System.Globalization.CultureInfo.InvariantCulture);
            CombatEngine engine = a.World.Zone.Engine;
            foreach (DealtDamage d in engine.DealtLastTick)
                if (d.Target.StartsWith("grand_solitaire", StringComparison.Ordinal))
                {
                    if (d.Source == hero) seen.HeroDealt += d.Amount;
                    else
                    {
                        seen.CompanionsDealt += d.Amount;
                        if (seen.HeroDealt == 0) seen.CompanionsBeforeHero += d.Amount;
                        seen.Sources.Add(d.Source);
                    }
                }
            WorldBossEvent? e = a.World.WorldBossEvents.Count > 0 ? a.World.WorldBossEvents[0] : null;
            if (e is null) continue;
            if (e.Stage == WorldBossStage.Roaming && !e.Engaged)
            {
                seen.RoamingStatus ??= a.WorldBossStatus;
                seen.MarkerWhileRoaming |= a.MapMarkers().Any(m => m.Kind == MapMarkerKind.WorldBoss && m.Name == "Le Grand Solitaire");
            }
            if (e.Engaged)
            {
                seen.EngagedAt ??= Hhmmss(clock.Now);
                seen.MostWaiting = Math.Max(seen.MostWaiting, a.CompanionsWaiting().Count);
            }
            if (e.Stage == WorldBossStage.Defeated) seen.DefeatedAt ??= Hhmmss(clock.Now);
        }
        return seen;
    }

    /// <summary>
    /// Rejeu de l'essai, héros immobile : signes à 21 h 48 min 49 s, apparition à 21 h 51 min 49 s aux champs du sud ; il passe à moins de
    /// 30 m du héros à 21 h 55 min 42 s : sa forme calme entre dans le moteur (« Le Grand Solitaire te fait face »). Avant la V3.23.12, Gaspard
    /// l'abattait seul (moitié de ses dégâts) avant 21 h 57 min 12 s, à la place exacte de la sauvegarde du jeu, et le personnage recevait
    /// tout. Décision de Damien du 15 décembre 2026 (« le héros doit s'impliquer ») : tant que le héros ne l'a pas frappé lui-même, ses deux
    /// compagnons attendent au point de repli ; aucun coup de compagnon, aucune victoire, aucun butin. Un point faible n'est dit qu'une fois.
    /// </summary>
    [Fact]
    public void Heros_immobile_ses_compagnons_n_attaquent_pas_et_rien_n_est_gagne()
    {
        AdventureSession a = Load("vallons-village.json");
        string hero = a.World.CombatantId;
        Seen seen = Replay(a, Hero.Idle, Start + 15 * 60);   // jusqu'à 22 h 00
        Assert.Contains(seen.Said, s => s.Text == "La terre tremble au sud-ouest : le Grand Solitaire s'éveille. Il sera là dans 3 min." && s.When == "21:48:49");
        Assert.Contains(seen.Said, s => s.Text.StartsWith("Le Grand Solitaire est sorti du Seuil.", StringComparison.Ordinal) && s.When == "21:51:49");
        Assert.Equal("21:55:42", seen.EngagedAt);
        Assert.Contains(seen.Said, s => s.Text == "Le Grand Solitaire te fait face." && s.When == "21:55:42");
        Assert.Equal(2, seen.MostWaiting);   // Gaspard et Cendre au point de repli
        Assert.Equal((0L, 0L), (seen.HeroDealt, seen.CompanionsDealt));
        Assert.Null(seen.DefeatedAt);
        Assert.DoesNotContain(seen.Said, s => s.Text.StartsWith("Butin du Grand Solitaire", StringComparison.Ordinal) || s.Text.StartsWith("Le Grand Solitaire tombe", StringComparison.Ordinal));
        Assert.Equal(0, Trophies(a));
        WorldBossEvent e = a.World.WorldBossEvents[0]!;
        Assert.Equal(WorldBossOutcome.None, e.Outcome);
        Assert.Equal(0, e.OwnDamage(hero));
        Assert.DoesNotContain(a.World.Save().Character!.Events, x => x.Id.EndsWith("worldboss.grand_solitaire", StringComparison.Ordinal) && x.Won > 0);
        // Pendant qu'il erre : la ligne d'état et le repère sur les cartes (V3.23.12).
        Assert.Equal("Grand Solitaire : assaut dans 60 min", seen.RoamingStatus);
        Assert.True(seen.MarkerWhileRoaming, "repère du Grand Solitaire pendant qu'il erre");
        // Point faible : dit une fois par point (avant : toutes les 6 s, personne ne frappant).
        var weak = seen.Said.Where(s => s.Text.StartsWith("Point faible", StringComparison.Ordinal)).Select(s => s.Text).ToList();
        Assert.Equal(weak.Distinct().Count(), weak.Count);
        // Relecture indépendante de la PR #384 : les points faibles déjà dits sont bornés à la venue en cours (au plus un par point).
        Assert.InRange(a.World.WeakSaidCountForTest, 0, a.World.WorldBosses!.Bosses[0].WeakPoints.Count);
        // L'essai d'avant la décision (sauvegarde du jeu) : vaincu par Gaspard seul, à la place où la forme est entrée puis s'est battue.
        JsonNode occ = Saved("solitaire-pendant.json")["character"]!["worldBosses"]!["occurrences"]![0]!;
        Assert.Equal(SignsMs, occ["signsStartMs"]!.GetValue<long>());
        Assert.Equal((4, 1, 0L, 2400L), (occ["stage"]!.GetValue<int>(), occ["outcome"]!.GetValue<int>(), occ["health"]!.GetValue<long>(),
            occ["contributions"]!["bastion"]!.GetValue<long>()));
    }

    /// <summary>
    /// Le héros le combat : ses compagnons attendent au repli jusqu'à son premier coup, puis Gaspard le rejoint (Cendre reste au repli :
    /// un seul compagnon au combat) ; victoire, au moins 10 % des dégâts du héros lui-même, butin. La forme vaincue reste dans le moteur,
    /// morte et présente (le « taureau » sans nom ni barre de l'essai : un mort ne se cible pas ; dans Unity, elle tombe maintenant).
    /// </summary>
    [Fact]
    public void Heros_qui_combat_gagne_le_butin_et_la_forme_vaincue_reste_dans_le_moteur()
    {
        AdventureSession a = Load("vallons-village.json");
        string hero = a.World.CombatantId;
        Seen seen = Replay(a, Hero.Fights, Start + 20 * 60);
        Assert.Equal("21:55:42", seen.EngagedAt);
        Assert.NotNull(seen.DefeatedAt);
        Assert.Equal(0, seen.CompanionsBeforeHero);
        // Gaspard revient du repli sous une identité nouvelle (« gaspard_v2 » : le moteur ne réutilise jamais une identité).
        Assert.All(seen.Sources, x => Assert.StartsWith("gaspard", x, StringComparison.Ordinal));
        Assert.NotEmpty(seen.Sources);
        WorldBossEvent done = a.World.WorldBossEvents[0]!;
        Assert.Equal((WorldBossOutcome.PlayersWon, 0L), (done.Outcome, done.Health));
        Assert.True(done.OwnDamage(hero) * 100 >= done.DamageTaken * 10, $"{done.OwnDamage(hero)} sur {done.DamageTaken}");
        Assert.True(WorldBossSpoils.Eligible(done, hero));
        Assert.Contains(seen.Said, s => s.Text == "Butin du Grand Solitaire : Trophée des Trois Bornes.");   // V3.23.27 : le mantelet vient de la quête de mémoire
        Assert.Equal(1, Trophies(a));
        Assert.Contains(a.World.Save().Character!.Events, x => x.Id.EndsWith("worldboss.grand_solitaire", StringComparison.Ordinal) && x.Won == 1);
        // Le « taureau » : la forme enragée, morte, toujours présente dans le moteur à sa dernière place.
        CombatantView corpse = a.World.Zone.Engine.View("grand_solitaire_enrage");
        Assert.True(corpse.IsPresent && corpse.IsDead, seen.All);
        Assert.Equal(done.Position, corpse.Position);
        Assert.Null(a.World.WorldBossForm("grand_solitaire"));
        Assert.Equal(WildlifeKind.Aurochs, Wildlife.KindOf(corpse.Id));
        Assert.Empty(a.CompanionsWaiting());   // après la victoire, Cendre revient
        Assert.DoesNotContain(a.MapMarkers(), m => m.Kind == MapMarkerKind.WorldBoss);
        Assert.Matches("^Le Grand Solitaire est vaincu (depuis \\d+ min )?: les Vallons respirent$", a.WorldBossStatus);
    }

    /// <summary>
    /// Le héros frappe une fois, puis ne bouge plus : Gaspard le rejoint et l'abat ; le héros n'a pas fait 10 % des dégâts : vaincu, mais
    /// aucun butin (ni trophée, ni titre, ni haut fait), le message dit pourquoi ; la victoire ne compte pas parmi les siennes (celle d'après
    /// garde le butin d'une première victoire).
    /// </summary>
    [Fact]
    public void Un_seul_coup_du_heros_ne_donne_pas_le_butin()
    {
        AdventureSession a = Load("vallons-village.json");
        string hero = a.World.CombatantId;
        Seen seen = Replay(a, Hero.OneHit, Start + 20 * 60);
        Assert.NotNull(seen.DefeatedAt);
        Assert.True(seen.HeroDealt > 0);
        Assert.Equal(0, seen.CompanionsBeforeHero);
        WorldBossEvent done = a.World.WorldBossEvents[0]!;
        Assert.Equal(WorldBossOutcome.PlayersWon, done.Outcome);
        long own = done.OwnDamage(hero);
        Assert.InRange(own, 1, done.DamageTaken / 10 - 1);
        // Relecture indépendante de la PR #384 : au départ d'une forme (changement de phase), le coup de Gaspard qui fait passer la phase
        // n'est pas compté dans les dégâts du héros lui-même : sa part est exactement son coup (et le bonus d'un point faible, s'il y en a).
        Assert.Equal(seen.HeroDealt + seen.WeakBonus, own);
        Assert.False(WorldBossSpoils.Eligible(done, hero));
        Assert.Contains(seen.Said, s => s.Text == "Le Grand Solitaire tombe. Les Vallons respirent.");
        long percent = own * 100 / done.DamageTaken;
        Assert.Contains(seen.Said, s => s.Text == $"Tu l'as trop peu frappé toi-même ({percent} % de ses blessures, 10 % demandés) : pas de butin cette fois.");
        Assert.DoesNotContain(seen.Said, s => s.Text.StartsWith("Butin du Grand Solitaire", StringComparison.Ordinal) || s.Text.StartsWith("Trophée", StringComparison.Ordinal));
        Assert.Equal(0, Trophies(a));
        var entry = a.World.Save().Character!.Events.Single(x => x.Id.EndsWith("worldboss.grand_solitaire", StringComparison.Ordinal));
        Assert.Equal((0L, done.Window, false), (entry.Won, entry.Last, entry.Owed));   // réglée (ne revient pas), pas comptée parmi ses victoires
        Assert.Null(a.World.WorldBossNow("grand_solitaire"));
    }

    /// <summary>
    /// Relecture indépendante de la PR #384 : au départ d'une forme (changement de phase), la vie perdue pendant le tick du départ était
    /// créditée tout entière comme dégâts du héros lui-même (<c>e.Damage(joueur, montant)</c>), même quand le coup venait de son compagnon.
    /// La part propre se calcule maintenant comme au pas normal (<c>WorldSession.OwnShare</c> : ses seuls coups du tick, bornés par la perte).
    /// </summary>
    [Fact]
    public void Au_depart_d_une_forme_le_coup_d_un_compagnon_n_est_pas_compte_au_heros()
    {
        var companionBlow = new[] { new DealtDamage("gaspard_v2", "grand_solitaire_calme", 86) };
        Assert.Equal(0, WorldSession.OwnShare(companionBlow, "grand_solitaire_calme", "bastion", 86));
        var both = new[]
        {
            new DealtDamage("gaspard_v2", "grand_solitaire_calme", 86), new DealtDamage("bastion", "grand_solitaire_calme", 40),
            new DealtDamage("bastion", "loup3", 500),   // un coup à une autre créature ne compte pas
        };
        Assert.Equal(40, WorldSession.OwnShare(both, "grand_solitaire_calme", "bastion", 126));
        Assert.Equal(30, WorldSession.OwnShare(both, "grand_solitaire_calme", "bastion", 30));   // borné par la vie créditée
        // Le départ d'une forme passe par cette règle, plus par la surcharge à deux arguments (tout compté au héros lui-même).
        string world = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "src", "EdS.World", "WorldSession.WorldBoss.cs"));
        Assert.Contains("e.Damage(CombatantId, f.Health - last, OwnShare(f.Session.Engine.DealtLastTick, f.Id, CombatantId, f.Health - last));", world);
        Assert.DoesNotContain("e.Damage(CombatantId, f.Health - last);", world);
    }

    /// <summary>La règle des 10 % (décision de Damien du 15 décembre 2026), aux bornes ; les dégâts des compagnons n'y comptent pas.</summary>
    [Fact]
    public void Part_du_heros_aux_bornes()
    {
        WorldBossEvent Fight(long own, long companions)
        {
            AdventureSession a = Load("vallons-village.json");
            WorldBossDefinition b = a.World.WorldBosses!.Bosses[0];
            WorldBossOccurrence occ = WorldBossSchedule.InWindow(b, 83211)!.Value;
            Assert.Equal(SignsMs, occ.SignsStartMs);
            var e = new WorldBossEvent(b, WorldBossMemory.None, occ, Array.Empty<GroundVector>(), shared: false);
            e.SetPlayers(1);
            e.Advance(SignsMs + b.SignsMs + 1000, Array.Empty<GroundVector>());
            if (own > 0) Assert.True(e.Damage("bastion", own, own));
            if (companions > 0) Assert.True(e.Damage("bastion", companions, 0));
            return e;
        }
        WorldBossEvent nine = Fight(239, 2161), ten = Fight(240, 2160), none = Fight(0, 2400);
        Assert.Equal((2400L, 239L), (nine.DamageTaken, nine.OwnDamage("bastion")));
        Assert.False(WorldBossSpoils.Eligible(nine, "bastion"));
        Assert.True(WorldBossSpoils.Eligible(ten, "bastion"));
        Assert.False(WorldBossSpoils.Eligible(none, "bastion"));
        Assert.Equal(2400, none.Contributions.Single().Value);   // la participation compte toujours les compagnons
        Assert.Equal(10, WorldBossSpoils.MinOwnSharePercent);
        Assert.Throws<ArgumentOutOfRangeException>(() => ten.Damage("bastion", 1, 2));
    }

    /// <summary>
    /// Sauvegarde v41 : les dégâts du héros lui-même (<c>own</c>) sont gardés et relus tels quels ; refusés avant la version 41 et au-delà de
    /// la participation ; une occurrence de version 40 (sans eux) est lue avec des dégâts du héros nuls (ses compagnons attendront son coup).
    /// </summary>
    [Fact]
    public void Sauvegarde_v41_garde_les_degats_du_heros()
    {
        Assert.Equal((48, 41), (SaveValidator.CurrentSchemaVersion, SaveValidator.WorldBossOwnSince));
        AdventureSession a = Load("vallons-village.json");
        Seen seen = Replay(a, Hero.OneHit, SignsMs / 1000 + 7 * 60);   // en plein combat, après le premier coup
        WorldBossEvent e = a.World.WorldBossEvents[0]!;
        long own = e.OwnDamage(a.World.CombatantId);
        Assert.True(own > 0, seen.All);
        a.Save();
        string path = Path.Combine(_folder, "partie.json");
        JsonNode root = JsonNode.Parse(File.ReadAllText(path))!;
        Assert.Equal(SaveValidator.CurrentSchemaVersion, root["schemaVersion"]!.GetValue<int>());   // V3.24.3 : écrite en version courante (44)
        JsonNode occ = root["data"]!["character"]!["worldBosses"]!["occurrences"]![0]!;
        Assert.Equal(own, occ["own"]!["bastion"]!.GetValue<long>());
        AdventureSession again = AdventureSession.Load(DataDirectory, Path.Combine(AppContext.BaseDirectory, "scenarios"), path);
        again.SetCivilTime(e.NowMs / 1000);
        again.Advance(0.05);
        Assert.Equal(own, again.World.WorldBossEvents[0]!.OwnDamage(again.World.CombatantId));
        Assert.True(again.World.HeroStruckWorldBoss("grand_solitaire"));
        // Au-delà de la participation : refusé au champ.
        occ["own"]!["bastion"] = occ["contributions"]!["bastion"]!.GetValue<long>() + 1;
        var bad = SaveJsonReader.Read(root.ToJsonString());
        Assert.Contains(bad.Report.Errors, x => x.Path.EndsWith(".worldBosses.occurrences[0].own", StringComparison.Ordinal));
        // En version 40 : champ inconnu.
        occ["own"]!["bastion"] = own;
        root["schemaVersion"] = 40;
        var old = SaveJsonReader.Read(root.ToJsonString());
        Assert.Contains(old.Report.Errors, x => x.Path.EndsWith(".worldBosses.occurrences[0].own", StringComparison.Ordinal) && x.Code == ValidationCode.UnknownField);
        // Une occurrence de version 40 (sans « own ») : lue, mise à jour, dégâts du héros nuls.
        (occ as JsonObject)!.Remove("own");
        root["data"]!["character"]!.AsObject().Remove("chronicle");   // V3.24.2 : la chronique n'existe qu'en version 42
        var migrated = SaveJsonReader.Read(root.ToJsonString());
        Assert.True(migrated.Report.IsValid, string.Join(" ; ", migrated.Report.Errors.Select(x => x.Path + " " + x.Message)));
        Assert.Empty(migrated.Save!.Character!.WorldBosses.Occurrences[0].Own);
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
