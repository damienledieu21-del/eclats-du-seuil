using System.Text.Json.Nodes;
using EdS.Data.Items;
using EdS.Data.Saves;
using EdS.Simulation.Pilot;
using EdS.World;
using Xunit.Abstractions;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.12 (choix A3 de Damien, 9 décembre 2026) : combats simulés par le moteur avec l'équipement qu'a vraiment un joueur, l'épée et l'écu
/// du novice ; Croc-Gris restait invaincu du niveau 2 au niveau 6, même bien joué, et trois loups tuaient le héros à partir du niveau 4
/// (ils gagnent 18 PV par niveau, le héros 5). Les quêtes du chapitre 1 donnent désormais de l'équipement : Odile, au départ de la mission,
/// le coffre des veilleurs du moulin ; Maëlle, quand elle pose la ferrure, ses pièces de forge ; les trois quêtes secondaires, deux anneaux
/// et deux livres. Les monstres ne changent pas.
/// </summary>
[Trait("Category", "World")]
public sealed class V312EquipementChapitre1Tests
{
    private readonly ITestOutputHelper _out;

    public V312EquipementChapitre1Tests(ITestOutputHelper output) => _out = output;

    private static JsonObject Story() => JsonNode.Parse(File.ReadAllText(Path.Combine(DataDirectory, "world", "story.json")))!["data"]!.AsObject();

    private static IEnumerable<string> Gifts(JsonArray? effects) =>
        (effects ?? new JsonArray()).Where(e => (string)e!["do"]! == "giveItem")
            .SelectMany(e => Enumerable.Repeat((string)e!["id"]!, (int)e!["value"]!));

    private static JsonObject Node(JsonObject story, string dialogue, string node) =>
        story["dialogues"]!.AsArray().Single(d => (string)d!["id"]! == dialogue)!["nodes"]!.AsArray().Single(n => (string)n!["id"]! == node)!.AsObject();

    /// <summary>
    /// Cadeaux de la quête principale : Odile, à la première étape de la mission (franchie par le récit, quelle que soit la réponse), et
    /// Maëlle, quand elle pose la ferrure (au plus huit effets par réponse ou par étape : le coffre d'Odile est le plus gros).
    /// </summary>
    private static string[] MainGifts()
    {
        JsonObject story = Story();
        JsonObject mission = story["quests"]!.AsArray().Single(q => (string)q!["id"]! == "quest.traces_sous_le_moulin")!.AsObject();
        return Gifts(mission["steps"]!.AsArray().Single(st => (string)st!["id"]! == "enquete")!["effects"]!.AsArray())
            .Concat(Gifts(Node(story, "dialogue.maelle", "ferrure")["choices"]![0]!["effects"]!.AsArray())).ToArray();
    }

    private static string[] SideGifts()
    {
        JsonArray quests = Story()["quests"]!.AsArray();
        return new[] { "quest.ferrure_de_rechange", "quest.pain_du_matin", "quest.fleches_perdues" }
            .SelectMany(id => Gifts(quests.Single(q => (string)q!["id"]! == id)!["effects"]!.AsArray())).ToArray();
    }

    /// <summary>Bastion du niveau, compétences gagnées, trois potions, qui porte ce qu'on lui a donné (à son niveau) ; sinon l'épée et l'écu du novice.</summary>
    private static SavedCharacter Hero(int level, IEnumerable<string> gifts)
    {
        var p = V11TestData.Progression;
        SavedCharacter hero = PlayerCharacters.Learn(PlayerCharacters.Create("bastion", "class.bastion", p).WithXp(p.XpToLevel[level - 1]),
            p, ShippedData.Rules.Progression, out _);
        ItemCatalog items = V11TestData.ItemsCatalog;
        var worn = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string id in gifts.Concat(new[] { "item.epee_du_novice", "item.ecu_du_novice" }))
        {
            ItemDefinition item = items.Items.Single(i => i.Id == id);
            if (item.RequiredLevel > level) continue;
            EquipmentPlace? place = items.Places.FirstOrDefault(pl => pl.Group == PlaceGroup.Combat && pl.Accepts == item.Slot && !worn.ContainsKey(pl.Id));
            if (place != null) worn[place.Id] = id;
        }
        var stacks = worn.Values.Select(i => new ItemStack(i, 1)).Append(new ItemStack("item.potion_de_soin", 3)).ToList();
        return hero.WithItems(stacks, worn);
    }

    private (long Left, long Max, bool Won) Croc(int level, IEnumerable<string> gifts, PilotProfile profile)
    {
        WorldSession w = V196OuvertureTests.CrocArena(Hero(level, gifts));
        bool won = false;
        long left = V196OuvertureTests.Battle(w, () => w.BossForms.FirstOrDefault(f => f.StartsWith("croc_gris", StringComparison.Ordinal)),
            s => won |= s.Boss.Any(b => b.Kind == BossEventKind.Defeated && b.Boss == "croc_gris"), profile);
        long max = w.Zone.Engine.View("bastion").MaxHealth!.Value;
        _out.WriteLine($"Croc-Gris, niveau {level}, {profile} : {(won ? "gagné" : "perdu")}, {left}/{max} PV");
        return (left, max, won);
    }

    [Fact]
    public void Le_chapitre_1_donne_un_equipement_complet()
    {
        string[] main = MainGifts(), side = SideGifts();
        Assert.Equal(new[] { "item.gambison", "item.coiffe_de_cuir", "item.braies_de_toile", "item.bottes_de_cuir", "item.cape_de_laine",
            "item.ceinture_de_corde", "item.epaulieres_de_cuir", "item.hachette_du_bucheron", "item.targe_d_osier", "item.brassards_de_cuir",
            "item.gants_de_cuir" }, main);
        Assert.Equal(new[] { "item.anneau_de_cuivre", "item.livre_de_contes", "item.livre_de_contes", "item.anneau_de_cuivre" }, side);
        // Une place de combat pour chaque pièce, sans doublon hors des anneaux et des livres (deux places chacun).
        ItemCatalog items = V11TestData.ItemsCatalog;
        Assert.All(main.Concat(side), id => Assert.Contains(items.Items, i => i.Id == id && i.Type == ItemType.Equipment && i.RequiredLevel <= 4));
        Assert.Equal(15, Hero(4, main.Concat(side)).Equipment.Count);
    }

    [Fact]
    public void Croc_Gris_se_bat_avec_l_equipement_du_chapitre_1()
    {
        // Avec les cadeaux de la quête principale, un niveau 4 qui pare une attaque sur deux gagne ; avec ceux des quêtes secondaires en plus,
        // avec au moins 20 % de ses PV.
        (_, _, bool won) = Croc(4, MainGifts(), PilotProfile.Standard);
        Assert.True(won);
        (long left, long max, bool all) = Croc(4, MainGifts().Concat(SideGifts()), PilotProfile.Standard);
        Assert.True(all && left * 5 >= max, $"{left}/{max} PV");
    }

    [Fact]
    public void La_meute_ne_devient_pas_plus_dure_en_montant()
    {
        // Trois loups du pré, sans parade : gagnés du niveau 2 au niveau 5 avec l'équipement de la quête principale.
        string[] pack = { "loup1", "loup2", "loup3" };
        foreach (int level in new[] { 2, 3, 4, 5 })
        {
            WorldSession w = V18EquilibreTests.Arena(Hero(level, MainGifts()), pack);
            (long left, bool won) = V18EquilibreTests.Fight(w, pack, PilotProfile.Beginner, 180);
            _out.WriteLine($"Trois loups, niveau {level} : {(won ? "gagné" : "perdu")}, {left} PV");
            Assert.True(won, $"niveau {level}");
        }
    }
}
