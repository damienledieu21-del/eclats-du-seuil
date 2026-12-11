using EdS.Runtime;

namespace EdS.Data.Tests;

/// <summary>
/// Sous-lot V2.63 (accord de Damien du 29 novembre 2026 : tout ce qui optimise le jeu sur son PC) : le décor est allégé aussi sur le PC
/// modeste (avant : seulement sur téléphone), entre le téléphone et le PC complet ; téléphone et PC complet inchangés.
/// </summary>
public class V263PcModesteTests
{
    [Fact]
    public void Pc_modeste_entre_telephone_et_pc_complet()
    {
        SceneLoad phone = PerfRules.Scene(DeviceTier.Phone), modest = PerfRules.Scene(DeviceTier.Modest), full = PerfRules.Scene(DeviceTier.Full);
        static void Between(float low, float mid, float high) => Assert.True(low < mid && mid < high, $"{low} < {mid} < {high}");
        Between(phone.Grass, modest.Grass, full.Grass);
        Between(phone.GrassDistance, modest.GrassDistance, full.GrassDistance);
        Between(phone.Plants, modest.Plants, full.Plants);
        Between(phone.Forest, modest.Forest, full.Forest);
        Between(phone.Villagers, modest.Villagers, full.Villagers);
        Between(phone.Livestock, modest.Livestock, full.Livestock);
        Between(phone.Particles, modest.Particles, full.Particles);
        Between(full.WheatStep, modest.WheatStep, phone.WheatStep);         // pas plus grand : moins d'épis
        Between(full.TerrainError, modest.TerrainError, phone.TerrainError);
        Assert.True(phone.Probe < modest.Probe && modest.Probe < full.Probe);
        Assert.False(modest.Bloom);                                         // décision de Damien : halo coupé sur PC modeste
        Assert.Equal(0.5f, modest.Grass);                                   // décision de Damien : herbe divisée par deux
    }

    [Fact]
    public void Telephone_et_pc_complet_inchanges()
    {
        SceneLoad phone = PerfRules.Scene(DeviceTier.Phone), full = PerfRules.Scene(DeviceTier.Full);
        // Valeurs d'avant V2.63 (tests sur Application.isMobilePlatform).
        Assert.Equal((0.2f, 0.5f, 0.5f, 1f / 3f, 1f / 3f, 0.5f, 0.6f, 8f, 128, false), (phone.Grass, phone.GrassDistance, phone.Plants, phone.Forest,
            phone.Villagers, phone.Livestock, phone.WheatStep, phone.TerrainError, phone.Probe, phone.Bloom));
        Assert.Equal(16, (int)Math.Round(40 * phone.Particles));
        Assert.Equal((1f, 1f, 1f, 1f, 1f, 1f, 0.32f, 3f, 512, true, 1f), (full.Grass, full.GrassDistance, full.Plants, full.Forest, full.Villagers,
            full.Livestock, full.WheatStep, full.TerrainError, full.Probe, full.Bloom, full.Particles));
    }

    [Fact]
    public void Jeu_branche_sur_la_classe_de_la_machine()
    {
        static string Game(string name) => File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", name));
        const string load = "DeviceQuality.Scene";
        Assert.Contains("float density = catalog.GrassDensity * load.Grass;", Game("StyleGrass.cs"));
        Assert.Contains("SceneLoad load = " + load + ";", Game("StyleGrass.cs"));
        string space = Game("SpaceView.cs");
        foreach (string part in new[] { ".Plants", ".Forest", ".Villagers", ".WheatStep" }) Assert.Contains(load + part, space);
        Assert.Contains(load + ".Livestock", Game("SpaceView.Animals.cs"));
        Assert.Contains(load + ".Particles", Game("Effects.cs"));
        string world = Game("StyleWorld.cs");
        foreach (string part in new[] { ".Bloom", ".TerrainError", ".Probe" }) Assert.Contains(load + part, world);
        Assert.DoesNotContain("_bloom.active = !Application.isMobilePlatform && catalog.Bloom > 0f;", world);
        // Relecture indépendante : un téléphone reste allégé même au réglage « Haute », et ses quantités arrondies restent celles d'avant
        // (divisions entières : 14 villageois → 4, 110 arbres → 36 ; particules 16, 3 et 8).
        Assert.Contains("PerfRules.Scene(Application.isMobilePlatform ? DeviceTier.Phone : Tier)", Game("DeviceQuality.cs"));
        Assert.Contains("Application.isMobilePlatform ? catalog.Villagers / 3 :", space);
        Assert.Contains("phone ? catalog.ForestTrees / 3 :", space);
        string effects = Game("Effects.cs");
        foreach (string kept in new[] { "Application.isMobilePlatform ? 16f :", "Application.isMobilePlatform ? 3f :", "Application.isMobilePlatform ? 8 :" })
            Assert.Contains(kept, effects);
    }

    [Fact]
    public void Memoire_rendue_apres_un_changement_de_zone()
    {
        static string Game(string name) => File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", name));
        string game = Game("EdsGame.cs");
        // Porte et voyage rapide : quelques images plus tard (ancien décor détruit), Unity rend ce qui ne sert plus.
        Assert.Contains("SpaceView.ForgetZoneModels();", game);
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(game, @"_unloadIn = UnloadDelay;").Count);
        Assert.Contains("if (_unloadIn > 0 && --_unloadIn == 0) Resources.UnloadUnusedAssets();", game);
        Assert.Contains("private const int UnloadDelay = 3;", game);
        // Les caches de modèles des dessous sont vidés (sinon ils retiennent leurs maillages et textures).
        string cave = Game("SpaceView.Cave.cs");
        foreach (string cache in new[] { "CaveModels.Clear();", "CryptModels.Clear();", "MineModels.Clear();" }) Assert.Contains(cache, cave);
        // V3.15.8 : le kit de la vallée aussi (pièces prêtes, bornes, mise en place de l'aire, avertissements), à côté de ceux des autres kits.
        string valley = Game("SpaceView.Vallee.cs");
        Assert.Contains("ForgetValley();", cave);
        foreach (string cache in new[] { "ValleyPieces.Clear();", "ValleyShapes.Clear();", "_valleyLayout = null;", "_valleyMap = null;" }) Assert.Contains(cache, valley);
        // Garde de texte (pas un test de comportement) : aucun autre dictionnaire statique de modèles par nom à vider.
        foreach (string file in Directory.GetFiles(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game"), "*.cs"))
        {
            string code = File.ReadAllText(file);
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(code, @"static readonly Dictionary<string, GameObject> (\w+)"))
                Assert.Contains(m.Groups[1].Value + ".Clear();", cave);
        }
    }
}
