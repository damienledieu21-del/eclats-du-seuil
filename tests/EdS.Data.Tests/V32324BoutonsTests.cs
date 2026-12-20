using System.Text;
using System.Text.RegularExpressions;
using EdS.Data.Saves;
using EdS.Runtime;
using EdS.Tools.Saves;
using EdS.World;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23.24 (essai en jeu du 19 décembre 2026, 14 h 30, build de <c>main</c> 0585282, sauvegarde d'essai <c>arene</c>) : trois clics sur
/// « Entrer dans la Fosse » (« Premier sang », ouverte, en haut de la colonne de droite du livre) sans effet, sans message et sans ligne au
/// journal ; même chose la nuit d'avant sur « Engager » (Guilde, mercenaires, même place). Les boutons de la colonne de gauche et celui du
/// bas à droite répondaient. 1. Le cœur accepte bien l'épreuve dans l'état montré par le panneau (bouton doré = <see cref="ArenaEntry.CanStart"/>).
/// 2. Un refus garde son motif pour le livre (<see cref="AdventureSession.ArenaNote"/>), au lieu de seulement passer sous le livre ouvert.
/// 3. Rien de l'interface en jeu ne peut prendre un clic destiné au livre ouvert (ordre des toiles, HUD sans rayons, textes et images sans
/// rayons). 4. Un clic qui n'arrive pas au jeu (fenêtre d'un autre programme posée dessus : cause des clics morts du 14 décembre) se lit dans
/// <c>Player.log</c> et dans le livre (<see cref="ClickDiagnosis"/>).
/// </summary>
[Trait("Category", "World")]
public class V32324BoutonsTests
{
    private static readonly string Data = Path.Combine(AppContext.BaseDirectory, "data", "v0");
    private static readonly string Scenarios = Path.Combine(AppContext.BaseDirectory, "scenarios");
    private static readonly Lazy<EssaiSaveResult> Arene = new(() => EssaiSave.Build(Data, Scenarios, "arene"));

    /// <summary>Le 19 décembre 2026 à 14 h 30 à Paris (13 h 30 UTC), heure de l'essai.</summary>
    private static readonly long EssaiUtc = new DateTimeOffset(2026, 12, 19, 13, 30, 0, TimeSpan.Zero).ToUnixTimeSeconds();

    private static string Unity(params string[] parts) =>
        File.ReadAllText(Path.Combine(new[] { Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game" }.Concat(parts).ToArray()));

    private static AdventureSession Open()
    {
        string folder = Path.Combine(Path.GetTempPath(), "eds_v32324_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "essai.json");
        File.WriteAllText(path, Arene.Value.Text, new UTF8Encoding(false));
        AdventureSession a = AdventureSession.LoadAt(Data, Scenarios, path, EssaiUtc);
        a.Advance(0.1);   // le personnage entre dans la session
        return a;
    }

    // --- 1. La règle du cœur : « Premier sang » démarre ------------------------------------------------------------------------------

    [Fact]
    public void F_devant_Edwige_puis_Entrer_dans_la_Fosse_commence_Premier_sang()
    {
        AdventureSession a = Open();
        WorldSession w = a.World;
        Assert.True(w.InArena);
        // Comme à l'essai : F devant Edwige, sans bouger (le lieu d'essai pose le héros face à elle).
        Assert.True(a.Interact());
        Assert.True(a.ArenaOpen);
        ArenaEntry premier = a.ArenaEntries().First();
        Assert.Equal("premier_sang", premier.Id);
        Assert.Equal(ArenaEntryState.Open, premier.State);
        Assert.Equal("Vagues (3) · niveau 23", premier.Kind);
        Assert.False(premier.Owed);
        Assert.True(premier.CanStart, premier.Why);   // bouton doré, non grisé
        Assert.Equal("", premier.Why);
        long fee = w.ArenaBook!.Challenge("premier_sang")!.Fee;
        Assert.Equal(100, fee);   // 1 argent
        long before = w.Money;
        Assert.Equal(40_000, before);   // la bourse de l'essai

        Assert.True(a.StartArena(premier.Id));   // ce que fait le bouton (AdventureBook.ArenaRow)
        Assert.Null(a.ArenaNote);
        Assert.False(a.ArenaOpen);   // le livre se ferme
        Assert.Equal("premier_sang", w.ArenaNow!.Challenge);
        Assert.Equal(before - fee, w.Money);
        a.Advance(0.05);   // l'annonce du départ suit au pas suivant
        Assert.Contains(a.DrainMessages(), m => m.Contains("Premier sang", StringComparison.Ordinal));
    }

    // --- 2. Un refus garde son motif pour le livre -------------------------------------------------------------------------------------

    [Fact]
    public void Un_refus_de_la_Fosse_garde_son_motif_pour_le_livre_et_ne_change_rien()
    {
        AdventureSession a = Open();
        WorldSession w = a.World;
        Assert.True(a.Interact());
        Assert.True(a.StartArena("premier_sang"));
        Assert.True(a.OpenArena());   // le panneau rouvert pendant la manche
        long money = w.Money;

        Assert.False(a.StartArena("premier_sang"));   // déjà une manche en cours
        Assert.Equal(a.Text("text.ui.v322.arena.refusal.running"), a.ArenaNote);
        Assert.False(a.ArenaNote!.StartsWith("text.", StringComparison.Ordinal));   // un vrai texte, pas une clé
        Assert.True(a.ArenaOpen);   // le livre reste ouvert : le motif doit s'y lire
        Assert.Equal(money, w.Money);
        Assert.All(a.ArenaEntries(), e => Assert.False(string.IsNullOrEmpty(e.Why)));   // chaque bouton grisé a son motif

        Assert.False(a.ClaimArena("premier_sang"));   // rien de dû
        Assert.Equal(a.Text("text.ui.v322.arena.refusal.nothingowed"), a.ArenaNote);
        Assert.True(a.AbandonArena());
        Assert.Null(a.ArenaNote);
        Assert.False(a.AbandonArena());
        Assert.Equal(a.Text("text.ui.v322.arena.refusal.notrunning"), a.ArenaNote);
    }

    [Fact]
    public void Chaque_motif_de_refus_de_la_Fosse_a_son_texte()
    {
        AdventureSession a = Open();
        foreach (ArenaRefusal r in Enum.GetValues<ArenaRefusal>().Where(r => r != ArenaRefusal.None))
        {
            string key = "text.ui.v322.arena.refusal." + r.ToString().ToLowerInvariant();
            Assert.NotEqual(key, a.Text(key));
        }
    }

    // --- 3. Rien de l'interface en jeu ne prend un clic destiné au livre ----------------------------------------------------------------

    [Fact]
    public void Le_livre_est_la_toile_du_dessus_et_toute_toile_plus_haute_nait_cachee()
    {
        string root = Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS");
        var canvases = new List<(string File, string Name, int Order)>();
        foreach (string file in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            string text = File.ReadAllText(file);
            foreach (Match m in Regex.Matches(text, @"UiKit\.CreateCanvas\(""([^""]+)"",\s*(\d+)\)"))
                canvases.Add((file, m.Groups[1].Value, int.Parse(m.Groups[2].Value)));
        }
        int book = canvases.Single(c => c.Name == "Écrans de l'aventure").Order;
        int hud = canvases.Single(c => c.Name == "Interface (V2.1)").Order;
        Assert.True(hud < book, "le HUD doit rester sous le livre");
        Assert.Equal(4, canvases.Count);   // une nouvelle toile : la classer ici ; V3.24.3 : « Mode photo » (30), au-dessus du livre, née cachée, montrée seulement le livre fermé
        foreach ((string file, string name, int order) in canvases.Where(c => c.Order > book))
            Assert.Contains("UiKit.Show(_canvas, false);", File.ReadAllText(file));   // l'arbre des Éclats : caché tant qu'il n'est pas ouvert
        Assert.DoesNotContain("overrideSorting", string.Concat(Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories).Select(File.ReadAllText)));
    }

    [Fact]
    public void Livre_ouvert_le_HUD_ne_recoit_aucun_clic()
    {
        string hud = Unity("HudView.cs");
        Assert.Matches(@"public void Clickable\(bool clickable\)[\s\S]{0,200}GetComponent<GraphicRaycaster>\(\)[\s\S]{0,200}_raycaster\.enabled = clickable", hud);
        string game = Unity("EdsGame.cs");
        int clickable = game.IndexOf("_hud.Clickable(!bookOver);", StringComparison.Ordinal);   // en pause aussi
        Assert.True(clickable > 0);
        Assert.Contains("bool bookOver = _adventure != null && _screens.Open != AdventureScreens.Panel.None || TalentsOpen;", game);
        Assert.True(clickable < game.IndexOf("UpdateBook(Time.unscaledDeltaTime, screens);", StringComparison.Ordinal));
    }

    [Fact]
    public void Textes_et_images_ne_prennent_aucun_clic_sauf_les_cibles_voulues()
    {
        string text = Unity("UiText.cs");
        Assert.Contains("tmp.raycastTarget = false;", text);
        Assert.Contains("legacy.raycastTarget = false;", text);
        string kit = Unity("UiKit.cs");
        Assert.Equal(2, Regex.Matches(kit, @"\bimage\.raycastTarget = false;").Count);   // UiKit.Image et UiKit.Raw
        // Les seules cibles posées à la main : la table du livre (sous tout), la table de l'arbre des Éclats, le fond d'un éclat du HUD.
        string root = Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS");
        var explicitTargets = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(f => Path.GetFileName(f) != "UiKit.cs")
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), @"(\w+)\.raycastTarget = true").Select(m => Path.GetFileName(f) + ":" + m.Groups[1].Value))
            .OrderBy(s => s, StringComparer.Ordinal).ToArray();
        Assert.Equal(new[] { "AdventureBook.cs:table", "HudView.cs:leather", "TalentTreeView.cs:_table" }, explicitTargets);
        string book = Unity("AdventureBook.cs");
        // La table du livre naît la première, sous tout le reste du livre.
        Assert.True(book.IndexOf("RawImage table = UiKit.Raw(_book, \"Table\"", StringComparison.Ordinal)
            < book.IndexOf("_panel = UiKit.Node(_book, \"Panneau\");", StringComparison.Ordinal));
    }

    [Fact]
    public void Les_boutons_des_cartes_sont_branches_et_disent_leur_resultat()
    {
        string guild = Unity("AdventureBook.Guild.cs");
        // Le bouton est créé en dernier dans sa carte (au-dessus de ses textes, de sa note et de sa barre), avec l'action de la carte.
        Match row = Regex.Match(guild, @"private ContractRow MakeContractRow\([^)]*System\.Action click\)[\s\S]*?return row;");
        Assert.True(row.Success);
        string body = row.Value;
        int button = body.IndexOf("row.Button = UiKit.Button(row.Row, \"Action\", \"bouton\", \"\", UiFace.Bold, 14f, new Color(0.1f, 0.05f, 0.02f), click);", StringComparison.Ordinal);
        Assert.True(button > 0);
        foreach (string part in new[] { "row.Note = ", "row.Track = ", "row.Bar = ", "row.Reward = ", "row.Objective = ", "row.Name = ", "row.Kind = " })
            Assert.True(body.IndexOf(part, StringComparison.Ordinal) < button, part);

        string arena = Unity("AdventureBook.Arena.cs");
        Assert.Contains("MakeContractRow(page, 740f, 192f + i * 100f, 700f, ArenaCardHeight, () => ArenaRow(index));", arena);
        Assert.Contains("bool done = e.Owed ? _session.ClaimArena(e.Id) : _session.StartArena(e.Id);", arena);
        Assert.Contains("_arenaNote = done ? null : _session.ArenaNote", arena);
        Assert.Contains("_arenaRun.Value = noted ? _arenaNote : run ?? \"\";", arena);
        Assert.Contains("Time.unscaledTime - _arenaNoteAt < ArenaNoteSeconds;", arena);
        Assert.Contains("if (!book || screens.Open != AdventureScreens.Panel.Arena) ForgetArenaNote();", Unity("AdventureBook.cs"));   // ne survit pas au panneau
        Assert.Contains("Debug.Log(\"Fosse : « \"", arena);
        Assert.Contains("Debug.Log(\"Guilde : « \"", Unity("AdventureBook.Mercenaries.cs"));
        Assert.Contains("Debug.Log(\"Troupe : « \"", Unity("AdventureBook.Troop.cs"));
    }

    // --- 4. Un clic qui n'arrive pas au jeu se dit ---------------------------------------------------------------------------------------

    [Fact]
    public void Un_clic_parti_vers_une_autre_fenetre_posee_sur_le_jeu_est_reconnu()
    {
        // Fenêtre du jeu : 0..1920 × 0..1040 ; programme du jeu 100, au premier plan.
        Assert.True(ClickDiagnosis.LostToOtherWindow(true, 100, 200, 0, 0, 1920, 1040, 1600, 280));   // en haut à droite, sur une autre fenêtre
        Assert.False(ClickDiagnosis.LostToOtherWindow(false, 100, 200, 0, 0, 1920, 1040, 1600, 280));   // le jeu pas au premier plan : clic voulu ailleurs
        Assert.False(ClickDiagnosis.LostToOtherWindow(true, 100, 100, 0, 0, 1920, 1040, 1600, 280));   // la fenêtre du jeu elle-même
        Assert.False(ClickDiagnosis.LostToOtherWindow(true, 100, 200, 0, 0, 1920, 1040, 1920, 280));   // hors de la fenêtre du jeu (bord exclu)
        Assert.False(ClickDiagnosis.LostToOtherWindow(true, 100, 200, 0, 0, 1920, 1040, 500, 1050));   // barre des tâches
        Assert.False(ClickDiagnosis.LostToOtherWindow(true, 100, 0, 0, 0, 1920, 1040, 1600, 280));   // programme inconnu
        Assert.False(ClickDiagnosis.LostToOtherWindow(true, 100, 200, 0, 0, 0, 0, 0, 0));   // fenêtre du jeu sans taille
        Assert.True(ClickDiagnosis.LostToOtherWindow(true, 100, 200, -1920, 0, 0, 1080, -10, 10));   // jeu sur l'écran de gauche
    }

    [Fact]
    public void La_ligne_du_journal_et_la_phrase_du_livre_nomment_le_programme_jamais_le_titre()
    {
        string line = ClickDiagnosis.LogLine(1600, 280, "TkTopLevel", "python.exe", 4242);
        Assert.Equal("Clic hors du jeu à 1600, 280 (pixels de l'écran) : une fenêtre du programme « python.exe » (n° 4242, classe « TkTopLevel ») "
            + "est posée sur celle du jeu et prend ce clic ; le jeu ne le reçoit pas.", line);
        Assert.Contains("programme « sans nom » (n° 7, classe « sans nom »)", ClickDiagnosis.LogLine(1, 2, null, "", 7));
        Assert.Equal("Clic pris par une autre fenêtre, posée sur le jeu : « python.exe »", ClickDiagnosis.BookNote("python.exe"));
        Assert.EndsWith("« programme inconnu »", ClickDiagnosis.BookNote("  "));
        Assert.EndsWith("« " + new string('a', ClickDiagnosis.BookNameLength - 1) + "… »", ClickDiagnosis.BookNote(new string('a', 100)));
        // Vie privée (relecture indépendante de la PR #396) : aucun moyen de passer le titre d'une fenêtre d'un autre programme.
        foreach (System.Reflection.MethodInfo m in typeof(ClickDiagnosis).GetMethods())
            Assert.DoesNotContain(m.GetParameters(), p => p.Name == "title");
        string clicks = Unity("WindowsClicks.cs");
        Assert.DoesNotContain("GetWindowText", clicks);
        Assert.Contains("FindWindowExW(System.IntPtr.Zero, window, UnityWindowClass, null)", clicks);   // la vraie fenêtre du jeu
        Assert.Contains("private const string UnityWindowClass = \"UnityWndClass\";", clicks);
        Assert.Contains("bool front = GetForegroundWindow() == _ourWindow", clicks);
    }

    [Fact]
    public void Le_jeu_regarde_chaque_appui_d_un_ecran_ouvert_et_le_livre_le_dit()
    {
        string game = Unity("EdsGame.cs");
        int trace = game.IndexOf("ClickWatch.TraceClicks(_screens.Open != AdventureScreens.Panel.None);", StringComparison.Ordinal);
        int poll = game.IndexOf("else if (WindowsClicks.Poll() is string lost)", StringComparison.Ordinal);
        Assert.True(trace > 0 && poll > trace);
        Assert.Matches(@"WindowsClicks\.Poll\(\) is string lost\)\s*\{\s*Debug\.Log\(lost\);\s*_book\?\.ClickLost\(WindowsClicks\.BookNote\);", game);
        Assert.Contains("if (_screens.Open == AdventureScreens.Panel.None) WindowsClicks.Reset();", game);   // rien de tenu ne passe au livre suivant
        string clicks = Unity("WindowsClicks.cs");
        Assert.Contains("#if UNITY_STANDALONE_WIN && !UNITY_EDITOR", clicks);   // jeu construit seulement : dans l'éditeur, rien
        Assert.Contains("public static void Reset() { }", clicks);
        Assert.Contains("ClickDiagnosis.LostToOtherWindow(", clicks);
        Assert.Contains("public static string Poll() => null;", clicks);   // hors de Windows : rien
        string book = Unity("AdventureBook.cs");
        Assert.Contains("if (lost) _subtitle.Value = _lostNote;", book);
    }
}
