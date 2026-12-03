namespace EdS.Data.Tests;

using System;
using System.IO;
using EdS.Runtime;
using Xunit;

/// <summary>
/// V2.92 (essai de Damien du 2 décembre 2026) : le héros d'une partie d'avant le créateur reste le paladin (armure et bouclier) ; les sols
/// du kit du Bourg (place, rues, ruelles, bordures) suivent le sol affiché sommet par sommet, au lieu d'un plan commun qui passait au-dessus
/// du héros.
/// </summary>
[Trait("Category", "Runtime")]
public sealed class V292RetourDamienTests
{
    private static string Unity(string file) => File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", file));

    [Fact]
    public void Le_dessus_des_sols_poses_reste_juste_au_dessus_du_sol()
    {
        Assert.Equal(0.04, BourgGround.DrapeTop(BourgModels.Paving), 9);
        Assert.Equal(0.04, BourgGround.DrapeTop(BourgModels.Street), 9);
        Assert.Equal(0.04, BourgGround.DrapeTop(BourgModels.Lane), 9);
        Assert.Equal(0.12, BourgGround.DrapeTop(BourgModels.Curb), 9);
        // Le dessus de chaque pièce est sous sa hauteur d'origine : la pièce descend d'au moins sa hauteur moins le dessus voulu.
        foreach (string piece in new[] { BourgModels.Paving, BourgModels.Street, BourgModels.Lane, BourgModels.Curb })
            Assert.True(BourgModels.Box(piece)!.Value.Top >= BourgGround.DrapeTop(piece));
    }

    [Fact]
    public void Les_sols_du_kit_suivent_le_sol_sommet_par_sommet()
    {
        string bourg = Unity("Game/SpaceView.Bourg.cs");
        Assert.DoesNotContain("GroundOnSquare", bourg, StringComparison.Ordinal);
        Assert.DoesNotContain("SharedPlane", bourg, StringComparison.Ordinal);
        Assert.Contains("if (!Drape(model, p.Piece)) GroundOnSlope(holder.transform, p.Piece, x, z, (float)p.Yaw);", bourg, StringComparison.Ordinal);
        // V2.96 (défaut 35) : la hauteur de chaque sommet est interpolée entre les nœuds d'une grille du monde, calculés une fois.
        Assert.Contains("w.y += DrapeHeight(w.x, w.z) + lift;", bourg, StringComparison.Ordinal);
        Assert.Contains("h = StyleWorld.StandHeight(i * DrapeGrid, j * DrapeGrid);", bourg, StringComparison.Ordinal);
        Assert.Contains("_meshes.Add(draped);", bourg, StringComparison.Ordinal);
        Assert.Contains("Mesh draped = Tessellate(source, t, KitDrapeStep);", bourg, StringComparison.Ordinal);
        Assert.Contains("private const float KitDrapeStep = 1f;", bourg, StringComparison.Ordinal);
        Assert.Contains("int n = Longest(t, pos[a], pos[b], pos[c]) > step ? cuts : 1;", bourg, StringComparison.Ordinal);
        string editor = Unity("Editor/EdsBuildingTextures.cs");
        Assert.Contains("model.isReadable = true;", editor, StringComparison.Ordinal);
    }

    [Fact]
    public void Un_corps_qui_recule_joue_son_pas_a_rebours()
    {
        string look = Unity("Game/StyleLook.cs");
        Assert.Contains("_againstFor = dot < BackwardDot ? _againstFor + deltaTime : 0f;", look, StringComparison.Ordinal);
        Assert.Contains("if (_againstFor >= BackwardDelay) _backward = true;", look, StringComparison.Ordinal);
        Assert.Contains("else if (dot > 0f) _backward = false;", look, StringComparison.Ordinal);
        Assert.Contains("private const float BackwardMinSpeed = 0.3f, BackwardDelay = 0.25f;", look, StringComparison.Ordinal);
        Assert.Contains("human.Blend(_walkClip, _trotClip, (float)t, sign * (float)rw, sign * (float)rr, 0.2f);", look, StringComparison.Ordinal);
        Assert.Contains("_animation.SetSpeed(clip, (_backward ? -1f : 1f) * (float)Locomotion.PlaybackRate(_speed, natural));", look, StringComparison.Ordinal);
        Assert.Contains("_animation.SetSpeed(_playing, (_backward ? -1f : 1f) * (float)Locomotion.PlaybackRate(speed, _walkNatural, 0.35, 1.6));", look, StringComparison.Ordinal);
        string bodies = Unity("Game/HumanBodies.cs");
        Assert.Contains("if (speed < 0f) KeepInLoop(i);", bodies, StringComparison.Ordinal);
        Assert.Contains("if (rateA < 0f) KeepInLoop(ia);", bodies, StringComparison.Ordinal);
        Assert.Contains("if (speed < 0f && state.time <= 0f) state.time += state.length;", bodies, StringComparison.Ordinal);
    }

    [Fact]
    public void Le_heros_d_avant_le_createur_reste_le_paladin()
    {
        string bodies = Unity("Game/HumanBodies.cs");
        Assert.Contains("return catalog.Hero == null && catalog.HumanHero ? HumanLooks.For(\"heros\", \"heros\") : (HumanLook?)null;", bodies, StringComparison.Ordinal);
    }
}
