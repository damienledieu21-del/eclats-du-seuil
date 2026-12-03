using EdS.Runtime;

namespace EdS.Data.Tests;

/// <summary>
/// V2.90 (essai joué du 1er décembre 2026) : défaut 14, les murs et rochers du décor arrêtent la caméra (<see cref="CameraRules.FootprintBox"/>) ;
/// défaut 5, aperçu en direct du créateur de personnage, caméra devant le héros.
/// </summary>
[Trait("Category", "Runtime")]
public sealed class V290EssaiJoueTests
{
    private static (double X, double Z)[] Square(double x0, double z0, double x1, double z1) => new[] { (x0, z0), (x1, z0), (x1, z1), (x0, z1) };

    [Fact]
    public void Un_rocher_haut_et_compact_arrete_la_camera()
    {
        CameraBox? box = CameraRules.FootprintBox(Square(2, 3, 6, 5), 3.5);
        Assert.NotNull(box);
        Assert.Equal((2.0, 0.0, 3.0, 6.0, 3.5, 5.0), (box!.Value.MinX, box.Value.MinY, box.Value.MinZ, box.Value.MaxX, box.Value.MaxY, box.Value.MaxZ));
        // La caméra derrière le rocher se rapproche du personnage.
        double clear = CameraRules.ClearDistance((0, 1.6, 4), (1, 0, 0), new[] { box.Value });
        Assert.True(clear < 2.0);
    }

    [Fact]
    public void Muret_long_mur_en_biais_et_contours_invalides_n_arretent_pas_la_camera()
    {
        Assert.Null(CameraRules.FootprintBox(Square(0, 0, 4, 4), 1.2));   // trop bas : la caméra passe au-dessus
        Assert.Null(CameraRules.FootprintBox(new[] { (0.0, 0.0), (20.0, 20.0), (20.6, 19.4), (0.6, -0.6) }, 4));   // long mur en biais
        Assert.Null(CameraRules.FootprintBox(new[] { (0.0, 0.0), (1.0, 1.0) }, 4));
        Assert.Null(CameraRules.FootprintBox(Square(0, 0, 4, 4), double.NaN));
        Assert.Null(CameraRules.FootprintBox(new[] { (0.0, 0.0), (double.NaN, 1.0), (1.0, 1.0) }, 4));
        Assert.Null(CameraRules.FootprintBox(null!, 4));
        Assert.Null(CameraRules.FootprintBox(Square(0, 0, 0.3, 0.3), 3));   // poteau : la caméra passe à côté
        Assert.NotNull(CameraRules.FootprintBox(Square(0, 0, 0.9, 0.9), 3));
    }

    [Fact]
    public void Les_obstacles_du_decor_recoivent_leur_boite_et_le_createur_montre_le_heros()
    {
        string Script(string name) => File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", name));
        string space = Script("SpaceView.cs"), game = Script("EdsGame.cs"), creator = Script("HeroCreatorView.cs"), rig = Script("CameraRig.cs");
        Assert.Contains("if (_cameraBoxes.Count == boxes) ObstacleCameraBox(obstacle, children);", space, StringComparison.Ordinal);
        Assert.Contains("if (kind == StyleBuilding.Woods || !Blocks(kind)) return;", space, StringComparison.Ordinal);
        Assert.Contains("PreviewLook();", game, StringComparison.Ordinal);
        Assert.Contains("_camera.Portrait(true, heroYaw);", game, StringComparison.Ordinal);   // V2.96 (défaut 3) : orientation réelle du héros
        Assert.Contains("_camera.Portrait(false, _playerYaw);", game, StringComparison.Ordinal);
        Assert.Contains("Changes++;", creator, StringComparison.Ordinal);
        Assert.Contains("private float Wanted => _portrait ? PortraitDistance", rig, StringComparison.Ordinal);
        // Relecture indépendante de la PR #304 : la pose du créateur ne change ni ne sauve les réglages ; portes battantes, Envers et
        // panneaux sans boîte ; caches vidés en quittant l'aventure.
        Assert.Contains("PlayerPrefs.SetFloat(PitchKey, _portrait ? _savedPitch : _pitch);", rig, StringComparison.Ordinal);
        // V2.99 (relecture indépendante de la PR #316) : ni quand un écran est ouvert (le zoom de la grande carte).
        Assert.Contains("float scroll = _portrait || _blocked ? 0f : Input.mouseScrollDelta.y;", rig, StringComparison.Ordinal);
        Assert.Contains("foreach ((string gate, GateSwing _) in _gates)", space, StringComparison.Ordinal);
        Assert.Contains("GroundCache.Clear();", game, StringComparison.Ordinal);
    }
}

[Trait("Category", "Runtime")]
public sealed class V290SolTests
{
    [Fact]
    public void Sol_en_512_sur_pc_modeste_et_telephone_1024_sur_pc_complet()
    {
        Assert.Equal(512, PerfRules.Scene(DeviceTier.Phone).GroundResolution);
        Assert.Equal(512, PerfRules.Scene(DeviceTier.Modest).GroundResolution);
        Assert.Equal(1024, PerfRules.Scene(DeviceTier.Full).GroundResolution);
    }
}

[Trait("Category", "Runtime")]
public sealed class V291PlantesTests
{
    [Fact]
    public void Les_plantes_sont_posees_par_lots_apres_le_chargement()
    {
        string space = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "SpaceView.cs"));
        Assert.Contains("            PlantStep(camera);   // V2.91", space, StringComparison.Ordinal);
        Assert.True(space.IndexOf("BourgStep(camera);", StringComparison.Ordinal) < space.IndexOf("PlantStep(camera);", StringComparison.Ordinal));
        Assert.Contains("if (_bourgPending.Count > 0) return;   // un seul budget par image", space, StringComparison.Ordinal);
        Assert.Contains("if (_envers && plant != null) DarkenUnder(plant);", space, StringComparison.Ordinal);
        Assert.Contains("_plantPending.Clear();   // V2.91 : plantes pas encore posées", space, StringComparison.Ordinal);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(space, "StyleSlot\\.Plant, "));   // une seule pose : PlantStep
    }
}
