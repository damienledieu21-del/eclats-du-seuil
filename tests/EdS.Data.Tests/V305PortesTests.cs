using System;
using System.IO;

namespace EdS.Data.Tests;

/// <summary>
/// V3.05 (accord de Damien du 5 décembre 2026, « Fait 1 et 2 ») : un changement de zone se construit par morceaux, une image après l'autre,
/// sous l'écran de chargement (essai automatique du même jour : 4 à 18 s d'une seule image en revenant dans les Vallons). Lecture du code Unity.
/// </summary>
[Trait("Category", "Runtime")]
public sealed class V305PortesTests
{
    private static string Script(string folder, string name) =>
        File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", folder, name));

    [Fact]
    public void Changement_de_zone_par_morceaux()
    {
        string game = Script("Game", "EdsGame.cs");
        int change = game.IndexOf("private void ChangeSession(AdventureSession a)", StringComparison.Ordinal);
        int stepwise = game.IndexOf("_changing = ChangeSteps(System.Threading.Tasks.Task.Run(() => MapWarmup.Prepare(session, known))).GetEnumerator();", change, StringComparison.Ordinal);
        Assert.True(change > 0 && stepwise > change);
        // Chaque image : un morceau d'au plus ChangeSliceMs, puis rien d'autre de l'aventure (ni commande, ni monde qui avance).
        int update = game.IndexOf("private void UpdateAdventure()", StringComparison.Ordinal);
        int step = game.IndexOf("if (_changing != null)\n            {\n                StepChange();", update, StringComparison.Ordinal);
        int preview = game.IndexOf("PreviewLook();", update, StringComparison.Ordinal);
        Assert.True(update > 0 && step > update && preview > step);
        Assert.Contains("while (more && _changing.Current && slice.Elapsed.TotalMilliseconds < ChangeSliceMs);", game, StringComparison.Ordinal);
        // La carte de la nouvelle zone est préparée sur un fil de calcul, attendue sans tourner à vide, son relief repris s'il vaut.
        Assert.Contains("while (!warm.IsCompleted)", game, StringComparison.Ordinal);
        Assert.Contains("FrameProbe.Wait(\"carte\");\n                yield return false;", game.Replace("\r\n", "\n"), StringComparison.Ordinal);
        Assert.Contains("foreach (bool step in ShowAdventureSessionSteps(true)) yield return step;", game, StringComparison.Ordinal);
        // Les repères de la nouvelle zone aussi, et l'interface cachée pendant la construction.
        Assert.Contains("_markers = new WorldMarkers(_adventure, stepwiseMarkers) { Signature = signature };", game, StringComparison.Ordinal);
        Assert.Contains("&& !TalentsOpen && _changing == null;", game, StringComparison.Ordinal);
        // Quitter l'aventure arrête une construction en cours ; l'essai automatique attend la fin d'une construction.
        Assert.Contains("if (_changing != null)   // V3.05 : une construction de zone en cours s'arrête avec l'aventure", game, StringComparison.Ordinal);
        Assert.Contains("if (EdsGame.ZoneChanging) return;", Script("Editor", "EdsAutoTrial.cs"), StringComparison.Ordinal);
        // Relecture indépendante de la PR #322 : l'image qui lance la construction s'arrête là aussi (la carte se prépare sur un fil de calcul).
        int changeCall = game.IndexOf("if (a.Opened != _shownSession)\n            {\n                ChangeSession(a);", StringComparison.Ordinal);
        int stop = game.IndexOf("if (_changing != null)", changeCall, StringComparison.Ordinal);
        int warmNav = game.IndexOf("WarmNavigation(a);", changeCall, StringComparison.Ordinal);
        Assert.True(changeCall > 0 && stop > changeCall && warmNav > stop);
        // Revue Codex de la PR #322 (P2) : ni dessin ni boutons du souvenir pendant la construction.
        Assert.Contains("if (_changing == null) _stage?.Draw(_adventure,", game, StringComparison.Ordinal);
        // 2e partie : la caméra ne dessine pas le monde sous l'écran de chargement, morceaux de 120 ms.
        // V3.10 : sauf pendant les deux images du rendu répété (le monde dessiné derrière l'écran opaque).
        Assert.Contains("_camera.Cover(!warm && (_title.Covers || _changing != null));", game, StringComparison.Ordinal);
        Assert.Contains("public const double ChangeSliceMs = 120;", game, StringComparison.Ordinal);
        // Une attente du sol ou de l'herbe rend la main jusqu'à l'image suivante (pas d'attente active sous l'écran de chargement).
        string view = Script("Game", "SpaceView.cs");
        Assert.Contains("yield return false;   // V3.05 (2e partie) : rien à faire cette image (pas d'attente active)", view, StringComparison.Ordinal);
        Assert.Contains("Waiting = !_dressing.Current;", view, StringComparison.Ordinal);
        // Une porte : écran noir court, l'écran peint seulement si la construction dure ; un voyage garde l'écran peint.
        // V3.09 : la reprise après une chute (même zone) garde l'écran noir court.
        Assert.Contains("if (!revive && a.Travels != _shownTravels) _loading.StartHold(screen, _changeText);\n                else _loading.StartQuickHold();", game.Replace("\r\n", "\n"), StringComparison.Ordinal);
        Assert.Contains("if (_loading.Quick && _changeClock.Elapsed.TotalSeconds >= QuickHoldSeconds && _changeScreen != null)", game, StringComparison.Ordinal);
        string loading = Script("Game", "LoadingView.cs");
        Assert.Contains("public void StartQuickHold()", loading, StringComparison.Ordinal);
        Assert.Contains("if (_loading.Quick) _fade = 0f;\n            _loading.EndHold();", game.Replace("\r\n", "\n"), StringComparison.Ordinal);   // revue Codex de la PR #323
        Assert.Contains("public const float QuickFadeSeconds = 0.3f;", loading, StringComparison.Ordinal);
    }
}
