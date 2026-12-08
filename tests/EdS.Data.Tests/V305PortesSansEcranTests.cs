using EdS.Domain.Space;
using EdS.Runtime;
using static EdS.Data.Tests.V228b2PassageTests;

namespace EdS.Data.Tests;

/// <summary>
/// V3.05 (8e partie) : portes sans écran. Le décor, les cases du sol et les repères d'une zone du dehors sont gardés de côté quand on passe
/// une porte (un seul de chaque, sauf sur téléphone), puis repris tels quels au retour ; l'écran noir vient dès l'image de la porte ; le
/// décor, les champs, les villageois, la 5e vague et les créatures se posent par morceaux. Scripts Unity : vérifié dans leurs sources.
/// </summary>
[Trait("Category", "Runtime")]
public sealed class V305PortesSansEcranTests
{
    private static string Game(string file) =>
        File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", file)).Replace("\r\n", "\n");

    private static string Between(string text, string from, string to)
    {
        int start = text.IndexOf(from, StringComparison.Ordinal);
        Assert.True(start >= 0, from);
        int end = text.IndexOf(to, start + from.Length, StringComparison.Ordinal);
        Assert.True(end > start, to);
        return text.Substring(start, end - start);
    }

    [Fact]
    public void Le_decor_du_dehors_est_garde_de_cote_et_repris_avec_la_meme_cle()
    {
        string arena = Game("ArenaView.cs");
        Assert.Contains("public static bool KeepAside => DeviceQuality.Tier != DeviceTier.Phone;", arena, StringComparison.Ordinal);
        string populate = Between(arena, "public IEnumerable<bool> PopulateSteps(", "CellStreamView.UseSteps(");
        Assert.Contains("SpaceView kept = _aside != null && key != null && _aside.Key == key ? _aside : null;", populate, StringComparison.Ordinal);
        // Le décor quitté est mis de côté (il rend ce qu'il partage) avant que celui de l'arrivée reprenne le sien.
        int stash = populate.IndexOf("_aside.Stash();", StringComparison.Ordinal);
        int unstash = populate.IndexOf("_space.Unstash();", StringComparison.Ordinal);
        Assert.True(stash > 0 && unstash > stash);
        Assert.Contains("if (KeepAside && _space.Stashable)", populate, StringComparison.Ordinal);
        // Relecture indépendante de la PR #329 : le relief de l'arrivée, remis à plat par la destruction du décor quitté, est reposé.
        int saved = populate.IndexOf("var arrivalRelief = StyleWorld.ReliefState;", StringComparison.Ordinal);
        int restored = populate.IndexOf("StyleWorld.RestoreRelief(arrivalRelief);", StringComparison.Ordinal);
        Assert.True(saved > 0 && saved < populate.IndexOf("_space.Destroy();", StringComparison.Ordinal) && restored > saved && restored < unstash);
        Assert.Contains("_aside?.Destroy(false);", arena, StringComparison.Ordinal);
        string view = Game("SpaceView.cs");
        Assert.Contains("public bool Stashable => !_indoor && !_cave && BuildDone;", view, StringComparison.Ordinal);
        string stashBody = Between(view, "public void Stash()", "public void Unstash()");
        Assert.Contains("if (_envers) StyleWorld.SetEnvers(false);", stashBody, StringComparison.Ordinal);
        Assert.Contains("StyleWorld.ForgetProbe(_reflections);", stashBody, StringComparison.Ordinal);
        Assert.Contains("Conceal(true);", stashBody, StringComparison.Ordinal);
        Assert.Contains("_reflections.enabled = false;", stashBody, StringComparison.Ordinal);
        Assert.DoesNotContain("SetRelief", stashBody, StringComparison.Ordinal);   // la zone d'arrivée a déjà posé son relief
        Assert.Contains("if (_reflections != null) StyleWorld.UseProbe(_reflections);", view, StringComparison.Ordinal);
    }

    [Fact]
    public void Les_cases_du_sol_et_les_reperes_du_dehors_aussi()
    {
        string cells = Game("CellStreamView.cs");
        Assert.Contains("string decorKey = null, bool keepAside = false)", cells, StringComparison.Ordinal);
        Assert.Contains("cellsAside = true;   // ses cases du sol aussi", Game("ArenaView.cs"), StringComparison.Ordinal);
        Assert.Contains("_aside._concealment.Hide(_aside._root);", cells, StringComparison.Ordinal);   // racine active : rien à refaire au retour
        Assert.Contains("reuse._concealment.Show();", cells, StringComparison.Ordinal);
        Assert.Contains("else if (_aside != null && _aside._key == key && _aside._root != null)", cells, StringComparison.Ordinal);
        string markers = Game("WorldMarkers.cs");
        string signature = Between(markers, "public static string SignatureOf(AdventureSession adventure)", "public string Signature");
        foreach (string part in new[] { "adventure.CurrentZone", "adventure.Indoors", "Time.Day", "RegionMap?.ReliefSignature", "NpcStage()", "Nodes()",
                     "SafePoints()", "Workshops()", "Doors()", "ShopSigns()", "WaySigns()" })
            Assert.Contains(part, signature, StringComparison.Ordinal);
        string resume = Between(markers, "public void Resume(AdventureSession adventure)", "public void Destroy()");
        Assert.Contains("m.Body.transform.position = new Vector3(", resume, StringComparison.Ordinal);   // à sa place du moment, sans marcher
        Assert.Contains("Sync(adventure);", resume, StringComparison.Ordinal);
        string game = Game("EdsGame.cs");
        Assert.Contains("WorldMarkers kept = _markersAside != null && _markersAside.Signature == signature ? _markersAside : null;", game, StringComparison.Ordinal);
        Assert.Contains("if (ArenaView.KeepAside && _markersOutdoors)", game, StringComparison.Ordinal);
        Assert.Contains("_markers.Resume(_adventure);", game, StringComparison.Ordinal);
        Assert.Contains("_markersOutdoors = !_adventure.Indoors && !_adventure.Map.Underground;", game, StringComparison.Ordinal);
        // Les cases du sol gardées sont reconnues par la clé du décor (la signature de la carte suit les places des PNJ).
        Assert.Contains("string key = KeyOf(decorKey ?? map.Signature, map.Envers, covered, zoneForest, profile, relief);", cells, StringComparison.Ordinal);
        Assert.Contains("_space != null ? _space.RegionForestRadius : -1, warmCenter, warmBudgetMs, _space?.Key, cellsAside))", Game("ArenaView.cs"), StringComparison.Ordinal);
        Assert.Contains("while (!view._terrain.FarReady && total.Elapsed.TotalMilliseconds < budget)", cells, StringComparison.Ordinal);
        // Aventure quittée ou nouvelle partie : rien de gardé de côté.
        Assert.Contains("_arena?.DropAside();", game, StringComparison.Ordinal);
        Assert.True(game.Split("DropMarkersAside();").Length - 1 >= 3);
    }

    [Fact]
    public void Le_decor_du_dehors_derriere_une_porte_se_construit_cache_en_approchant()
    {
        string prep = Game("ArrivalPrep.cs");
        Assert.Contains("(Door.StartsWith(WindowPrefix, StringComparison.Ordinal) || !_map.Indoor)", prep, StringComparison.Ordinal);
        // Un dessous aussi : il ne pose son monde de grotte qu'une fois montré.
        Assert.Contains("if (!Concealed) StyleWorld.SetCave(true);", Game("SpaceView.Cave.cs"), StringComparison.Ordinal);
        Assert.Contains("if (_cave) StyleWorld.SetCave(true);", Game("SpaceView.cs"), StringComparison.Ordinal);
        string arena = Game("ArenaView.cs");
        string populate = Between(arena, "public IEnumerable<bool> PopulateSteps(", "CellStreamView.UseSteps(");
        Assert.Contains("SpaceView hidden = kept == null && _next != null && key != null && _next.Key == key ? _next : null;", populate, StringComparison.Ordinal);
        Assert.Contains("else DropNext();", populate, StringComparison.Ordinal);
        int finish = populate.IndexOf("StyleWorld.RestoreRelief(hiddenRelief);", StringComparison.Ordinal);
        Assert.True(finish > 0 && populate.IndexOf("_space.Reassert();", finish, StringComparison.Ordinal) > finish);
        string game = Game("EdsGame.cs");
        Assert.Contains("bool decorBusy = _changing != null || _buildWait >= 0 || _loading.Active || InFight();", game, StringComparison.Ordinal);
        Assert.Contains("&& !_arena.NextBuilding", game, StringComparison.Ordinal);
        Assert.DoesNotContain("_arena.DropNext();   // V3.05 (7e partie) : le décor caché d'une fenêtre voisine ne vaut plus dans une autre zone", game,
            StringComparison.Ordinal);
    }

    [Fact]
    public void L_ecran_noir_vient_des_l_image_de_la_porte()
    {
        string game = Game("EdsGame.cs");
        string after = Between(game, "a.Advance(Time.deltaTime);", "foreach (CombatFeedback feedback in _combat.DrainFeedback())");
        Assert.Contains("if (a.Opened != _shownSession)\n                {\n                    ChangeSession(a);\n                    return;\n                }", after,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Rien_ne_tourne_pendant_l_attente_de_la_construction_et_le_voyage_passe_sous_l_ecran_noir()
    {
        string game = Game("EdsGame.cs");
        string top = Between(game, "if (a.Opened != _shownSession)\n            {\n                ChangeSession(a);", "FollowRebind(a);");   // V3.09 : else { FollowRebind(a); … }
        Assert.Contains("if (_buildWait >= 0)", top, StringComparison.Ordinal);
        Assert.Contains("_book.TakeTravel() is TravelDestination chosenTravel", game, StringComparison.Ordinal);
        Assert.Contains("if (a.Travel(later.Zone, later.SafePoint) != TravelRefusal.None || a.Opened == _shownSession) _loading.EndHold();", game, StringComparison.Ordinal);
        Assert.DoesNotContain("_session.Travel(d.Zone, d.SafePoint)", Game("AdventureBook.Travel.cs"), StringComparison.Ordinal);
        Assert.Contains("if (_travelBy != null) _travelBy(next);", Game("DoorTrial.cs"), StringComparison.Ordinal);
        Assert.Contains("if (_reliefKey == map.ReliefSignature) return;", Game("StyleWorld.cs"), StringComparison.Ordinal);
        Assert.Contains("foreach (bool step in Cave(space, map)) yield return step;", Game("SpaceView.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void Le_decor_les_champs_les_villageois_la_5e_vague_et_les_creatures_par_morceaux()
    {
        string view = Game("SpaceView.cs");
        Assert.Contains("_dressing = Begin(space, map).GetEnumerator();", view, StringComparison.Ordinal);
        string ctor = Between(view, "public SpaceView(CombatSpace space, Transform parent, AdventureMap map = null)", "private IEnumerable<bool> Begin(");
        Assert.DoesNotContain("WindowFields", ctor, StringComparison.Ordinal);   // le constructeur ne fait plus que la racine
        Assert.Contains("foreach (bool step in FieldsSteps()) yield return step;", view, StringComparison.Ordinal);
        Assert.Contains("foreach (bool step in VillagersSteps(map)) yield return step;", view, StringComparison.Ordinal);
        Assert.Contains("foreach (bool part in Wave5Decor(adventure, byDay, catalog)) yield return part;", Game("WorldMarkers.cs"), StringComparison.Ordinal);
        Assert.Contains("FrameProbe.Lap(\"zone : corps et créatures (morceau)\");", Game("ArenaView.cs"), StringComparison.Ordinal);
        // Chaque animation d'une créature se prépare dans son morceau (pas toutes à la fin de l'image).
        Assert.Contains("foreach (Animator animator in body.GetComponentsInChildren<Animator>()) animator.Update(0f);", Game("ArenaView.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void Les_formes_les_places_et_les_murets_se_calculent_sur_un_fil_de_calcul()
    {
        string view = Game("SpaceView.cs");
        Assert.Contains("System.Threading.Tasks.Task.Run(() => (ShapesOf(space), new SpotGrid(Spots(space))))", view, StringComparison.Ordinal);
        Assert.Contains("FrameProbe.Wait(\"formes et places\");", view, StringComparison.Ordinal);
        // Murets : lancés avant la boucle des obstacles, sur le sol figé du moment ; la boucle attend sans bloquer l'image.
        string dress = Between(view, "private IEnumerable<bool> Dress(", "OpenGates(space, map);");
        Assert.Contains("StartWalls(space);", dress, StringComparison.Ordinal);
        Assert.Contains("FrameProbe.Wait(\"muret\");", dress, StringComparison.Ordinal);
        Assert.Contains("StyleWorld.HasRelief ? StyleWorld.StandHeightNow() : null", view, StringComparison.Ordinal);
        // Le calcul (sans Unity) et l'objet (fil du jeu) sont séparés ; un drapé direct passe par les deux mêmes étapes.
        string draped = Between(view, "private GameObject DrapedShape(", "private sealed class Draped");
        Assert.Contains("return DrapedObject(name, data, material, out low, out high);", draped, StringComparison.Ordinal);
        string drape = Between(view, "private static Draped Drape(", "private GameObject DrapedObject(");
        Assert.DoesNotContain("new Mesh", drape, StringComparison.Ordinal);
        Assert.DoesNotContain("StyleWorld.", drape, StringComparison.Ordinal);
        // Relecture indépendante de la PR #329 : fin forcée attendue, échec refait sur le fil du jeu.
        Assert.Contains("while (!shapesAndSpots.IsCompleted && !_finishing)", view, StringComparison.Ordinal);
        Assert.Contains("? shapesAndSpots.Result : (ShapesOf(space), new SpotGrid(Spots(space)))", view, StringComparison.Ordinal);
    }

    [Fact]
    public void Un_decor_cache_ne_s_anime_pas_et_un_voyage_demande_ne_survit_pas_a_l_aventure()
    {
        string conceal = Between(Game("SpaceView.cs"), "public void Conceal(bool still = false)", "public void Reveal()");
        Assert.Contains("_concealment.Hide(_root, still);", conceal, StringComparison.Ordinal);
        // Gardé de côté : animations sans calcul ; construit caché : elles tournent, prêtes quand il est montré.
        Assert.Contains("Conceal(true);   // le relief reste", Game("SpaceView.cs"), StringComparison.Ordinal);
        string hidden = Between(Game("SpaceView.cs"), "public sealed class Concealment", "public void Show()");
        // Animations sans calcul, jamais désactivées (réactivées, elles se refont) ; sons coupés, particules en pause.
        Assert.Contains("a.cullingMode = AnimatorCullingMode.CullCompletely;", hidden, StringComparison.Ordinal);
        Assert.Contains("a.cullingType = AnimationCullingType.BasedOnRenderers;", hidden, StringComparison.Ordinal);
        Assert.Contains("foreach (AudioSource a in root.GetComponentsInChildren<AudioSource>(true)) Switch(a);", hidden, StringComparison.Ordinal);
        Assert.Contains("p.Pause(false);", hidden, StringComparison.Ordinal);
        Assert.DoesNotContain("SetActive", hidden, StringComparison.Ordinal);
        // Les repères gardés de côté aussi : racine active.
        string markers = Game("WorldMarkers.cs");
        Assert.Contains("_concealment.Hide(_root);", Between(markers, "public void Hide()", "public void Resume("), StringComparison.Ordinal);
        Assert.DoesNotContain("_root.SetActive(", Between(markers, "public void Hide()", "public void Destroy()"), StringComparison.Ordinal);
        string game = Game("EdsGame.cs");
        string leave = Between(game, "private void LeaveAdventure()", "_knownMaps.Clear();");
        Assert.Contains("_travelLater = null;", leave, StringComparison.Ordinal);
        Assert.Contains("|| a.Opened == _shownSession) _loading.EndHold();", game, StringComparison.Ordinal);
        // Les cases du sol d'un décor préparé derrière une porte : autour de l'arrivée.
        Assert.Contains("Vector2 at = _nextCenter ?? new Vector2(_player.transform.position.x, _player.transform.position.z);", Game("ArenaView.cs"), StringComparison.Ordinal);
        Assert.Contains("adventure.ArrivalPoint(door) is (double X, double Z) at", Game("ArrivalPrep.cs"), StringComparison.Ordinal);
        Assert.Contains(".Append('|').Append(adventure.RegionMap?.ReliefSignature);", Game("WorldMarkers.cs"), StringComparison.Ordinal);
    }
}

/// <summary>V3.05 (8e partie) : le relief affiché n'est pas recalculé quand seuls les PNJ ont bougé (places dégagées de la carte).</summary>
[Trait("Category", "Runtime")]
public sealed class V305ReliefSignatureTests
{
    private static AdventureMap Map(IEnumerable<(double X, double Z)> clearings, IEnumerable<MapPlace>? places = null,
        IEnumerable<(double X, double Z)>? reliefClearings = null) =>
        new AdventureMap(new CombatSpace(At(0, 0), At(200, 200), new[] { new SpaceObstacle("maison1", new[] { At(10, 10), At(20, 10), At(20, 20), At(10, 20) }) }),
            places ?? Array.Empty<MapPlace>(), new[] { new StyleRoad("rue", new[] { (0.0, 100.0), (200.0, 100.0) }, 4, false) }, clearings,
            reliefClearings: reliefClearings ?? new[] { (30.0, 30.0) });

    [Fact]
    public void Des_places_degagees_de_l_heure_differentes_ne_changent_pas_l_empreinte_du_relief()
    {
        AdventureMap a = Map(new[] { (50.0, 50.0) }), b = Map(new[] { (60.0, 70.0) });
        Assert.NotEqual(a.Signature, b.Signature);   // la carte peinte, elle, suit les places dégagées
        Assert.Equal(a.ReliefSignature, b.ReliefSignature);
        // Un lieu (il compte pour le relief : places calmes) change l'empreinte.
        AdventureMap c = Map(new[] { (50.0, 50.0) }, new[] { new MapPlace("place_du_village", "Place", 40, 40, 80, 80) });
        Assert.NotEqual(a.ReliefSignature, c.ReliefSignature);
        // Relecture indépendante de la PR #329 : les places dégagées du relief, elles, changent l'empreinte (même empreinte, même relief).
        AdventureMap d = Map(new[] { (50.0, 50.0) }, reliefClearings: new[] { (90.0, 30.0) });
        Assert.NotEqual(a.ReliefSignature, d.ReliefSignature);
    }

    [Fact]
    public void Le_relief_s_aplanit_aux_places_du_relief_et_pas_a_celles_de_l_heure()
    {
        ReliefSettings settings = new ReliefSettings();
        AdventureMap a = Map(new[] { (150.0, 150.0) }), b = Map(new[] { (160.0, 40.0) });
        GroundRelief ra = GroundRelief.Reference(a, settings), rb = GroundRelief.Reference(b, settings);
        foreach ((double x, double z) in new[] { (30.0, 30.0), (150.0, 150.0), (160.0, 40.0), (75.0, 120.0) })
            Assert.Equal(ra.Height(x, z), rb.Height(x, z));
        // Sans places du relief données : celles de la carte, comme avant.
        var plain = new AdventureMap(a.Space, a.Places, a.Roads, a.Clearings);
        Assert.Equal(plain.Clearings, plain.ReliefClearings);
    }
}
