using EdS.Data.Saves;
using EdS.Runtime;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>
/// V2.87 (essai joué du 1er décembre 2026) : défaut 10, le héros habillé de son armure portée (<see cref="HeroArmor"/>,
/// <see cref="HumanWardrobe.HeroPlan"/>) au lieu d'une armure de plaques fixe ; défaut 12, les textures des bâtiments moins réduites en
/// qualité « Basse » (<see cref="MachineTier.BuildingImport"/>, <see cref="MachineTier.BuildingMipLimit"/>).
/// </summary>
[Trait("Category", "Runtime")]
public sealed class V287EssaiJoueTests
{
    private static Inventory Wearing(int level, params string[] items)
    {
        SavedCharacter hero = PlayerCharacters.Create("bastion", "class.bastion", Progression).WithXp(Progression.XpToLevel[level - 1])
            .WithItems(items.Select(i => new ItemStack(i, 1)), new Dictionary<string, string>());
        var inv = Inventory.From(hero, ItemsCatalog, level);
        foreach (string id in items)
            Assert.Equal(InventoryRefusal.None, inv.Equip(inv.Stacks.ToList().FindIndex(st => st.Item == id), level));
        return inv;
    }

    [Theory]
    [InlineData("item.gambison", WornArmor.Leather)]
    [InlineData("item.brigandine", WornArmor.Leather)]
    [InlineData("item.cuirasse_du_veneur", WornArmor.Leather)]
    [InlineData("item.spalieres_du_veneur", WornArmor.Leather)]
    [InlineData("item.coiffe_de_cuir", WornArmor.Leather)]
    [InlineData("item.cotte_de_mailles", WornArmor.Metal)]
    [InlineData("item.plastron_de_la_tour", WornArmor.Metal)]
    [InlineData("item.casque_de_fer", WornArmor.Metal)]
    [InlineData("item.heaume_du_guetteur", WornArmor.Metal)]
    [InlineData("item.gantelets_de_fer", WornArmor.Metal)]
    [InlineData("item.solerets_de_fer", WornArmor.Metal)]
    [InlineData("item.braies_de_toile", WornArmor.Cloth)]
    [InlineData("item.ceinture_de_corde", WornArmor.Cloth)]
    public void Famille_d_une_piece(string id, string family) => Assert.Equal(family, HeroArmor.FamilyOf(id));

    /// <summary>Relecture indépendante de la PR #301 : la famille attendue de chaque pièce d'armure du catalogue, une par une.</summary>
    private static readonly Dictionary<string, string> Expected = new Dictionary<string, string>
    {
        ["item.gambison"] = WornArmor.Leather, ["item.cotte_de_mailles"] = WornArmor.Metal, ["item.brigandine"] = WornArmor.Leather,
        ["item.cuirasse_du_veneur"] = WornArmor.Leather, ["item.plastron_de_la_tour"] = WornArmor.Metal,
        ["item.coiffe_de_cuir"] = WornArmor.Leather, ["item.casque_de_fer"] = WornArmor.Metal, ["item.heaume_du_guetteur"] = WornArmor.Metal,
        ["item.heaume_de_la_tour"] = WornArmor.Metal,
        ["item.epaulieres_de_cuir"] = WornArmor.Leather, ["item.spalieres_de_fer"] = WornArmor.Metal, ["item.spalieres_du_veneur"] = WornArmor.Leather,
        ["item.mantelet_du_capitaine"] = WornArmor.Metal,
        ["item.brassards_de_cuir"] = WornArmor.Leather, ["item.brassards_cloutes"] = WornArmor.Leather, ["item.brassards_de_garde"] = WornArmor.Metal,
        ["item.gants_de_cuir"] = WornArmor.Leather, ["item.gantelets_de_fer"] = WornArmor.Metal, ["item.gants_de_duel"] = WornArmor.Leather,
        ["item.gants_du_veneur"] = WornArmor.Leather, ["item.gantelets_de_la_tour"] = WornArmor.Metal,
        ["item.braies_de_toile"] = WornArmor.Cloth, ["item.jambieres_de_mailles"] = WornArmor.Metal, ["item.jambieres_du_veneur"] = WornArmor.Leather,
        ["item.cuissards_de_la_tour"] = WornArmor.Metal,
        ["item.bottes_de_cuir"] = WornArmor.Leather, ["item.bottes_du_renard"] = WornArmor.Leather, ["item.solerets_de_fer"] = WornArmor.Metal,
        // V3.22 : les pièces d'armure des rares nommées et de l'arène.
        ["item.v322.gants_cloutes_de_mere_ronce"] = WornArmor.Leather, ["item.v322.gantelets_de_mahaut"] = WornArmor.Metal,
        ["item.v322.heaume_de_la_fosse"] = WornArmor.Metal,
        // V3.23.27 : les plastrons des grottes noyées (le gilet de rive est d'étoffe).
        ["item.gilet_de_rive"] = WornArmor.Cloth, ["item.brigandine_legere"] = WornArmor.Leather, ["item.cuirasse_des_ecluses"] = WornArmor.Leather,
        ["item.harnois_de_reflux"] = WornArmor.Metal, ["item.armure_de_la_rive_retrouvee"] = WornArmor.Metal,
    };

    [Fact]
    public void Chaque_piece_d_armure_du_catalogue_a_sa_famille()
    {
        string[] places = { "chest", "head", "shoulders", "bracers", "hands", "legs", "feet" };
        string[] armor = ItemsCatalog.Items.Where(i => i.Slot != null && places.Contains(i.Slot)).Select(i => i.Id).OrderBy(i => i).ToArray();
        Assert.Equal(Expected.Keys.OrderBy(i => i), armor);   // une nouvelle pièce demande sa ligne ici
        foreach (string id in armor) Assert.Equal(Expected[id], HeroArmor.FamilyOf(id));
    }

    [Theory]
    [InlineData("item.referent_de_laine", WornArmor.Cloth)]   // « fer » n'est qu'un morceau de mot : pas de métal
    [InlineData("item.offert_au_village", WornArmor.Cloth)]
    public void Mots_entiers_seulement(string id, string family) => Assert.Equal(family, HeroArmor.FamilyOf(id));

    [Fact]
    public void Bras_la_plus_lourde_et_coiffe_de_cuir_en_capuche()
    {
        WornArmor armor = HeroArmor.For(Wearing(11, "item.brassards_de_cuir", "item.gantelets_de_fer", "item.coiffe_de_cuir"));
        Assert.Equal(WornArmor.Metal, armor.Arms);
        Assert.Equal(WornArmor.Leather, armor.Head);
        WardrobePlan plan = HumanWardrobe.HeroPlan(HumanLooks.For("heros", "heros"), armor, WardrobeSeason.Spring, false, int.MaxValue);
        Assert.Equal(new[] { "hood" }, plan.Requests.Single(r => r.Slot == WardrobeSlot.Head).Kinds);
        Assert.DoesNotContain(plan.Requests, r => r.Slot == WardrobeSlot.Shoulders);
        Assert.Equal(WornArmor.Metal, HeroArmor.Heavier(WornArmor.Cloth, WornArmor.Metal));
        Assert.Equal(WornArmor.Leather, HeroArmor.Heavier(WornArmor.Leather, WornArmor.Cloth));
    }

    [Fact]
    public void Gambison_tete_nue_ni_plaques_ni_heaume()
    {
        WornArmor armor = HeroArmor.For(Wearing(11, "item.gambison"));
        Assert.Equal(new WornArmor(WornArmor.Leather, WornArmor.Cloth, WornArmor.Cloth, WornArmor.Cloth, "", ""), armor);
        WardrobePlan plan = HumanWardrobe.HeroPlan(HumanLooks.For("heros", "heros"), armor, WardrobeSeason.Spring, false, int.MaxValue);
        Assert.DoesNotContain(plan.Requests, r => r.Slot == WardrobeSlot.Head || r.Slot == WardrobeSlot.Shoulders || r.Slot == WardrobeSlot.Back);
        Assert.All(plan.Requests, r => Assert.NotEqual(WardrobeFamily.Knight, r.Families[0]));
        Assert.Equal(WardrobeFamily.Ranger, plan.Requests.Single(r => r.Slot == WardrobeSlot.Body).Families[0]);
    }

    [Fact]
    public void Casque_et_mailles_portes_se_voient()
    {
        WornArmor armor = HeroArmor.For(Wearing(11, "item.cotte_de_mailles", "item.casque_de_fer"));
        WardrobePlan plan = HumanWardrobe.HeroPlan(HumanLooks.For("heros", "heros"), armor, WardrobeSeason.Winter, true, int.MaxValue);
        Assert.Equal(WardrobeFamily.Knight, plan.Requests.Single(r => r.Slot == WardrobeSlot.Body).Families[0]);
        Assert.Contains("helmet", plan.Requests.Single(r => r.Slot == WardrobeSlot.Head).Kinds);
        Assert.DoesNotContain(plan.Requests, r => r.Slot == WardrobeSlot.Shoulders);   // pas d'épaulières portées : aucune
        Assert.True(plan.Requests.Single(r => r.Slot == WardrobeSlot.Head).Families.Length > 1);   // sans casque dans le pack, repli cuir puis étoffe
    }

    [Fact]
    public void Rien_de_porte_et_meme_armure_rendue_telle_quelle()
    {
        Inventory bare = Wearing(1);
        Assert.Equal(WornArmor.None, HeroArmor.For(bare));
        WornArmor shown = HeroArmor.For(bare);
        Assert.Same(shown, HeroArmor.For(bare, shown));   // appelé à chaque image : rien n'est refait tant que rien ne change
    }

    [Fact]
    public void Le_plan_du_heros_ne_depend_que_de_son_armure()
    {
        WornArmor armor = new WornArmor(WornArmor.Metal, WornArmor.Leather, WornArmor.Cloth, WornArmor.Leather, WornArmor.Leather, WornArmor.Metal);
        HumanLook look = HumanLooks.For("heros", "heros");
        WardrobePlan a = HumanWardrobe.HeroPlan(look, armor, WardrobeSeason.Summer, false, int.MaxValue);
        WardrobePlan b = HumanWardrobe.HeroPlan(look, armor, WardrobeSeason.Summer, false, int.MaxValue);
        Assert.Equal(a.Requests.Select(r => r.Slot + ":" + r.Families[0] + ":" + r.Roll), b.Requests.Select(r => r.Slot + ":" + r.Families[0] + ":" + r.Roll));
        Assert.Equal(0, a.Wear);
        Assert.Equal(HumanOutfit.Hero, a.Outfit);
        Assert.Contains("hood", a.Requests.Single(r => r.Slot == WardrobeSlot.Head).Kinds);
        Assert.Contains("pauldrons", a.Requests.Single(r => r.Slot == WardrobeSlot.Shoulders).Kinds);
    }

    [Theory]
    [InlineData("Assets/EdS/Modeles/LotC/maison/mur_couleur.png", true)]
    [InlineData("Assets\\EdS\\Modeles\\Decor\\bourg_maisons\\bourg_h01_couleur.jpg", true)]
    [InlineData("Assets/EdS/Modeles/Batiments/boulangerie_couleur.png", true)]
    [InlineData("Assets/EdS/Modeles/Arbres/pin/textures/pin_ecorce_couleur.png", false)]
    [InlineData("Assets/EdS/Modeles/Resources/Grotte/paroi_grotte_couleur.jpg", false)]
    [InlineData(null, false)]
    public void Textures_des_batiments(string? path, bool building) => Assert.Equal(building, MachineTier.IsBuildingTexture(path!));

    [Fact]
    public void Batiments_un_cran_de_moins_seulement_sur_un_PC_qui_a_la_place()
    {
        // V2.93 : un cran de moins seulement sur un PC d'au moins 2 Go de mémoire vidéo et plus de 4 Go de mémoire ; aucune texture
        // n'ignore la limite.
        Assert.Equal(0, MachineTier.BuildingMipLimit(0, 4096, 8192, false));
        Assert.Equal(0, MachineTier.BuildingMipLimit(1, 4096, 8192, false));
        Assert.Equal(1, MachineTier.BuildingMipLimit(2, 2048, 8192, false));
        Assert.Equal(2, MachineTier.BuildingMipLimit(2, 2047, 8192, false));
        Assert.Equal(2, MachineTier.BuildingMipLimit(2, 1280, 8190, false));   // GTX 470 de Damien : la limite globale
        Assert.Equal(2, MachineTier.BuildingMipLimit(2, 0, 8192, false));      // mémoire vidéo inconnue : rien de plus
        Assert.Equal(2, MachineTier.BuildingMipLimit(2, 4096, 4096, false));   // PC à 4 Go de mémoire
        Assert.Equal(2, MachineTier.BuildingMipLimit(2, 6144, 6144, true));    // téléphone (mémoire partagée annoncée comme vidéo)
        Assert.Equal(0, MachineTier.BuildingMipLimit(0, 1280, 8190, false));
        Assert.Equal((false, MachineTier.BuildingGroup), MachineTier.BuildingImport(256));
        Assert.Equal((false, MachineTier.BuildingGroup), MachineTier.BuildingImport(512));
        Assert.Equal((false, MachineTier.BuildingGroup), MachineTier.BuildingImport(1024));
        Assert.Equal((false, MachineTier.BuildingGroup), MachineTier.BuildingImport(0));
    }
}
