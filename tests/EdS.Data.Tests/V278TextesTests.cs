using System;
using System.IO;
using Xunit;

namespace EdS.Data.Tests;

/// <summary>V2.78 (essai joué du 30 novembre 2026, points 12, 14, 15, 19, 22) : textes qui débordent, case sans nom, monture muette.</summary>
public class V278TextesTests
{
    private static string Game(string file) =>
        File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", file)).Replace("\r\n", "\n");

    [Fact]
    public void Les_competences_apprises_au_dela_de_sept_se_tournent_par_pages()
    {
        string skills = Game("AdventureBook.Skills.cs");
        Assert.Contains("_skillsPager = new Pager(page, SkillRows", skills, StringComparison.Ordinal);
        Assert.Contains("_skillsPager.Refresh(book.Learned.Count);", skills, StringComparison.Ordinal);
        Assert.Contains("SkillCard card = book.Learned[at];", skills, StringComparison.Ordinal);
    }

    [Fact]
    public void Aide_du_personnage_sur_deux_lignes_et_ligne_des_metiers_dans_le_panneau()
    {
        string book = Game("AdventureBook.cs");
        Assert.Contains("hors combat, effet à ta prochaine halte\\n", book, StringComparison.Ordinal);
        Assert.Contains("220f, 812f, 1180f, 40f", book, StringComparison.Ordinal);
        Assert.Contains("_craftProfessions.Wrap();", book, StringComparison.Ordinal);
        Assert.Contains("{p.Name} niv. {p.Level}\"", book, StringComparison.Ordinal);
    }

    [Fact]
    public void Le_message_de_l_atelier_est_court()
    {
        string json = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "data", "v0", "world", "texts", "fr.json"));
        Assert.Contains("\"text.ui.craft.nothere\": \"Pas ici : approche-toi d'un atelier ou du nœud.\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void La_case_de_resonance_a_une_legende_et_la_touche_U_ne_reste_jamais_muette()
    {
        Assert.Contains("_signalLabel.Value = UiTexts.Get(HudTextsV21.Resonance);", Game("HudView.cs"), StringComparison.Ordinal);   // pas en dur (InterfaceV21Tests)
        // V2.99 (défaut 24 de l'essai du 3 décembre 2026) : un seul message ; avec un cheval, le refus du combat parle (« Arrête-toi pour monter. »).
        Assert.Contains("else if (!rider.HasMount) Say(\"Tu n'as pas de monture.\");", Game("EdsGame.cs"), StringComparison.Ordinal);
        Assert.Contains(": FrenchText.Sentence(detail));", Game("EdsGame.cs"), StringComparison.Ordinal);
    }
}
