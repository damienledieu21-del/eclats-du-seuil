namespace EdS.Data.Tests;

/// <summary>
/// V3.10 : chantier des performances (défauts 6 et 7 de l'essai joué du 8 décembre 2026, soir : écran titre lent, premières images dans la
/// zone). Scripts Unity : vérifiés dans leurs sources (le code Unity ne s'exécute pas ici).
/// </summary>
[Trait("Category", "World")]
public sealed class V310PerformancesTests
{
    private static string Game(string file) => File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", file));

    private static string Between(string text, string from, string to)
    {
        int start = text.IndexOf(from, StringComparison.Ordinal);
        Assert.True(start >= 0, from);
        int end = text.IndexOf(to, start + from.Length, StringComparison.Ordinal);
        Assert.True(end > start, to);
        return text[start..end];
    }

    [Fact]
    public void Le_code_du_monde_est_compile_d_avance_sur_un_fil_de_calcul()
    {
        string warmup = Game("CodeWarmup.cs");
        // Seulement les projets portables (aucun appel à Unity : leurs initialisations statiques peuvent tourner hors du fil du jeu).
        Assert.Contains("{ \"EdS.Simulation\", \"EdS.Runtime\", \"EdS.World\", \"EdS.Domain\", \"EdS.Data\", \"EdS.Data.Json\", \"EdS.Net\" }", warmup, StringComparison.Ordinal);
        Assert.DoesNotContain("\"EdS.Game\"", warmup, StringComparison.Ordinal);
        Assert.Contains("Priority = System.Threading.ThreadPriority.BelowNormal", warmup, StringComparison.Ordinal);
        Assert.Contains("IsBackground = true", warmup, StringComparison.Ordinal);
        Assert.Contains("method.MethodHandle.GetFunctionPointer();", warmup, StringComparison.Ordinal);
        // Ni générique ouvert, ni abstraite, ni native, ni fournie par le moteur ; une erreur n'arrête jamais le jeu.
        Assert.Contains("if (type == null || type.ContainsGenericParameters) continue;", warmup, StringComparison.Ordinal);
        Assert.Contains("!method.IsAbstract && !method.ContainsGenericParameters", warmup, StringComparison.Ordinal);
        Assert.Contains("MethodAttributes.PinvokeImpl", warmup, StringComparison.Ordinal);
        Assert.Contains("MethodImplAttributes.InternalCall | MethodImplAttributes.Runtime", warmup, StringComparison.Ordinal);
        Assert.Contains("catch (ReflectionTypeLoadException e)", warmup, StringComparison.Ordinal);
        string game = Game("EdsGame.cs");
        string start = Between(game, "private IEnumerator Start()", "ApplyMobileSettings();");
        Assert.Contains("PerfTrial.Read();", start, StringComparison.Ordinal);
        Assert.Contains("if (PerfTrial.Code) CodeWarmup.Start();", start, StringComparison.Ordinal);
    }

    [Fact]
    public void Les_premieres_images_sont_repetees_sous_l_ecran_titre()
    {
        string game = Game("EdsGame.cs");
        string open = Between(game, "private IEnumerable<bool> OpenAdventure()", "private HeroCreatorView _creator;");
        int gear = open.IndexOf("FrameProbe.Lap(\"démarrage : équipement du héros\");", StringComparison.Ordinal);
        int rehearse = open.IndexOf("if (_title.Pending && PerfTrial.Rehearsal)", StringComparison.Ordinal);
        Assert.True(gear > 0 && rehearse > gear);
        Assert.Contains("RehearseShown(_adventure, pass == 0 ? 0f : RehearsalDelta);", open, StringComparison.Ordinal);
        Assert.Contains("for (int pass = 0; pass < RehearsalPasses; pass++)", open, StringComparison.Ordinal);
        Assert.Contains("_warmRenders = WarmRenders;", open, StringComparison.Ordinal);
        Assert.Contains("for (int i = 0; i < WarmRenders; i++) yield return true;", open, StringComparison.Ordinal);
        // Après une porte ou une reprise : sous l'écran de chargement, rendu compris (une image chacun : yield return false).
        string change = Between(game, "private IEnumerable<bool> ChangeSteps(", "private readonly List<MapWarmup.Prepared> _knownMaps");
        Assert.Contains("RehearseShown(_adventure, pass == 0 ? 0f : RehearsalDelta);", change, StringComparison.Ordinal);
        Assert.Contains("for (int i = 0; i < WarmRenders; i++) yield return false;", change, StringComparison.Ordinal);
        // Le monde est dessiné derrière l'écran opaque pendant ces images seulement.
        Assert.Contains("bool warm = _warmRenders > 0;", game, StringComparison.Ordinal);
        Assert.Contains("if (warm) _warmRenders--;", game, StringComparison.Ordinal);
        Assert.Contains("public const int WarmRenders = 2;", game, StringComparison.Ordinal);
        Assert.Contains("public const int RehearsalPasses = 3;", game, StringComparison.Ordinal);
        Assert.Contains("public const float RehearsalDelta = 1f / 30f;", game, StringComparison.Ordinal);
    }

    [Fact]
    public void La_repetition_ne_fait_ni_avancer_le_monde_ni_jouer_de_son()
    {
        string game = Game("EdsGame.cs");
        string rehearsal = Between(game, "private void RehearseShown(AdventureSession a, float deltaTime)", "private void ShowAdventureSession()");
        // Ce que fait la première image de la zone (après les commandes) : repères, PNJ, foule, saisons, neige, habitants, décor, nuit.
        foreach (string call in new[] { "WarmNavigation(a);", "_markers.Sync(a);", "_markers.Walk(a, deltaTime, _arena);",
            "_arena.SyncCrowd(a.World, _sectorCrowd, _combat, deltaTime);", "_seasonView.Sync(a, deltaTime);", "_snowCover.Sync(deltaTime,",
            "_arena.Residents(", "_scars.Sync(a, eye, deltaTime);", "_caravans.Sync(a, eye);", "_corruption.Sync(a, eye);",
            "_arena.SyncSpace(_combat, eye, deltaTime);", "_arena.Night(eye, a.IsNight, deltaTime);", "_camera.Place();" })
            Assert.Contains(call, rehearsal, StringComparison.Ordinal);
        // Ni monde, ni commandes, ni mise en scène (le réveil), ni cloche des événements, ni voix, pas ou musique, ni corps du héros.
        foreach (string absent in new[] { "Advance(", "Input.", "_stage", "_worldEvents", "_music", "Voices(", "Life(", "_footsteps",
            "_arena.Sync(", "ShowGear(", "DrainMessages", "Time.deltaTime" })
            Assert.DoesNotContain(absent, rehearsal, StringComparison.Ordinal);
        // Relecture indépendante : la vue se pose sans lire touches ni souris ; une erreur n'arrête jamais l'ouverture de l'aventure.
        Assert.Contains("_camera.Follow(_arena.Player.position, _playerYaw, false, 0f, false, false);", rehearsal, StringComparison.Ordinal);
        Assert.Contains("catch (Exception e)", rehearsal, StringComparison.Ordinal);
        Assert.Contains("Debug.LogException(e);", rehearsal, StringComparison.Ordinal);
        string rig = Game("CameraRig.cs");
        Assert.Contains("if (readInput) ReadInput(freeLook, deltaTime);", rig, StringComparison.Ordinal);
        string follow = Between(rig, "public void Follow(", "private void ReadInput(");
        Assert.DoesNotContain("Input.", follow.Replace("ReadInput(", "", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Contains("public void Place() => _placed = false;", Game("CameraRig.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void La_memoire_de_la_partie_quittee_est_rendue_avant_de_la_relire()
    {
        string game = Game("EdsGame.cs");
        string reopen = Between(game, "private IEnumerator ReopenAdventure(bool releaseLeft = false)", "private IEnumerator ReleaseLeftAdventure()");
        int release = reopen.IndexOf("if (releaseLeft && PerfTrial.Release) yield return ReleaseLeftAdventure();", StringComparison.Ordinal);
        int read = reopen.IndexOf("reading = StartPreload();", StringComparison.Ordinal);
        Assert.True(release > 0 && read > release);
        string left = Between(game, "private IEnumerator ReleaseLeftAdventure()", "private void StartAdventure()");
        int frame = left.IndexOf("yield return null;", StringComparison.Ordinal);   // les objets détruits le sont à la fin de l'image
        int unload = left.IndexOf("Resources.UnloadUnusedAssets();", StringComparison.Ordinal);
        Assert.True(frame > 0 && unload > frame);
        Assert.Contains("while (unload != null && !unload.isDone) yield return null;", left, StringComparison.Ordinal);
        Assert.Contains("GC.Collect();", left, StringComparison.Ordinal);
        // Relecture indépendante : seulement après « Quitter l'aventure » (la nouvelle partie garde le héros de l'écran titre en vie).
        Assert.Contains("StartCoroutine(ReopenAdventure(true));", game, StringComparison.Ordinal);
        Assert.Contains("private IEnumerator ReopenAdventure(bool releaseLeft = false)", game, StringComparison.Ordinal);
    }

    [Fact]
    public void L_essai_des_performances_se_demande_par_un_fichier()
    {
        string trial = Game("PerfTrial.cs");
        Assert.Contains("public const string FileName = \"essai-perf.txt\";", trial, StringComparison.Ordinal);
        foreach (string word in new[] { "\"sans-code\"", "\"sans-repetition\"", "\"sans-liberation\"" })
            Assert.Contains(word, trial, StringComparison.Ordinal);
        // Tout est actif sans fichier.
        Assert.Contains("public static bool Code { get; private set; } = true;", trial, StringComparison.Ordinal);
        Assert.Contains("public static bool Rehearsal { get; private set; } = true;", trial, StringComparison.Ordinal);
        Assert.Contains("public static bool Release { get; private set; } = true;", trial, StringComparison.Ordinal);
    }

    [Fact]
    public void Le_releve_des_saccades_decoupe_le_reste_de_l_image()
    {
        string edges = Game("FrameEdges.cs");
        Assert.Contains("[DefaultExecutionOrder(-32000)]", edges, StringComparison.Ordinal);
        Assert.Contains("yield return EndOfFrame;", edges, StringComparison.Ordinal);
        Assert.Contains("FrameProbe.Lap(\"entre deux images", edges, StringComparison.Ordinal);
        string game = Game("EdsGame.cs");
        Assert.Contains("gameObject.AddComponent<FrameEdges>();", game, StringComparison.Ordinal);
        int gui = game.IndexOf("private void OnGUI()", StringComparison.Ordinal);
        int lap = game.IndexOf("FrameProbe.Lap(\"rendu des caméras\");", gui, StringComparison.Ordinal);
        int title = game.IndexOf("_title.OnGui();", gui, StringComparison.Ordinal);
        Assert.True(gui > 0 && lap > gui && title > lap);
        Assert.Contains("FrameProbe.Frame();", edges, StringComparison.Ordinal);
        Assert.DoesNotContain("FrameProbe.Frame();", game, StringComparison.Ordinal);
        Assert.Contains("FrameProbe.Lap(\"scripts passés avant le jeu (corps, animations, interface)\");", game, StringComparison.Ordinal);
        string probe = Game("FrameProbe.cs");
        Assert.Contains("FrameTimingManager.CaptureFrameTimings();", probe, StringComparison.Ordinal);
        Assert.Contains("Write(line + Details());", probe, StringComparison.Ordinal);
        Assert.Contains("string memory = PcMemory.Text();", probe, StringComparison.Ordinal);
        Assert.Contains("GlobalMemoryStatusEx", Game("PcMemory.cs"), StringComparison.Ordinal);
        string build = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Editor", "EdsPcBuild.cs"));
        Assert.Contains("PlayerSettings.enableFrameTimingStats = true;", build, StringComparison.Ordinal);
    }

    [Fact]
    public void La_carte_peinte_se_calcule_en_priorite_basse()
    {
        string map = Game("PaintedMap.cs");
        Assert.Contains("byte[] pixels = LowPriority.Run(() => MapPainter.Paint(map, width, height, MapPainter.Margin, cancel, 1));", map, StringComparison.Ordinal);   // V3.11.2 : un seul fil ; V3.14.5 : puis gardée dans le cache
        string low = Game("LowPriority.cs");
        Assert.Contains("worker.Priority = ThreadPriority.BelowNormal;", low, StringComparison.Ordinal);
        Assert.Contains("worker.Priority = before;", low, StringComparison.Ordinal);
    }
}
