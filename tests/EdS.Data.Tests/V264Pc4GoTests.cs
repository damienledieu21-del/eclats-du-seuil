using EdS.Runtime;

namespace EdS.Data.Tests;

/// <summary>
/// Sous-lot V2.64 (accord de Damien du 29 novembre 2026 : tout ce qui optimise le jeu sur son PC à 4 Go) : sons placés dans le monde en mono, avertissement quand l'éditeur est réglé pour le téléphone sur un PC modeste.
/// </summary>
public class V264Pc4GoTests
{
    [Fact]
    public void Musique_lue_depuis_le_disque_en_stereo()
    {
        SoundImport import = StyleRules.SoundImportOf("Assets/Style/Music/eds_musique_woodland_fantasy.mp3");
        Assert.Equal(SoundLoad.Streamed, import.Load);
        Assert.False(import.Mono);
        Assert.Equal(0.5f, import.Quality);
    }

    [Theory]
    [InlineData("Assets/Style/Ambience/pluie.ogg")]
    [InlineData("Assets/Style/Ambiances/riviere.wav")]
    public void Nappe_d_ambiance_compressee_en_memoire_en_stereo(string path)
    {
        SoundImport import = StyleRules.SoundImportOf(path);
        Assert.Equal(SoundLoad.Compressed, import.Load);   // pas en continu : départ décalé fiable
        Assert.False(import.Mono);
    }

    [Fact]
    public void Ambiance_placee_dans_le_monde_compressee_et_mono()
    {
        string world = "Assets/Style/Sounds/Monde/fs836064_pluie.ogg";
        Assert.NotNull(StyleRules.AmbienceOf(world));
        SoundImport import = StyleRules.SoundImportOf(world);
        Assert.Equal(SoundLoad.Compressed, import.Load);
        Assert.True(import.Mono);
    }

    [Fact]
    public void Long_enregistrement_compresse_en_memoire_et_mono()
    {
        string purr = "Assets/Style/Sounds/Animaux/eds_ronron_BSB1010.ogg";
        Assert.True(StyleRules.IsLongRecording(purr));
        SoundImport import = StyleRules.SoundImportOf(purr);
        Assert.Equal(SoundLoad.Compressed, import.Load);
        Assert.True(import.Mono);
        Assert.Equal(0.5f, import.Quality);
    }

    [Fact]
    public void Bruitage_court_decompresse_et_mono()
    {
        SoundImport import = StyleRules.SoundImportOf("Assets/Style/Sounds/Animaux/eds_miaou_1_BSB1889.ogg");
        Assert.Equal(SoundLoad.Decompressed, import.Load);
        Assert.True(import.Mono);
        Assert.Equal(0.7f, import.Quality);
        Assert.Equal(SoundLoad.Decompressed, StyleRules.SoundImportOf(null!).Load);
    }

    [Theory]
    [InlineData(true, 4094, true)]                         // le PC de Damien, éditeur réglé pour Android
    [InlineData(true, MachineTier.ModestRam - 1, true)]
    [InlineData(true, MachineTier.ModestRam, false)]       // assez de mémoire
    [InlineData(true, 0, false)]                           // mémoire inconnue : rien
    [InlineData(true, -1, false)]
    [InlineData(false, 4094, false)]                       // déjà réglé pour le PC
    public void Avertissement_editeur_regle_pour_le_telephone(bool phoneTarget, int ramMb, bool expected) =>
        Assert.Equal(expected, MachineTier.PhoneTargetOnModestPc(phoneTarget, ramMb));
}

/// <summary>Revue Codex de la PR #276 : parcours des menus de construction pour le PC (<see cref="PcBuildPlan"/>).</summary>
public class V264PcBuildPlanTests
{
    [Fact]
    public void Regler_pour_ce_pc_deja_fait_ou_question()
    {
        Assert.Equal(PcBuildStep.AlreadyOnPc, PcBuildPlan.Switch(onWindows: true));
        Assert.Equal(PcBuildStep.AskSwitch, PcBuildPlan.Switch(onWindows: false));
    }

    [Theory]
    [InlineData(false, false, PcBuildStep.Cancelled)]
    [InlineData(false, true, PcBuildStep.Cancelled)]       // refusé : rien n'est fait, même si Unity avait répondu
    [InlineData(true, false, PcBuildStep.SwitchFailed)]    // module Windows absent
    [InlineData(true, true, PcBuildStep.SwitchedRelaunch)]
    public void Apres_la_question(bool accepted, bool switched, PcBuildStep expected) =>
        Assert.Equal(expected, PcBuildPlan.AfterSwitch(accepted, switched));

    [Theory]
    [InlineData(false, 3, PcBuildStep.AskSwitch)]          // la cible passe avant les scènes
    [InlineData(true, 0, PcBuildStep.NoScenes)]
    [InlineData(true, -1, PcBuildStep.NoScenes)]
    [InlineData(true, 1, PcBuildStep.Build)]
    public void Construire(bool onWindows, int scenes, PcBuildStep expected) =>
        Assert.Equal(expected, PcBuildPlan.Build(onWindows, scenes));

    [Fact]
    public void Scenes_cochees_avec_chemin_dans_l_ordre()
    {
        var scenes = new (string?, bool)[] { ("Assets/A.unity", true), ("Assets/B.unity", false), (null, true), ("", true), ("Assets/C.unity", true) };
        Assert.Equal(new[] { "Assets/A.unity", "Assets/C.unity" }, PcBuildPlan.Scenes(scenes));
        Assert.Empty(PcBuildPlan.Scenes(null));
    }

    [Fact]
    public void Chaque_etape_bloquante_a_un_message()
    {
        foreach (PcBuildStep step in new[] { PcBuildStep.AlreadyOnPc, PcBuildStep.AskSwitch, PcBuildStep.SwitchFailed, PcBuildStep.SwitchedRelaunch, PcBuildStep.NoScenes })
            Assert.False(string.IsNullOrEmpty(PcBuildPlan.Message(step)));
        Assert.Null(PcBuildPlan.Message(PcBuildStep.Build));
        Assert.Null(PcBuildPlan.Message(PcBuildStep.Cancelled));   // refus : silence
        Assert.Contains("Windows Build Support", PcBuildPlan.Message(PcBuildStep.SwitchFailed));
    }

    [Fact]
    public void Message_de_fin_de_construction()
    {
        Assert.Equal("Jeu construit pour ce PC (512 Mo) : D:/x.exe", PcBuildPlan.Result(true, "Succeeded", 512UL * 1024 * 1024, "D:/x.exe"));
        Assert.Contains("(Failed)", PcBuildPlan.Result(false, "Failed", 0, "D:/x.exe"));
        Assert.Contains("(inconnu)", PcBuildPlan.Result(false, null, 0, "D:/x.exe"));
        Assert.Equal("Builds/PC/EclatsDuSeuil.exe", PcBuildPlan.Output);
    }
}
