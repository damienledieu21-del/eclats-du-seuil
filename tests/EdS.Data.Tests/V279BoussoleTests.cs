using System;
using System.IO;
using Xunit;

namespace EdS.Data.Tests;

/// <summary>V2.79 (essai joué du 30 novembre 2026, point 18 : « panneau de la boussole grand et opaque, il cache le décor »).</summary>
public class V279BoussoleTests
{
    [Fact]
    public void La_boussole_est_plus_petite_et_plus_transparente()
    {
        string root = Lot93UnityPackageTests.Root;
        string layout = File.ReadAllText(Path.Combine(root, "src", "EdS.Runtime", "HudLayoutV21.cs"));
        string hud = File.ReadAllText(Path.Combine(root, "unity", "Assets", "EdS", "Game", "HudView.cs"));
        Assert.Contains("Set(HudPart.Compass, Between(Anchor(740, 234, 440, 56, H.Center, V.Top)", layout, StringComparison.Ordinal);
        // V3.27.1 (essai joué du 29 décembre 2026 : « illisibles sur un ciel clair ») : toujours la même petite place ; la bande à 45 % devient un voile aux bouts
        // fondus, assez sombre pour se lire sur la neige (V3271EssaiJoueTests), et l'heure n'a que la largeur de son texte.
        Assert.Contains("_compassStrip = UiKit.Image(_compass, \"Bande\", UiV21Art.Veil, UiKit.Alpha(Color.white, HudPlates.VeilAlpha), Image.Type.Sliced);", hud, StringComparison.Ordinal);
        Assert.Contains("At(_compassStrip, 0f, 0f, c.W, c.H * 0.56f);", hud, StringComparison.Ordinal);
    }
}
