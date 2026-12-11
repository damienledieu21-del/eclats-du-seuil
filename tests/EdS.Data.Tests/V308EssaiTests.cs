namespace EdS.Data.Tests;

/// <summary>
/// V3.08 : corrections de l'essai joué du 8 décembre 2026, soir (jeu construit, PC de Damien). Scripts Unity : vérifiés dans leurs sources.
/// </summary>
[Trait("Category", "World")]
public sealed class V308EssaiTests
{
    private static string Root => Lot93UnityPackageTests.Root;

    private static string Game(string file) => File.ReadAllText(Path.Combine(Root, "unity", "Assets", "EdS", "Game", file));

    [Fact]
    public void Nouvelle_partie_ouverte_par_morceaux_derriere_l_ecran_titre_plein()
    {
        string game = Game("EdsGame.cs");
        // Défaut 2 : plus d'ouverture d'un bloc (2,5 s figées) ; la partie lue sur un fil de calcul puis ouverte par morceaux.
        Assert.DoesNotContain("if (BackupSave()) StartAdventure();", game);
        int choice = game.IndexOf("_title.TakeChoice() == TitleAction.NewGame", StringComparison.Ordinal);
        int reopen = game.IndexOf("StartCoroutine(ReopenAdventure());", choice, StringComparison.Ordinal);
        Assert.True(choice > 0 && reopen > choice && reopen - choice < 1200);
        Assert.Contains("_ready = false;", game.Substring(choice, reopen - choice));
        // L'écran titre reste plein : son fondu de sortie n'avance que la partie prête.
        string title = Game("TitleView.cs");
        Assert.Contains("if (canShow) _leaving += unscaledDelta;", title);
    }

    [Fact]
    public void Un_filon_de_fer_au_pied_du_moulin_pour_la_quete()
    {
        // Défaut 1, choix de Damien (B) : la carrière reste au niveau 6 ; un filon de fer côté village, dans le lieu du moulin (niveau 1).
        using var crafting = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "data", "v0", "world", "crafting.json")));
        var node = crafting.RootElement.GetProperty("data").GetProperty("nodes").EnumerateArray().Single(n => n.GetProperty("id").GetString() == "filon_moulin");
        Assert.Equal("item.minerai_de_fer", node.GetProperty("item").GetString());
        // V3.14.6 : le moulin déplacé vers la rivière (sa roue dans le courant). V3.14.7 (essai en jeu du 11 décembre 2026) : sa porte passe
        // sur la façade sud, les places d'Odile à l'ouest de la grand-rue ; le filon va au pied de son mur ouest, côté chemin du moulin.
        (double X, double Z) ore = (-3.0, 9.0);
        Assert.Equal(ore, (node.GetProperty("position")[0].GetDouble(), node.GetProperty("position")[1].GetDouble()));
        Assert.Equal(20000, node.GetProperty("respawnMs").GetInt32());
        double From((double X, double Z) p) => Math.Sqrt((ore.X - p.X) * (ore.X - p.X) + (ore.Z - p.Z) * (ore.Z - p.Z));
        (double X, double Z) At(System.Text.Json.JsonElement position) => (position[0].GetDouble(), position[1].GetDouble());
        using var zone = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "data", "v0", "world", "zones", "vallons.json")));
        var places = zone.RootElement.GetProperty("data").GetProperty("places").EnumerateArray().ToDictionary(p => p.GetProperty("id").GetString()!);
        Assert.Equal(6, places["carriere"].GetProperty("minLevel").GetInt32());   // inchangé
        Assert.Equal(6, places["ruines"].GetProperty("minLevel").GetInt32());
        var moulin = places["moulin"];
        Assert.True(ore.X >= moulin.GetProperty("min")[0].GetDouble() && ore.X <= moulin.GetProperty("max")[0].GetDouble()
            && ore.Z >= moulin.GetProperty("min")[1].GetDouble() && ore.Z <= moulin.GetProperty("max")[1].GetDouble());
        Assert.Equal(1, moulin.GetProperty("minLevel").GetInt32());
        // Loin de la porte du moulin et des places d'Odile (jour, rivière, abri, maison, nuit ; lues dans les données) : F n'y récolte pas
        // à la place de parler ou d'entrer.
        var near = new List<(double X, double Z)>
        {
            At(zone.RootElement.GetProperty("data").GetProperty("doors").EnumerateArray().Single(d => d.GetProperty("id").GetString() == "porte_moulin_interieur").GetProperty("position")),
            At(zone.RootElement.GetProperty("data").GetProperty("nightSpots").EnumerateArray().Single(s => s.GetProperty("npc").GetString() == "npc.odile").GetProperty("position")),
        };
        Assert.Equal((2.0, 5.2), near[0]);
        using var story = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "data", "v0", "world", "story.json")));
        var odile = story.RootElement.GetProperty("data").GetProperty("npcs").EnumerateArray().Single(n => n.GetProperty("id").GetString() == "npc.odile");
        near.Add(At(odile.GetProperty("position")));
        foreach (var step in odile.GetProperty("schedule").EnumerateArray().Where(s => !s.TryGetProperty("zone", out _)))
        {
            near.Add(At(step.GetProperty("position")));
            if (step.TryGetProperty("rain", out var rain)) near.Add(At(rain.GetProperty("position")));
        }
        Assert.Contains((-8.0, 3.0), near);
        Assert.Contains((2.6, 1.0), near);
        Assert.Equal(7, near.Count);   // porte, nuit, place de départ, et les quatre places de sa journée dehors (moulin, rivière, abri, maison)
        foreach (var p in near) Assert.True(From(p) > 5, $"filon du moulin à {From(p):0.00} m de ({p.X} ; {p.Z})");
        // Loin du loup du moulin (aggro 7 m) : à 8,5 m au moins de sa place.
        using var vallons = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "scenarios", "zones", "vallons.json")));
        var wolf = vallons.RootElement.GetProperty("data").GetProperty("combatants").EnumerateArray().Single(c => c.GetProperty("id").GetString() == "loup1");
        Assert.True(From(At(wolf.GetProperty("position"))) >= 8.5);
        Assert.Equal("C_RE_MI_D01", EdS.Runtime.LotCModels.ForNode("filon_moulin"));
        // Hors de tout obstacle des Vallons (le moulin : x à partir de −0,5), à au moins 1,5 m de chacun.
        foreach (var o in vallons.RootElement.GetProperty("data").GetProperty("space").GetProperty("obstacles").EnumerateArray())
        {
            double[] xs = o.GetProperty("points").EnumerateArray().Select(p => p[0].GetDouble()).ToArray();
            double[] zs = o.GetProperty("points").EnumerateArray().Select(p => p[1].GetDouble()).ToArray();
            double dx = Math.Max(0, Math.Max(xs.Min() - ore.X, ore.X - xs.Max())), dz = Math.Max(0, Math.Max(zs.Min() - ore.Z, ore.Z - zs.Max()));
            Assert.True(Math.Sqrt(dx * dx + dz * dz) >= 1.5, "filon du moulin trop près de " + o.GetProperty("id").GetString());
        }
    }

    [Fact]
    public void Le_rapport_de_l_essai_pose_la_question_de_la_carriere()
    {
        string report = File.ReadAllText(Path.Combine(Root, "docs", "ESSAI_JOUE_2026-12-08_SOIR.md"));
        Assert.Contains("Questions pour Damien", report);
        Assert.Contains("niveau minimum 6", report);
    }
}
