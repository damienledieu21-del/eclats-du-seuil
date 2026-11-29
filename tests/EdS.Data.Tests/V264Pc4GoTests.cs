using EdS.Runtime;

namespace EdS.Data.Tests;

/// <summary>
/// Sous-lot V2.64 (accord de Damien du 29 novembre 2026 : tout ce qui optimise le jeu sur son PC à 4 Go) : musiques et ambiances lues en
/// continu depuis le disque, sons placés dans le monde en mono, avertissement quand l'éditeur est réglé pour le téléphone sur un PC modeste.
/// </summary>
public class V264Pc4GoTests
{
    [Theory]
    [InlineData("Assets/Style/Music/eds_musique_woodland_fantasy.mp3")]
    [InlineData("Assets/Style/Ambience/pluie.ogg")]
    [InlineData("Assets/Style/Ambiances/riviere.wav")]
    public void Musiques_et_ambiances_lues_depuis_le_disque_en_stereo(string path)
    {
        SoundImport import = StyleRules.SoundImportOf(path);
        Assert.Equal(SoundLoad.Streamed, import.Load);
        Assert.False(import.Mono);
        Assert.Equal(0.5f, import.Quality);
    }

    [Fact]
    public void Ambiance_du_monde_reconnue_a_son_nom_lue_depuis_le_disque()
    {
        string world = "Assets/Style/Sounds/Monde/fs836064_pluie.ogg";
        Assert.NotNull(StyleRules.AmbienceOf(world));
        Assert.Equal(SoundLoad.Streamed, StyleRules.SoundImportOf(world).Load);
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
