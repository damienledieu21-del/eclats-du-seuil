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
        Assert.Contains("UiV21Art.Track, UiKit.Alpha(Color.white, 0.45f), Image.Type.Sliced);", hud, StringComparison.Ordinal);
    }
}
