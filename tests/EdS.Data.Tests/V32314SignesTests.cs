using EdS.Runtime;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23.14 (essai en jeu du 17 décembre 2026, exécutable de main f515c10, sauvegarde d'essai « vallons-village » v41 copiée dans
/// <c>Fixtures/v3.23.14</c>, jeu au premier plan) : signes du Grand Solitaire prévus à 23 h 08 min 49 s au pré des loups (−10 ; 30), apparition à
/// 23 h 11 min 49 s ; le héros à la place du village (−18 ; −12). Rien vu de 23 h 08 à 23 h 12 : ni ligne d'état, ni grand texte violet, ni
/// message, ni repère ; « Grand Solitaire : assaut dans 59 min » vers 23 h 13 seulement. Rejoué ici : le cœur dit bien chaque signe, mais la
/// ligne du boss n'était que la dernière des indications du bas de l'écran, après « F : faire halte » (la place du village est un point sûr) ;
/// et une partie reprise pendant une venue gardée dans la sauvegarde ne disait rien avant le signe suivant.
/// </summary>
[Trait("Category", "World")]
public sealed class V32314SignesTests : IDisposable
{
    /// <summary>Jeudi 17 décembre 2026, 23 h 05 (heure de Paris).</summary>
    private const long Start = 1797545100;

    /// <summary>Début des signes, tel que la sauvegarde du jeu de 23 h 11 min 22 s le dit (<c>signsStartMs</c>).</summary>
    private const long SignsMs = 1797545329000;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v32314_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private string SavePath => Path.Combine(_folder, "partie.json");

    private AdventureSession Load(long at)
    {
        if (!File.Exists(SavePath))
        {
            Directory.CreateDirectory(_folder);
            File.Copy(Path.Combine(AppContext.BaseDirectory, "Fixtures", "v3.23.14", "vallons-village.json"), SavePath, true);
        }
        return AdventureSession.LoadAt(DataDirectory, Path.Combine(AppContext.BaseDirectory, "scenarios"), SavePath, at);
    }

    private static string Hhmmss(long unix) => DateTimeOffset.FromUnixTimeSeconds(unix).ToOffset(TimeSpan.FromHours(1)).ToString("HH:mm:ss");

    /// <summary>Le jeu donne l'heure réelle toutes les 30 s (<c>SeasonView.ClockInterval</c>) ; héros immobile ; pas de 50 ms.</summary>
    private static List<(string When, string Text)> Play(AdventureSession a, long from, long until, Action<long>? each = null)
    {
        var said = new List<(string, string)>();
        double seconds = 0, sinceClock = double.MaxValue;
        while (from + (long)seconds < until)
        {
            if (sinceClock >= 30) { sinceClock = 0; a.SetCivilTime(from + (long)seconds); }
            a.Combat.SetMove(0, 0);
            a.Advance(0.05);
            seconds += 0.05;
            sinceClock += 0.05;
            foreach (string m in a.DrainMessages()) said.Add((Hhmmss(from + (long)seconds), m));
            each?.Invoke(from + (long)seconds);
        }
        return said;
    }

    [Fact]
    public void Pendant_les_signes_la_ligne_de_l_etat_du_monde_les_dit_meme_au_point_sur()
    {
        AdventureSession a = Load(Start);
        string? at0905 = null, at0900 = null, at1000 = null, at1130 = null, at1300 = null;
        bool restHint = false;
        List<MapMarker>? signsMarkers = null;
        List<(string When, string Text)> said = Play(a, Start, Start + 8 * 60 + 5, now =>
        {
            string t = Hhmmss(now);
            if (t == "23:06:00") at0905 = a.WorldStateLine;
            if (t == "23:09:00") { at0900 = a.WorldStateLine; restHint = a.CanRest; signsMarkers = a.MapMarkers().Where(m => m.Kind == MapMarkerKind.WorldBoss).ToList(); }
            if (t == "23:10:00") at1000 = a.WorldStateLine;
            if (t == "23:11:30") at1130 = a.WorldStateLine;
            if (t == "23:13:00") at1300 = a.WorldStateLine;
        });
        WorldBossEvent e = a.World.WorldBossEvents[0]!;
        Assert.Equal(SignsMs, e.SignsStartMs);
        Assert.Equal("pre_des_loups", e.Site.Id);
        // Le cœur dit chaque signe, à son heure (et les écrit en grand : WorldBossAnnounced).
        Assert.Contains(("23:08:49", "La terre tremble au nord : le Grand Solitaire s'éveille. Il sera là dans 3 min."), said);
        Assert.Contains(("23:09:49", "Le ciel se refroidit au nord : le Grand Solitaire approche. Encore 2 min."), said);
        Assert.Contains(("23:11:04", "Les bêtes quittent la route au nord : le Grand Solitaire arrive !"), said);
        Assert.Contains(("23:11:49", "Le Grand Solitaire est sorti du Seuil. Il reste 60 min avant son assaut."), said);
        Assert.Equal(4, a.WorldBossAnnounced);
        // Le défaut : à la place du village (point sûr), l'indication du bas de l'écran était « F : faire halte », qui passait devant la
        // ligne du boss. Elle est maintenant dans la ligne de l'état du monde, en haut, toujours montrée.
        Assert.True(restHint, "la halte est possible à la place du village (l'indication du bas la proposait)");
        Assert.Null(at0905);
        Assert.Equal("Grand Solitaire : la terre tremble au nord, là dans 3 min", at0900);
        Assert.Equal("Grand Solitaire : le ciel se refroidit au nord, là dans 2 min", at1000);
        Assert.Equal("Grand Solitaire : les bêtes fuient au nord, là dans 1 min", at1130);
        Assert.Equal("Grand Solitaire : assaut dans 59 min", at1300);
        // Un repère au point d'émergence prévu pendant les signes.
        MapMarker marker = Assert.Single(signsMarkers!);
        Assert.Equal(("Signes : Le Grand Solitaire", -10.0, 30.0), (marker.Name, marker.X, marker.Z));
    }

    /// <summary>
    /// Partie reprise pendant les signes (sauvegarde écrite à 23 h 10 avec l'occurrence en cours, comme celle du jeu à 23 h 11 min 22 s) :
    /// avant, rien n'était dit avant le signe suivant (l'avis n'est donné qu'à la naissance de l'occurrence) ; maintenant le signe du moment
    /// est dit une fois, en grand, dès que la place du héros est connue.
    /// </summary>
    [Fact]
    public void Reprise_pendant_les_signes_dit_le_signe_du_moment()
    {
        AdventureSession a = Load(Start);
        Play(a, Start, SignsMs / 1000 + 71);   // 23 h 10 min 00 s
        a.Save();
        AdventureSession again = Load(SignsMs / 1000 + 71);
        Assert.Equal(WorldBossStage.Signs, again.World.WorldBossEvents[0]?.Stage);
        List<(string When, string Text)> said = Play(again, SignsMs / 1000 + 71, SignsMs / 1000 + 73);
        Assert.Contains(said, s => s.Text == "Le ciel se refroidit au nord : le Grand Solitaire approche. Encore 2 min.");
        Assert.Equal(1, again.WorldBossAnnounced);
        Assert.Equal("Le ciel se refroidit au nord : le Grand Solitaire approche. Encore 2 min.", again.LastWorldBossAnnounce);
        // Une seule fois : au signe suivant, l'avis habituel.
        said = Play(again, SignsMs / 1000 + 73, SignsMs / 1000 + 140);
        Assert.Equal(2, again.WorldBossAnnounced);
        Assert.DoesNotContain(said, s => s.Text.StartsWith("Le ciel se refroidit", StringComparison.Ordinal));
        Assert.Single(said, s => s.Text.StartsWith("Les bêtes quittent la route", StringComparison.Ordinal));
    }

    /// <summary>Reprise pendant qu'il erre : « Le Grand Solitaire rôde au nord… », une fois.</summary>
    [Fact]
    public void Reprise_pendant_qu_il_erre_le_dit_une_fois()
    {
        AdventureSession a = Load(Start);
        Play(a, Start, SignsMs / 1000 + 200);
        a.Save();
        AdventureSession again = Load(SignsMs / 1000 + 200);
        Assert.Equal(WorldBossStage.Roaming, again.World.WorldBossEvents[0]?.Stage);
        List<(string When, string Text)> said = Play(again, SignsMs / 1000 + 200, SignsMs / 1000 + 210);
        Assert.Single(said, s => s.Text.StartsWith("Le Grand Solitaire rôde ", StringComparison.Ordinal) && s.Text.EndsWith(" Il reste 60 min avant son assaut.", StringComparison.Ordinal));
        Assert.Equal(1, again.WorldBossAnnounced);
    }

    /// <summary>Unity : la ligne dans l'état du monde (plus parmi les indications) ; le résumé du souvenir effacé par un dialogue.</summary>
    [Fact]
    public void Unity_ligne_en_haut_et_souvenir_efface_par_un_dialogue()
    {
        static string Unity(string f) => File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", f));
        string game = Unity("EdsGame.cs");
        Assert.Contains("_hud.Clock(heroicPanel ? a.WorldStateLineOnly : a.WorldStateLine);", game, StringComparison.Ordinal);
        Assert.DoesNotContain("a.WorldBossStatus is string", game, StringComparison.Ordinal);
        Assert.Contains("Seconds = BossAnnounceSeconds", game, StringComparison.Ordinal);
        Assert.Contains("if (!calm || a.Dialogue != null)", Unity("StoryStage.cs"), StringComparison.Ordinal);
    }
}
