using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EdS.Runtime;
using Xunit;

namespace EdS.Data.Tests;

/// <summary>
/// V3.01 (« Corrige tout le reste et test tout », Damien, 4 décembre 2026 ; et la portée de 10 m gardée) : lancement du jeu construit (35 s
/// d'une image à lire le catalogue, la zone d'un seul tenant), écran titre lent et sourd au clic, sauvegarde réécrite sous l'écran titre, berges
/// de la rivière.
/// </summary>
[Trait("Category", "Runtime")]
public sealed class V301ResteTests
{
    private static string Script(params string[] path) =>
        File.ReadAllText(Path.Combine(new[] { Lot93UnityPackageTests.Root, "unity", "Assets", "EdS" }.Concat(path).ToArray())).Replace("\r\n", "\n");

    [Fact]
    public void Berges_de_la_riviere()
    {
        // Un bras carré de 10 m : quatre bords, chacun avec sa bande, côté terre dehors et côté eau dedans.
        var square = new List<IReadOnlyList<(double X, double Z)>> { new[] { (0.0, 0.0), (10.0, 0.0), (10.0, 10.0), (0.0, 10.0) } };
        var banks = StyleRules.RiverBanks(square, 1.4, 0.25, 2);
        Assert.Equal(4, banks.Count);
        Assert.All(banks, strip => Assert.Equal(6, strip.Count));   // 10 m au pas de 2 m : six paires
        foreach (var strip in banks)
            foreach (var pair in strip)
            {
                Assert.True(StyleRules.InsideDistance(pair.Water.X, pair.Water.Z, square[0]) >= -1e-9, $"eau dedans (ou au bord, aux coins) : {pair.Water}");
                Assert.True(StyleRules.InsideDistance(pair.Land.X, pair.Land.Z, square[0]) < -1.3, $"terre dehors : {pair.Land}");
                double dx = pair.Land.X - pair.Water.X, dz = pair.Land.Z - pair.Water.Z;
                Assert.Equal(1.65, Math.Sqrt(dx * dx + dz * dz), 6);
            }
        Assert.Contains(banks.SelectMany(b => b), pair => Math.Abs(StyleRules.InsideDistance(pair.Water.X, pair.Water.Z, square[0]) - 0.25) < 1e-9);
        // Sens inverse des sommets : mêmes berges, côté terre toujours dehors.
        var reversed = new List<IReadOnlyList<(double X, double Z)>> { square[0].Reverse().ToList() };
        Assert.All(StyleRules.RiverBanks(reversed, 1.4, 0.25, 2).SelectMany(s => s),
            pair => Assert.True(StyleRules.InsideDistance(pair.Land.X, pair.Land.Z, square[0]) < -1.3));
        // Deux bras qui se touchent : pas de berge sur le bord commun (au milieu de l'eau).
        var two = new List<IReadOnlyList<(double X, double Z)>>
        {
            new[] { (0.0, 0.0), (10.0, 0.0), (10.0, 10.0), (0.0, 10.0) },
            new[] { (10.0, 0.0), (20.0, 0.0), (20.0, 10.0), (10.0, 10.0) },
        };
        Assert.DoesNotContain(StyleRules.RiverBanks(two, 1.4, 0.25, 2).SelectMany(s => s), pair => Math.Abs(pair.Water.X - 10) < 0.5 && pair.Water.Z > 0.5 && pair.Water.Z < 9.5);
        Assert.Empty(StyleRules.RiverBanks(new List<IReadOnlyList<(double X, double Z)>>(), 1.4, 0.25, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => StyleRules.RiverBanks(square, 0, 0.25, 2));
        // Branchements : posées avec le pont et les toits, sur le sol affiché, en terre mouillée.
        string view = Script("Game", "SpaceView.cs");
        Assert.Contains("RiverBanks(space);   // V3.01", view, StringComparison.Ordinal);
        Assert.Contains("StyleRules.RiverBanks(rivers, StyleWorld.BankWidth, StyleWorld.BankOverlap, StyleWorld.BankStep)", view, StringComparison.Ordinal);
        // Revue Codex de la PR #318 : la rivière continue sous le pont (pas de berge en travers), berges au niveau du sol, sous le tablier.
        Assert.Contains("rivers.Add(new List<(double X, double Z)> { (gx0, gz0), (gx1, gz0), (gx1, gz1), (gx0, gz1) });", view, StringComparison.Ordinal);
        Assert.True(view.IndexOf("rivers.Add(new List<(double X, double Z)>", StringComparison.Ordinal) < view.IndexOf("var banks = StyleRules.RiverBanks(", StringComparison.Ordinal));
        Assert.Contains("StyleWorld.GroundHeight(lx, lz) + lift", view, StringComparison.Ordinal);
        Assert.DoesNotContain("StyleWorld.StandHeight(lx, lz) + lift", view, StringComparison.Ordinal);
        // V3.29.1 : cette bande unie ne sert plus que sans la matière « EdS/Berge » ; la rive de ShoreLooks la remplace.
        Assert.Contains("if (rivers.Count == 0 || ShoreBanks()) return;", view, StringComparison.Ordinal);
        // Le raccord sous le pont : deux bras et la coupure entre eux, une seule rive de chaque côté, aucune en travers.
        var arms = new List<IReadOnlyList<(double X, double Z)>>
        {
            new List<(double X, double Z)> { (0, 0), (10, 0), (10, 20), (0, 20) },     // bras du sud
            new List<(double X, double Z)> { (0, 26), (10, 26), (10, 46), (0, 46) },   // bras du nord
            new List<(double X, double Z)> { (0, 20), (10, 20), (10, 26), (0, 26) },   // coupure sous le pont
        };
        static bool Across(List<((double X, double Z) Water, (double X, double Z) Land)> strip) =>
            strip.All(pair => Math.Abs(pair.Water.Z - pair.Land.Z) > 1.0 && (Math.Abs(pair.Water.Z - 20) < 0.5 || Math.Abs(pair.Water.Z - 26) < 0.5));
        Assert.Contains(StyleRules.RiverBanks(arms.Take(2).ToList(), 1.1, 0.2, 2), Across);   // sans le raccord : berges en travers
        var joined = StyleRules.RiverBanks(arms, 1.1, 0.2, 2);
        Assert.NotEmpty(joined);
        Assert.DoesNotContain(joined, Across);
        Assert.Contains("renderer.sharedMaterial = StyleWorld.RiverBank();", view, StringComparison.Ordinal);
    }

    [Fact]
    public void Lancement_sans_image_figee()
    {
        string game = Script("Game", "EdsGame.cs");
        // Le catalogue se lit en arrière-plan, avant les objets du jeu, pendant que les données et la partie se lisent.
        int begin = game.IndexOf("ResourceRequest catalog = StyleCatalog.BeginLoad();", StringComparison.Ordinal);
        int preload = game.IndexOf("problem == null ? StartPreload() : null;", StringComparison.Ordinal);
        int wait = game.IndexOf("while (catalog != null && !catalog.isDone) yield return null;", StringComparison.Ordinal);
        int objects = game.IndexOf("_camera = CameraRig.Create()", StringComparison.Ordinal);   // V3.03 (10/n) : un objet du jeu par image
        Assert.True(begin > 0 && begin < preload && preload < wait && wait < objects, "catalogue, partie, attente, objets");
        Assert.Contains("Resources.LoadAsync<StyleCatalog>(ResourceName)", Script("Game", "StyleCatalog.cs"), StringComparison.Ordinal);
        Assert.Contains("Application.backgroundLoadingPriority = UnityEngine.ThreadPriority.High;", Script("Game", "StyleCatalog.cs"), StringComparison.Ordinal);
        // La zone se construit par morceaux : le sol, puis chaque morceau du décor, une image entre deux.
        Assert.Contains("foreach (bool step in ShowAdventureSessionSteps(true)) yield return step;", game, StringComparison.Ordinal);
        Assert.Contains("foreach (bool step in _arena.PopulateSteps(_combat, _adventure.Map, false, warmCenter, warmBudget)) yield return step;", game, StringComparison.Ordinal);
        string arena = Script("Game", "ArenaView.cs");
        Assert.Contains("while (_space.Step()) yield return !_space.Waiting;", arena, StringComparison.Ordinal);   // V3.05 : false pendant une attente
        Assert.Contains("foreach (bool _ in PopulateSteps(combat, map, carry, warmCenter, warmBudgetMs)) { }", arena, StringComparison.Ordinal);
        string view = Script("Game", "SpaceView.cs");
        Assert.Contains("_dressing = Begin(space, map).GetEnumerator();", view, StringComparison.Ordinal);
        Assert.Contains("foreach (bool step in Dress(space, map, terrain, minX, minZ, maxX, maxZ)) yield return step;", view, StringComparison.Ordinal);
        int dress = view.IndexOf("private IEnumerable<bool> Dress(", StringComparison.Ordinal);
        Assert.True(dress > 0);
        Assert.True(view.Substring(dress).Split("yield return true;").Length - 1 >= 10, "un morceau par relevé de la zone");
        // L'étape s'écrit sous le logo.
        Assert.Contains("_title.Preparing = \"Chargement des images et des sons…\";", game, StringComparison.Ordinal);
    }

    [Fact]
    public void Ecran_titre_rapide_et_cliquable()
    {
        string title = Script("Game", "TitleView.cs");
        // La caméra du jeu ne dessine rien sous un écran titre opaque.
        Assert.Contains("public bool Covers => _pending && (_shown < 0f || TitleScreen.Opacity(_shown, _leaving) >= 1f);", title, StringComparison.Ordinal);
        string game = Script("Game", "EdsGame.cs");
        Assert.Contains("if (_camera != null) _camera.Cover(!warm && (_title.Covers || _changing != null));", game, StringComparison.Ordinal);   // V3.05 : aussi sous le chargement d'une zone ; V3.10 : sauf le rendu répété
        string rig = Script("Game", "CameraRig.cs");
        Assert.Contains("_camera.cullingMask = 0;", rig, StringComparison.Ordinal);
        Assert.Contains("else _camera.cullingMask = _maskBeforeCover;", rig, StringComparison.Ordinal);
        // Un clic court entre deux images arrive par l'IMGUI, une seule fois (pas s'il a déjà été vu par Input dans la même image).
        Assert.Contains("_title.OnGui();", game, StringComparison.Ordinal);
        Assert.True(game.IndexOf("_title.OnGui();", StringComparison.Ordinal) < game.IndexOf("bool locked = Overlay;", StringComparison.Ordinal));
        Assert.Contains("if (e.type == EventType.MouseDown && _inputDownFrame != Time.frameCount) _guiDown = true;", title, StringComparison.Ordinal);
        Assert.Contains("bool down = inputDown || _guiDown, up = inputUp || _guiUp;", title, StringComparison.Ordinal);
        // Relecture indépendante : rien n'est gardé de l'IMGUI tant que le menu n'a pas lu une première fois.
        Assert.Contains("if (e == null || e.button != 0 || !_pending || !_menuRead) return;", title, StringComparison.Ordinal);
        Assert.Contains("_guiDown = _guiUp = false;   // V3.01 : un clic de l'IMGUI d'avant le menu n'en est pas un", title, StringComparison.Ordinal);
    }

    [Fact]
    public void Pas_de_sauvegarde_sous_l_ecran_titre()
    {
        string game = Script("Game", "EdsGame.cs");
        Assert.Contains("if (_adventure == null || !_ready || _title.Pending) return;", game, StringComparison.Ordinal);
        // « Quitter l'aventure » sauve avant de rouvrir l'écran titre.
        int leave = game.IndexOf("LeaveAdventure();   // la partie est sauvegardée", StringComparison.Ordinal);
        Assert.True(leave > 0 && leave < game.IndexOf("StartCoroutine(ReopenAdventure(true));", leave, StringComparison.Ordinal));   // V3.06 : relue sur un fil de calcul
    }

    [Fact]
    public void Portee_de_calme_gardee_a_dix_metres()
    {
        // Décision de Damien du 4 décembre 2026 : « Pour le point 5 on garde 10M ».
        Assert.Equal(10.0, TargetKeeper.QuietRangeMeters);
        Assert.Contains("on garde 10", File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "docs", "FEUILLE_DE_ROUTE.md")), StringComparison.Ordinal);
    }

    [Fact]
    public void Auvent_efface_quand_la_vue_passe_au_dessus()
    {
        // Emprise 0..4 x 0..3. Segment qui la traverse (caméra au nord, joueur au sud) : 0.
        Assert.Equal(0.0, AwningRules.SegmentDistance(0, 4, 0, 3, 2, 8, 2, -9));
        // Segment en biais qui la traverse sans extrémité dedans.
        Assert.Equal(0.0, AwningRules.SegmentDistance(0, 4, 0, 3, -2, 5, 6, -2));
        // Segment parallèle à 2 m du bord est.
        Assert.Equal(2.0, AwningRules.SegmentDistance(0, 4, 0, 3, 6, 8, 6, -9), 9);
        // Segment loin d'un coin : distance au coin (4, 3).
        Assert.Equal(Math.Sqrt(8.0), AwningRules.SegmentDistance(0, 4, 0, 3, 7, 4, 5, 6), 9);
        // Segment réduit à un point dedans : 0 ; dehors : la distance au bord.
        Assert.Equal(0.0, AwningRules.SegmentDistance(0, 4, 0, 3, 1, 1, 1, 1));
        Assert.Equal(1.0, AwningRules.SegmentDistance(0, 4, 0, 3, 5, 1, 5, 1), 9);
        // Joueur loin (12 m), caméra à 3 m du toit : la vue qui passe au-dessus le cache ; à 1,2 m, il ne revient pas (hystérésis) ; à 2 m, si.
        Assert.False(AwningRules.ShouldHide(false, 12, 3, 3));
        Assert.True(AwningRules.ShouldHide(false, 12, 3, 0));
        Assert.True(AwningRules.ShouldHide(true, 12, 3, 1.2));
        Assert.False(AwningRules.ShouldHide(true, 12, 3, 2));
        Assert.False(AwningRules.ShouldHide(false, 12, 3, null));
        Assert.Throws<ArgumentOutOfRangeException>(() => AwningRules.ShouldHide(false, 12, 3, double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => AwningRules.SegmentDistance(0, 4, 0, 3, double.PositiveInfinity, 0, 0, 0));
        // Branchement dans le jeu.
        // Relecture indépendante : un décor dont la pose a été interrompue est fini avant d'être repris.
        string space = Script("Game", "SpaceView.cs");
        Assert.Contains("public void Reset()\n        {\n            Finish();", space, StringComparison.Ordinal);
        string markers = Script("Game", "WorldMarkers.cs");
        Assert.Contains("AwningRules.SegmentDistance(roof.Bounds.min.x, roof.Bounds.max.x, roof.Bounds.min.z, roof.Bounds.max.z, eye.x, eye.z, player.x, player.z)", markers, StringComparison.Ordinal);
    }
}
