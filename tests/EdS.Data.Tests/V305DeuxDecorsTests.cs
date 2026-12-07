namespace EdS.Data.Tests;

/// <summary>
/// V3.05 (7e partie) : deux décors à la fois. Le décor de la fenêtre voisine se construit caché pendant que le personnage marche vers elle,
/// sans toucher au décor montré (tablier du pont, relief, Envers), puis le remplace au passage. Scripts Unity : vérifié dans leurs sources.
/// </summary>
[Trait("Category", "Runtime")]
public sealed class V305DeuxDecorsTests
{
    private static string Game(string file) =>
        File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", file));

    [Fact]
    public void Un_decor_cache_jete_ne_touche_pas_au_decor_montre()
    {
        string view = Game("SpaceView.cs");
        int destroy = view.IndexOf("public void Destroy(bool shared)", StringComparison.Ordinal);
        Assert.True(destroy > 0);
        string body = view.Substring(destroy, Math.Min(4000, view.Length - destroy));
        // Le tablier, le relief et les mondes ne sont remis à zéro que pour le décor montré ; l'Envers non plus.
        int shared = body.IndexOf("if (shared)", StringComparison.Ordinal);
        Assert.True(shared > 0);
        Assert.True(body.IndexOf("StyleWorld.Deck(0f, 0f, 0f, 0f, 0f);", StringComparison.Ordinal) > shared);
        Assert.True(body.IndexOf("StyleWorld.SetRelief(null);", StringComparison.Ordinal) > shared);
        Assert.True(body.IndexOf("else _envers = false;", StringComparison.Ordinal) < body.IndexOf("ReleaseEnvers();", StringComparison.Ordinal));
        Assert.Contains("public void Destroy() => Destroy(true);", view, StringComparison.Ordinal);
        Assert.Contains("_next?.Destroy(false);", Game("ArenaView.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void Au_passage_le_decor_cache_prend_la_place_avec_le_relief_le_pont_et_l_Envers()
    {
        string arena = Game("ArenaView.cs");
        int promote = arena.IndexOf("public bool PromoteNext(AdventureMap map)", StringComparison.Ordinal);
        string body = arena.Substring(promote, 1500);
        string[] order =
        {
            "StyleWorld.RestoreRelief(_nextRelief);", "_next.Finish();", "var relief = StyleWorld.ReliefState;", "_space?.Destroy();", "_space = _next;",
            "StyleWorld.RestoreRelief(relief);", "_space.Reveal();", "_space.Reassert();", "_areaSight = CombatDisplay.SightObstacles(decor);",
        };
        int at = 0;
        foreach (string step in order)
        {
            int next = body.IndexOf(step, at, StringComparison.Ordinal);
            Assert.True(next >= 0, step);
            at = next;
        }
        Assert.Contains("_next.Key != SpaceView.KeyOf(decor, map)", body, StringComparison.Ordinal);
        string view = Game("SpaceView.cs");
        Assert.Contains("StyleWorld.Deck(_deck.X0, _deck.Z0, _deck.X1, _deck.Z1, _deck.Rise);", view, StringComparison.Ordinal);
        Assert.Contains("if (_envers) StyleWorld.SetEnvers(true);", view, StringComparison.Ordinal);
        // Le décor gardé (même clé) n'est pas refait par Populate.
        Assert.Contains("if (_space != null && decor != null && _space.Key == SpaceView.KeyOf(decor, map)) _space.Reset();", arena, StringComparison.Ordinal);
    }

    [Fact]
    public void Le_jeu_construit_le_decor_cache_par_petits_morceaux_et_le_reprend_en_marchant()
    {
        string game = Game("EdsGame.cs");
        Assert.Contains("if (!decorBusy && _arrival.TakeReadyWindow(_adventure, out Vector2? center) is AdventureMap window) _arena.PrepareNext(window, center);", game, StringComparison.Ordinal);
        // Revue Codex de la PR #328 : fenêtre prête rendue seulement dans sa zone et sa session, gardée quand la préparation suivante commence.
        string prep = Game("ArrivalPrep.cs");
        Assert.Contains("adventure.CurrentZone != _readyZone || adventure.Opened != _readyOpened", prep, StringComparison.Ordinal);
        int drop = prep.IndexOf("private void Drop()", StringComparison.Ordinal);
        Assert.DoesNotContain("_readyWindow = null;", prep.Substring(drop, prep.IndexOf("private void Start(", drop, StringComparison.Ordinal) - drop), StringComparison.Ordinal);
        // Et le relief du décor caché ne vaut que pendant sa construction et une fois montré.
        string arena = Game("ArenaView.cs");
        Assert.Equal(3, CountOf(arena, "StyleWorld.RestoreRelief(_nextRelief);"));
        Assert.Contains("_arena.StepNext(NextDecorBudgetMs, !decorBusy);", game, StringComparison.Ordinal);
        Assert.Equal(2, CountOf(game, "PromoteNext("));
        // Essai du 7 décembre 2026 : la carte lue avant la comparaison (MapChanges n'est compté qu'à la lecture de la carte).
        int read = game.IndexOf("AdventureMap windowMap = a.Map;", StringComparison.Ordinal);
        int compare = game.IndexOf("bool windowChanged = a.MapChanges != _shownMapChanges;", StringComparison.Ordinal);
        Assert.True(read >= 0 && compare > read);
        Assert.Contains("bool promotedNext = windowChanged && _arena.PromoteNext(windowMap);", game, StringComparison.Ordinal);
        Assert.Contains("Décor caché de la fenêtre voisine prêt : ", Game("ArenaView.cs"), StringComparison.Ordinal);
        // Les cases du sol de la fenêtre voisine aussi, préparées en marchant, reprises au passage, jetées avec le décor caché.
        string cells = Game("CellStreamView.cs");
        Assert.Contains("CellStreamView.StepNext(_nextMap, _next.Covered, _next.RegionForestRadius,", Game("ArenaView.cs"), StringComparison.Ordinal);
        Assert.Contains("CellStreamView.DropNext();   // ses cases du sol aussi", Game("ArenaView.cs"), StringComparison.Ordinal);
        Assert.Contains("if (_next != null && _next._key == key)", cells, StringComparison.Ordinal);
        // V3.05 (8e partie) : racine active, rien de montré (réactivée, elle refaisait chaque case : 0,8 s d'une image au village).
        Assert.Contains("view._concealment.Hide(view._root);", cells, StringComparison.Ordinal);
        Assert.DoesNotContain("_next._root.SetActive(false);", cells, StringComparison.Ordinal);
        Assert.Contains("while (!view._terrain.FarReady && total.Elapsed.TotalMilliseconds < budget)", cells, StringComparison.Ordinal);
        // V3.05 (8e partie) : au changement de zone, le décor caché est repris s'il est celui de l'arrivée, sinon jeté (PopulateSteps).
        Assert.Contains("else DropNext();", Game("ArenaView.cs"), StringComparison.Ordinal);
        Assert.Contains("_arena?.DropNext();", game, StringComparison.Ordinal);
        Assert.Contains("_next = new SpaceView(decor, _root.transform, map) { SliceMs = NextSliceMs };", Game("ArenaView.cs"), StringComparison.Ordinal);
        // Relecture indépendante de la PR #328 : racine active (bornes justes), rien de dessiné ni d'allumé, rien de partagé posé.
        Assert.Contains("_next.Conceal();   // relecture indépendante de la PR #328", Game("ArenaView.cs"), StringComparison.Ordinal);
        Assert.Contains("_next.Conceal();   // ce que ces morceaux ont posé", Game("ArenaView.cs"), StringComparison.Ordinal);
        string view = Game("SpaceView.cs");
        Assert.Contains("r.forceRenderingOff = true;", view, StringComparison.Ordinal);
        Assert.Contains("foreach (Light l in root.GetComponentsInChildren<Light>(true)) Switch(l);", view, StringComparison.Ordinal);   // V3.05 (8e partie) : Concealment
        Assert.Contains("t.drawHeightmap = false;", view, StringComparison.Ordinal);
        Assert.Equal(2, CountOf(view, "if (!Concealed) StyleWorld.Deck(x0, z0, x1, z1, BridgeRise);"));
        Assert.Contains("if (Concealed) _reflectLater = (center, size);", view, StringComparison.Ordinal);
        Assert.Contains("if (!Concealed) StyleWorld.SetEnvers(true);", Game("SpaceView.Envers.cs"), StringComparison.Ordinal);
        Assert.DoesNotContain("_root.SetActive(", view, StringComparison.Ordinal);
    }

    private static int CountOf(string text, string part)
    {
        int count = 0;
        for (int i = text.IndexOf(part, StringComparison.Ordinal); i >= 0; i = text.IndexOf(part, i + 1, StringComparison.Ordinal)) count++;
        return count;
    }
}
