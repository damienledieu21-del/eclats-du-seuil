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
        // V3.14.6 : le moulin déplacé vers la rivière (sa roue dans le courant), le filon passe au pied de son coin sud-ouest, côté village,
        // à 14 m du loup du moulin (aggro 7 m ; au nord, il en serait à moins de 7,5 m).
        Assert.Equal((-3.0, 4.2), (node.GetProperty("position")[0].GetDouble(), node.GetProperty("position")[1].GetDouble()));
        Assert.Equal(20000, node.GetProperty("respawnMs").GetInt32());
        using var zone = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "data", "v0", "world", "zones", "vallons.json")));
        var places = zone.RootElement.GetProperty("data").GetProperty("places").EnumerateArray().ToDictionary(p => p.GetProperty("id").GetString()!);
        Assert.Equal(6, places["carriere"].GetProperty("minLevel").GetInt32());   // inchangé
        Assert.Equal(6, places["ruines"].GetProperty("minLevel").GetInt32());
        var moulin = places["moulin"];
        Assert.True(-3 >= moulin.GetProperty("min")[0].GetDouble() && -3 <= moulin.GetProperty("max")[0].GetDouble()
            && 4.2 >= moulin.GetProperty("min")[1].GetDouble() && 4.2 <= moulin.GetProperty("max")[1].GetDouble());
        Assert.Equal(1, moulin.GetProperty("minLevel").GetInt32());
        // Loin de la porte du moulin (−1,3 ; 9) et des places d'Odile : F n'y récolte pas à la place de parler ou d'entrer.
        foreach ((double x, double z) in new[] { (-1.3, 9.0), (-8.0, 3.0), (2.6, 1.0), (2.5, 5.2), (2.5, 4.6) })
            Assert.True(Math.Sqrt((-3 - x) * (-3 - x) + (4.2 - z) * (4.2 - z)) > 5);
        Assert.Equal("C_RE_MI_D01", EdS.Runtime.LotCModels.ForNode("filon_moulin"));
        // Hors de tout obstacle des Vallons (le moulin : x à partir de −0,5, z à partir de 6), à au moins 1,5 m de chacun.
        using var vallons = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "scenarios", "zones", "vallons.json")));
        foreach (var o in vallons.RootElement.GetProperty("data").GetProperty("space").GetProperty("obstacles").EnumerateArray())
        {
            double[] xs = o.GetProperty("points").EnumerateArray().Select(p => p[0].GetDouble()).ToArray();
            double[] zs = o.GetProperty("points").EnumerateArray().Select(p => p[1].GetDouble()).ToArray();
            double dx = Math.Max(0, Math.Max(xs.Min() + 3, -3 - xs.Max())), dz = Math.Max(0, Math.Max(zs.Min() - 4.2, 4.2 - zs.Max()));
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
