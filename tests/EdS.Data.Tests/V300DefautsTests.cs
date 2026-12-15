using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EdS.Data.Zones;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.Simulation.Engine;
using EdS.World;
using Xunit;
using static EdS.Data.Tests.V228b2PassageTests;

namespace EdS.Data.Tests;

/// <summary>
/// V3.00 (les huit défauts restés après l'essai de la V2.99 sur le PC de Damien, 3 décembre 2026 ; « Corrige les 8 ») : caméra sur un toit en
/// appentis, gel au lancement, cible lointaine gardée, eau plate, arbres simplifiés tout près, touche M, boussole, messages sous la bulle ;
/// plus l'erreur « Collection was modified » trouvée pendant l'essai (Unity seulement).
/// </summary>
[Trait("Category", "Runtime")]
public sealed class V300DefautsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v300_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private static string Script(params string[] path) =>
        File.ReadAllText(Path.Combine(new[] { Lot93UnityPackageTests.Root, "unity", "Assets", "EdS" }.Concat(path).ToArray())).Replace("\r\n", "\n");

    private static string Core(params string[] path) =>
        File.ReadAllText(Path.Combine(new[] { Lot93UnityPackageTests.Root, "src" }.Concat(path).ToArray())).Replace("\r\n", "\n");

    [Fact]
    public void Camera_sous_un_appentis()
    {
        // Défaut 1 : la caméra entrée dans l'enveloppe d'un bâtiment (son modèle entier, porche et auvent compris, et non sa seule emprise)
        // l'efface, comme un mur qui cache le joueur.
        var min = (0.0, 0.0, 0.0);
        var max = (10.0, 6.0, 8.0);
        Assert.True(OccluderRules.CameraInside((5, 3, 4), min, max));
        Assert.True(OccluderRules.CameraInside((-0.3, 6.3, 8.3), min, max), "marge de 0,4 m autour de l'enveloppe");
        Assert.False(OccluderRules.CameraInside((-0.5, 3, 4), min, max));
        Assert.False(OccluderRules.CameraInside((5, 6.5, 4), min, max));
        Assert.False(OccluderRules.CameraInside((5, 3, 8.5), min, max));
        string view = Script("Game", "SpaceView.cs");
        Assert.Contains("HasShell = seen, ShellMin = seen ? Vector3.Min(all.min, new Vector3(x0, 0f, z0))", view, StringComparison.Ordinal);
        Assert.Contains("o.HasShell && OccluderRules.CameraInside((camera.x, camera.y, camera.z), (lo.x, lo.y, lo.z), (hi.x, hi.y, hi.z))", view,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Lancement_par_morceaux()
    {
        // Défaut 2 : la partie est lue sur un fil de calcul pendant que l'écran titre s'anime, puis l'aventure s'ouvre en plusieurs images ;
        // les étapes s'écrivent dans le journal du jeu (Player.log) pour le prochain relevé.
        string game = Script("Game", "EdsGame.cs");
        Assert.Contains("System.Threading.Tasks.Task.Run(() =>", game, StringComparison.Ordinal);   // V3.03 (9/n) : avec la carte préparée
        // V3.23.11 : chargée avec la date réelle (glace du lac dès la première session, place exacte d'une sauvegarde d'essai).
        Assert.Contains("AdventureSession session = AdventureSession.LoadAt(data, scenarios, save, DateTimeOffset.UtcNow.ToUnixTimeSeconds());", game, StringComparison.Ordinal);
        Assert.Contains("_adventure = _preloaded ?? AdventureSession.LoadAt(", game, StringComparison.Ordinal);
        Assert.Contains("foreach (bool _ in OpenAdventure()) yield return null;", game, StringComparison.Ordinal);
        Assert.Contains("foreach (bool _ in OpenAdventure()) { }", game, StringComparison.Ordinal);
        int open = game.IndexOf("foreach (bool _ in OpenAdventure()) yield return null;", StringComparison.Ordinal);
        Assert.True(game.IndexOf("_ready = true;", open, StringComparison.Ordinal) > open, "le jeu reste « en préparation » jusqu'au dernier morceau");
        Assert.Contains("FrameProbe.Mark(\"écran titre fermé\")", game, StringComparison.Ordinal);
        Assert.Contains("public static void Mark(string stage)", Script("Game", "FrameProbe.cs"), StringComparison.Ordinal);
    }

    /// <summary>Pont temps réel sur la partie, branché comme celui de l'aventure (portée de choix de 20 m).</summary>
    private static RealtimeCombat Bridge(WorldSession w) =>
        new(w.Zone.Setup, w.Zone.Engine, w.CombatantId, () => w.Step(), Fixed.FromInt(20),
            () => new CombatBinding(w.Zone.Setup, w.Zone.Engine, w.CombatantId), () => w.RenewsSessions);

    private static double Gap(RealtimeCombat c, string id)
    {
        GroundVector a = c.Player().View.Position!.Value, b = c.Others().Single(o => o.Id == id).View.Position!.Value;
        double dx = (b.X.Raw - a.X.Raw) / 1e4, dz = (b.Z.Raw - a.Z.Raw) / 1e4;
        return Math.Sqrt(dx * dx + dz * dz);
    }

    [Fact]
    public void Une_bete_calme_n_est_choisie_que_de_pres()
    {
        // Défaut 21 (en partie corrigé par la V2.99) : le jeu ne choisit plus de lui-même une créature calme à plus de 10 m ; celle que le
        // joueur choisit (Tab) reste sa cible, même calme et loin.
        Assert.Equal(10.0, TargetKeeper.QuietRangeMeters);
        Assert.Equal(Fixed.FromInt(10), TargetKeeper.QuietRange);
        // Revue Codex de la PR #317 : la limite se compte en entiers du moteur (11,15 m entre les centres, rayons de 0,45 et 0,7 m : à portée,
        // alors qu'en flottants l'écart valait 10,000000000000002).
        GroundVector o = At(0, 0);
        Assert.True(TargetKeeper.QuietReach(o, Fixed.Parse("0.45"), At(11.15, 0), Fixed.Parse("0.7")));
        Assert.False(TargetKeeper.QuietReach(o, Fixed.Parse("0.45"), At(11.1501, 0), Fixed.Parse("0.7")));
        Assert.True(TargetKeeper.QuietReach(o, null, At(6, 8), null));
        Assert.False(TargetKeeper.QuietReach(o, null, At(6, 8.0001), null));
        WorldSession w = Open(TwoSectors.Value);
        RealtimeCombat c = Bridge(w);
        c.SetMove(1, 0);
        for (int i = 0; i < 4000 && w.Passages == 0; i++) c.StepOnce();
        c.StepOnce();
        c.SetMove(0, 0);
        for (int i = 0; i < 4000 && Gap(c, "loup_est") > 16; i++)
        {
            GroundVector p = c.Player().View.Position!.Value;
            c.SetMove(390 - p.X.Raw / 1e4, 128 - p.Z.Raw / 1e4);
            c.StepOnce();
        }
        c.SetMove(0, 0);
        c.StepOnce();
        Assert.False(w.Zone.Engine.View("loup_est").Engaged, "à 16 m, le loup est encore calme (partie déterministe)");
        Assert.InRange(Gap(c, "loup_est"), 12, 18);
        Assert.Null(c.TargetId);
        c.NextTarget();   // Tab
        Assert.Equal("loup_est", c.TargetId);
        for (int i = 0; i < 20; i++) c.StepOnce();
        if (!w.Zone.Engine.View("loup_est").Engaged) Assert.Equal("loup_est", c.TargetId);
    }

    [Fact]
    public void Rencontres_sans_ecrire_pendant_le_parcours()
    {
        // Trouvé pendant l'essai sur le PC (V3.00) : à chaque image d'un combat contre un sanglier, « Collection was modified » dans Unity
        // (Mono refuse toute écriture dans un dictionnaire dont on parcourt les clés ; .NET récent l'accepte pour une clé déjà là) : les
        // clés sont copiées avant le regroupement qui raccourcit les chemins.
        string zone = Core("EdS.World", "Zone.cs");
        Assert.Contains("return parent.Keys.ToList().GroupBy(Find, StringComparer.Ordinal)", zone, StringComparison.Ordinal);
        Assert.DoesNotContain("parent.Keys.GroupBy(", zone, StringComparison.Ordinal);
    }

    [Fact]
    public void Eau_et_ravins_textures()
    {
        // Défaut 18 : les surfaces d'eau faites par le code ont des coordonnées de texture (les rides du matériau s'y dessinent) ; le ravin a la
        // terre des chemins au lieu d'un gris uni.
        string cells = Script("Game", "CellStreamView.cs");
        Assert.Contains("AddMesh(root, \"Eau\", flat, flatTris, _water, false, StyleWorld.GroundUv(flat, StyleWorld.WaterUvMeters));", cells,
            StringComparison.Ordinal);
        Assert.Contains("AddMesh(root, \"Glace du lac\", flat, flatTris, _ice, false, StyleWorld.GroundUv(flat, StyleWorld.WaterUvMeters));", cells,
            StringComparison.Ordinal);
        Assert.Contains("AddMesh(root, \"Ravins\", flat, flatTris, _ravine, false, StyleWorld.GroundUv(flat, RavineUvMeters));", cells,
            StringComparison.Ordinal);
        Assert.Contains("_ravine.SetTexture(\"_BaseMap\", earth.RoadColor);", cells, StringComparison.Ordinal);
        Assert.Contains("mesh.uv = StyleWorld.GroundUv(vertices, StyleWorld.WaterUvMeters).ToArray();", Script("Game", "SpaceView.cs"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Grandes_forets_sous_la_fenetre()
    {
        // Défaut 17 : au nord-ouest de la plaine, la forêt des Loups profonde déborde sur la fenêtre de la zone ; ses arbres sous la fenêtre
        // sont ceux des cases (mêmes places), que la vue de la zone dessine en arbres détaillés à la place des arbres simplifiés.
        string path = Path.Combine(_folder, "sauvegarde.json");
        AdventureSession a = V11TestData.Adventure(path);
        AdventureMap whole = a.Map.Whole;
        RegionGrid grid = a.Map.Region!;
        var village = (-200.0, -160.0, 220.0, 260.0);
        Assert.False(CellDecor.ForestOverflows(whole, village));
        Assert.Empty(CellDecor.HoleTrees(whole, grid, village));
        var north = (-520.0, 120.0, -100.0, 540.0);   // plaine de l'ouest, au pied de la forêt des Loups profonde (z ≥ 282)
        Assert.True(CellDecor.ForestOverflows(whole, north));
        List<CellTree> under = CellDecor.HoleTrees(whole, grid, north);
        Assert.NotEmpty(under);
        Assert.All(under, t => Assert.True(CellDecor.InHole(t.X, t.Z, north)));
        // Les mêmes arbres que ceux des cases sous la fenêtre, ni plus ni moins.
        var fromCells = new List<CellTree>();
        for (int col = 0; col < grid.Columns; col++)
            for (int row = 0; row < grid.Rows; row++)
            {
                double x0 = grid.OriginX + col * RegionGrid.CellMeters, z0 = grid.OriginZ + row * RegionGrid.CellMeters;
                if (x0 + RegionGrid.CellMeters < north.Item1 || x0 > north.Item3 || z0 + RegionGrid.CellMeters < north.Item2 || z0 > north.Item4) continue;
                fromCells.AddRange(CellDecor.For(whole, grid, new RegionCell(col, row), north).Trees.Where(t => CellDecor.InHole(t.X, t.Z, north)));
            }
        Assert.Equal(fromCells.Select(t => (t.X, t.Z)).OrderBy(p => p), under.Select(t => (t.X, t.Z)).OrderBy(p => p));
        Assert.False(CellDecor.InHole(0, 0, null));
        // La zone en prend un sur trois, les plus proches du centre de la fenêtre, au plus 500 : un disque autour du centre, où les cases ne
        // posent plus rien ; au-delà, les arbres simplifiés des cases restent (pas de trou dans la forêt).
        (List<CellTree> kept, double radius) = CellDecor.ZoneForest(under, north, 3, 500);
        Assert.InRange(kept.Count, 1, 500);
        Assert.True(radius > 0);
        double cx = (north.Item1 + north.Item3) / 2, cz = (north.Item2 + north.Item4) / 2;
        Assert.All(kept, t => Assert.True(CellDecor.ZoneOwns(t.X, t.Z, north, radius)));
        Assert.Equal(kept.Count, CellDecor.ZoneForest(under.Where(t => CellDecor.ZoneOwns(t.X, t.Z, north, radius)).ToList(), north, 3, 500).Kept.Count);
        Assert.InRange(under.Count(t => CellDecor.ZoneOwns(t.X, t.Z, north, radius)), kept.Count * 2, kept.Count * 4 + 8);   // un sur trois environ
        Assert.Contains(under, t => !CellDecor.ZoneOwns(t.X, t.Z, north, radius));   // la forêt continue en arbres simplifiés au-delà
        Assert.Equal(kept.Select(t => (t.X, t.Z)), CellDecor.ZoneForest(under.AsEnumerable().Reverse().ToList(), north, 3, 500).Kept.Select(t => (t.X, t.Z)));
        (List<CellTree> all, double everywhere) = CellDecor.ZoneForest(under, north, 3, 100_000);
        Assert.True(double.IsPositiveInfinity(everywhere));
        Assert.True(all.Count > kept.Count);
        Assert.Equal((0, -1.0), (CellDecor.ZoneForest(under, north, 3, 0).Kept.Count, CellDecor.ZoneForest(under, north, 3, 0).Radius));
        Assert.False(CellDecor.ZoneOwns(cx, cz, north, -1));
        Assert.False(CellDecor.ZoneOwns(north.Item1 - 1, cz, north, double.PositiveInfinity));
        // Branchements : la zone les pose, donne son rayon aux cases, qui ne posent plus d'arbre simplifié dedans.
        string trees = Script("Game", "SpaceView.Trees.cs");
        Assert.Contains("List<CellTree> trees = CellDecor.HoleTrees(map.Whole, map.Region, hole);", trees, StringComparison.Ordinal);
        Assert.Contains("CellDecor.ZoneForest(trees, hole, RegionForestEvery, MaxRegionForestTrees);", trees, StringComparison.Ordinal);
        Assert.Contains("public const int MaxRegionForestTrees = 500;", trees, StringComparison.Ordinal);
        Assert.Contains("if (terrain) RegionForest(map);", Script("Game", "SpaceView.cs"), StringComparison.Ordinal);
        Assert.Contains("_space != null ? _space.RegionForestRadius : -1, warmCenter, warmBudgetMs, _space?.Key, cellsAside)", Script("Game", "ArenaView.cs"), StringComparison.Ordinal);
        Assert.Contains("if (CellDecor.ZoneOwns(t.X, t.Z, _hole, _zoneForest)) continue;", Script("Game", "CellStreamView.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void Touches_boussole_et_bulle()
    {
        // La touche M (AZERTY) ouvre la carte ; le menu de développement « Jeu en réseau » passe sur F10 en aventure.
        string game = Script("Game", "EdsGame.cs");
        Assert.Contains("public static bool NetworkMenuPressed(bool adventure) => adventure ? Input.GetKeyDown(KeyCode.F10) : MenuPressed;", game,
            StringComparison.Ordinal);
        Assert.Contains("if (Input.GetKeyDown(KeyCode.L) || Keys.MenuPressed || _touch.MapPressed) _screens.Toggle(AdventureScreens.Panel.Map);", game,
            StringComparison.Ordinal);
        IReadOnlyList<HelpKey> help = HelpKeys.Adventure("Vallons");
        Assert.Contains(help, k => k.Key == "L ou M" && k.Action == "Carte");
        Assert.Contains(help, k => k.Key == "F10" && k.Action == "Jeu en réseau");
        Assert.Contains("closeKey + \" : fermer.\"", Script("Game", "NetworkScreen.cs"), StringComparison.Ordinal);
        // La boussole suit la vue (la caméra), la flèche de la petite carte l'orientation du héros.
        string hud = Script("Game", "HudView.cs");
        Assert.Contains("double view = viewYaw ?? facingYaw;", hud, StringComparison.Ordinal);
        Assert.Contains("CompassPins(view, cx, cz);", hud, StringComparison.Ordinal);
        Assert.Contains("_hud.Adventure(a, AdventureEnemies(), facing, open, _touch.DrawerOpen, _camera.Yaw);", game, StringComparison.Ordinal);
    }
}
