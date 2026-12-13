using EdS.Data.Allies;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.Runtime;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23 (décisions de Damien du 13 décembre 2026, 1 h 34) : les lieux de rencontre des compagnons dans les Vallons (Brisecanne au chenil de
/// la ferme des champs, après un petit dressage ; Gaspard après sa quête des traces ; Cendre au bout de la quête du louveteau), jouées de
/// bout en bout ; recrutement atomique ; et le Grand Solitaire habillé du « Bull » de Quaternius, trouvé par son nom, avec son repli.
/// </summary>
public partial class V257QuetesTests
{
    private static readonly Lazy<CompanionCatalog> Troupe = new(() =>
        CompanionJsonReader.ReadFile(CompanionJsonReader.PathIn(DataDirectory), Story.Value).Catalog!);

    private static Partie ApresLesTraces() =>
        new(HeroAt(8, new[] { "fact.met.gaspard", "fact.met.fermier", "fact.croc_gris.vaincu" },
            new[] { "quest.traces_sous_le_moulin", "quest.le_cheval_de_la_ferme", "quest.passages_de_la_vallee" }));   // offres d'avant déjà prises

    /// <summary>Le personnage de la partie dans une session neuve avec la troupe : rend la session après quelques pas.</summary>
    private static WorldSession AvecLaTroupe(Partie p)
    {
        WorldSave save = SaveJsonReader.Read(SaveJsonReader.Write(p.W.Save())).Save!;
        var w = new WorldSession(save, Zone(), ShippedData, Progression, ItemsCatalog, Story.Value, storyZone: Vallons);
        w.UseCompanions(Troupe.Value);
        for (int i = 0; i < 3; i++) w.Step();
        return w;
    }

    [Fact]
    public void Brisecanne_dresse_au_chenil_de_la_ferme_rejoint_la_troupe()
    {
        Partie p = ApresLesTraces();
        Assert.Contains("QuestStarted quest.v323.dressage_de_brisecanne",
            string.Join("\n", p.Talk("npc.fermier", "v323_dressage", "text.v323.fermier.dressage.accepter")));
        Assert.Equal("v323_dressage_attente", p.NodeOf("npc.fermier"));
        p.Reach(Vallons, "vergers");
        Assert.Equal("rappel", p.Step("quest.v323.dressage_de_brisecanne"));
        p.Reach(Vallons, "champs");
        Assert.Equal("retour", p.Step("quest.v323.dressage_de_brisecanne"));
        p.Talk("npc.fermier", "v323_dressage_retour", "text.v323.fermier.dressage.retour.merci");
        Assert.True(p.Done("quest.v323.dressage_de_brisecanne"));
        Assert.True(p.W.Narrative!.Knows("fact.v323.compagnon.brisecanne"));
        WorldSession w = AvecLaTroupe(p);
        SavedCompanion dog = Assert.Single(w.Character.Companions.Recruited);
        Assert.Equal("companion.brisecanne", dog.Id);
        Assert.Contains("companion.brisecanne", w.Character.Companions.Active);
        Assert.Contains("brisecanne", w.CompanionsHere);   // il suit le personnage dès la session
        Assert.True(w.Narrative!.Knows(StoryValidator.CompanionRecruitedFact));
    }

    [Fact]
    public void Gaspard_viens_avec_moi_puis_cendre_au_bout_de_la_quete_du_louveteau()
    {
        Partie p = ApresLesTraces();
        // « Viens avec moi » : Gaspard rejoint la troupe et parle du louveteau (la quête commence avec lui si elle n'a pas commencé).
        string ev = string.Join("\n", p.Talk("npc.gaspard", "v323_compagnon", "text.v323.gaspard.compagnon.viens"));
        Assert.Contains("QuestStarted quest.v323.le_louveteau", ev);
        Assert.True(p.W.Narrative!.Knows("fact.v323.compagnon.gaspard"));
        Assert.NotEqual("v323_compagnon", p.NodeOf("npc.gaspard"));   // l'offre ne revient plus
        p.Reach(Vallons, "pre_nord");
        Assert.Equal("cendre", p.Step("quest.v323.le_louveteau"));
        p.Reach(Vallons, "foret_des_loups");
        Assert.Equal("gaspard", p.Step("quest.v323.le_louveteau"));
        p.View("npc.gaspard");
        p.Ticks();
        Assert.True(p.Done("quest.v323.le_louveteau"));
        Assert.True(p.W.Narrative!.Knows("fact.v323.compagnon.cendre"));
        WorldSession w = AvecLaTroupe(p);
        Assert.Equal(new[] { "companion.cendre", "companion.gaspard" }, w.Character.Companions.Recruited.Select(c => c.Id).OrderBy(i => i, StringComparer.Ordinal));
        Assert.Single(w.Character.Companions.Active);   // une seule place au début : le second attend
    }

    [Fact]
    public void Le_louveteau_se_demande_a_gaspard_sans_l_engager()
    {
        Partie p = ApresLesTraces();
        p.Talk("npc.gaspard", "v323_compagnon", "text.v323.gaspard.compagnon.louveteau");
        Assert.Equal("taniere", p.Step("quest.v323.le_louveteau"));
        Assert.False(p.W.Narrative!.Knows("fact.v323.compagnon.gaspard"));
        // L'offre reste : « Viens avec moi » une seule fois (sans relancer la quête), avec les répliques de l'accueil (règles des V1.9.9 et V2.7).
        DialogueView view = p.View("npc.gaspard");
        Assert.Equal("v323_compagnon", view.Node);
        Assert.Single(view.Options, o => o.Text == "text.v323.gaspard.compagnon.viens");
        Assert.DoesNotContain(view.Options, o => o.Text == "text.v323.gaspard.compagnon.louveteau");
        Assert.Contains(view.Options, o => o.Text == "text.ch1.gaspard.croc_mort.dire" || o.Text == "text.ch1.gaspard.poussiere.dire" || o.Text == "text.ch1.gaspard.aldric.dire");
    }

    [Fact]
    public void Rencontre_sans_doublon_ni_effet_avant_son_fait()
    {
        // Sans le fait de la rencontre : rien ne change. Avec : un seul recrutement, une seule annonce, jamais en double ensuite.
        SavedCharacter hero = HeroAt(8, new[] { "fact.met.gaspard" }, new[] { "quest.traces_sous_le_moulin" });
        var w = new WorldSession(new WorldSave(Vallons, 0, 0, new[] { PlayerCharacters.PlacesKey }, hero), Zone(), ShippedData, Progression, ItemsCatalog,
            Story.Value, storyZone: Vallons);
        w.UseCompanions(Troupe.Value);
        long money = w.Money;
        for (int i = 0; i < 3; i++) w.Step();
        Assert.Empty(w.Character.Companions.Recruited);
        Assert.True(w.Narrative!.Learn("fact.v323.compagnon.gaspard", new List<StoryEvent>()));
        var joined = new List<string>();
        for (int i = 0; i < 5; i++)
        {
            w.Step();
            joined.AddRange(w.CompanionsJoined);
        }
        Assert.Equal(new[] { "companion.gaspard" }, joined);
        Assert.Equal("companion.gaspard", Assert.Single(w.Character.Companions.Recruited).Id);
        Assert.Equal(money, w.Money);   // un compagnon de l'histoire ne se paie pas
        Assert.Contains("gaspard", w.CompanionsHere);
    }

    [Fact]
    public void Grand_solitaire_habille_du_bull_de_quaternius_trouve_par_son_nom_avec_repli()
    {
        const string uaa = "Assets/Style/Animals/Quaternius/";
        string[] models = { uaa + "Cow.fbx", uaa + "Bull.fbx", uaa + "Husky.fbx", "Assets/Style/PolyHaven/Decoration/bull_head/bull_head_1k.fbx",
            "Assets/Style/x/French_Bulldog.fbx", "Assets/Style/x/bullet_casing.fbx" };
        Assert.Equal(uaa + "Bull.fbx", Assert.Single(StyleRules.Candidates(models, StyleSlot.Aurochs)));
        Assert.Equal(uaa + "Cow.fbx", StyleRules.Candidates(models, StyleSlot.Cow)[0]);   // la vache garde la vache
        // Manifeste des ressources externes : le taureau est attendu là où le pack est installé, hors du dépôt.
        EssaiModel aurochs = Assert.Single(EssaiManifest.Models, m => m.Slot == StyleSlot.Aurochs);
        Assert.Contains(uaa + "Bull.fbx", aurochs.Files);
        Assert.Contains("unity/Assets/Style/", File.ReadAllLines(Path.Combine(Lot93UnityPackageTests.Root, ".gitignore")));   // hors du dépôt
        // Sans le modèle : le repli en formes simples (aurochs à sa taille).
        Assert.Empty(StyleRules.Candidates(new[] { uaa + "Cow.fbx" }, StyleSlot.Aurochs));
        Assert.Equal(WildlifeKind.Aurochs, Wildlife.KindOf("grand_solitaire_calme"));
        Assert.NotEmpty(Wildlife.Parts(WildlifeKind.Aurochs));
    }
}
