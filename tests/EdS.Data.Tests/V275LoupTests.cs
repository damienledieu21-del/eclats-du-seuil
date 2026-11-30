namespace EdS.Data.Tests;

using System;
using System.IO;
using Xunit;

public class V275LoupTests
{
    [Fact]
    public void Le_modele_anime_d_un_animal_est_choisi_parmi_ceux_qui_ont_un_corps()
    {
        string src = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Editor", "EdsStyle.cs")).Replace("\r\n", "\n");
        Assert.Contains("models.Add((file, HasBody(source)));", src, StringComparison.Ordinal);
        Assert.DoesNotContain("source.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length > 0", src, StringComparison.Ordinal);
    }
}
