using System.Text.Json.Nodes;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Runtime;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.13 : corrections de l'essai joué du 9 décembre 2026, soir. Défaut 2 : la forge couverte de Maëlle vaut la forge (recettes et
/// réparations) ; défaut 3 : le résultat d'un objet porté depuis le sac se lit dans la fiche ; défaut 5 : les toits des ateliers couverts
/// suivent les règles de l'auvent de la forge (scripts Unity : vérifiés dans leurs sources).
/// </summary>
[Trait("Category", "World")]
public sealed class V313EssaiSoirTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v313_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private static string Game(string file) => File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", file));

    /// <summary>Partie ouverte dans <paramref name="zone"/>, à son entrée, avec trois minerais de fer.</summary>
    private AdventureSession In(string zone)
    {
        var progression = ProgressionJsonReader.ReadFile(ProgressionJsonReader.PathIn(DataDirectory), ShippedData).Progression!;
        SavedCharacter hero = PlayerCharacters.Create(AdventureSession.PlayerId, AdventureSession.PlayerClass, progression);
        string save = Path.Combine(_folder, "partie" + Guid.NewGuid().ToString("N"), "sauvegarde.json");
        Directory.CreateDirectory(Path.GetDirectoryName(save)!);
        SaveStore.Write(save, new WorldSave(zone, 0, 0, Array.Empty<string>(),
            hero.WithItems(hero.Inventory.Append(new ItemStack("item.minerai_de_fer", 3)), hero.Equipment)));
        AdventureSession a = AdventureSession.Load(DataDirectory, Path.Combine(AppContext.BaseDirectory, "scenarios"), save);
        a.Advance(0.05);
        return a;
    }

    [Fact]
    public void La_forge_couverte_vaut_la_forge()
    {
        AdventureSession inside = In("zone.forge");
        Assert.Equal("zone.forge", inside.World.Definition!.Id);
        Assert.True(inside.World.AtWorkshop("forge"));
        Assert.False(inside.World.AtWorkshop("moulin"));
        Assert.Equal(CraftRefusal.None, inside.World.CanCraft("recipe.ferrure"));
        // Dehors, à la place du village : pas à la forge.
        AdventureSession village = In("zone.vallons");
        Assert.False(village.World.AtWorkshop("forge"));
        Assert.Equal(CraftRefusal.NotHere, village.World.CanCraft("recipe.ferrure"));
    }

    [Fact]
    public void Chaque_piece_d_atelier_existe_et_sert_un_atelier_des_recettes()
    {
        JsonObject crafting = JsonNode.Parse(File.ReadAllText(Path.Combine(DataDirectory, "world", "crafting.json")))!["data"]!.AsObject();
        var workshops = crafting["recipes"]!.AsArray().Select(r => (string)r!["place"]!)
            .Concat(crafting["repair"]!["places"]!.AsArray().Select(p => (string)p!)).ToHashSet(StringComparer.Ordinal);
        var places = Directory.GetFiles(Path.Combine(DataDirectory, "world", "zones"), "*.json")
            .Select(f => JsonNode.Parse(File.ReadAllText(f))!["data"]!.AsObject())
            .SelectMany(z => z["places"]!.AsArray().Select(p => ((string)z["id"]!, (string)p!["id"]!))).ToList();
        Assert.NotEmpty(WorkshopRooms.Places);
        // Revue Codex de la PR #342 (P1) : la table ne se modifie pas, même convertie.
        Assert.True(((IDictionary<string, string>)WorkshopRooms.Places).IsReadOnly);
        Assert.Throws<NotSupportedException>(() => ((IDictionary<string, string>)WorkshopRooms.Places)["forge_couverte"] = "moulin");
        foreach ((string room, string place) in WorkshopRooms.Places)
        {
            Assert.Contains(places, p => p.Item2 == room && p.Item1 != "zone.vallons");   // une pièce d'intérieur
            Assert.Contains(places, p => p.Item2 == place && p.Item1 == "zone.vallons");   // un lieu de la zone de l'histoire
            Assert.Contains(place, workshops);
        }
    }

    [Fact]
    public void La_fiche_dit_le_resultat_et_les_toits_des_ateliers_s_effacent()
    {
        string book = Game("AdventureBook.cs");
        Assert.Contains("InventoryRefusal refusal = _session.Equip(place);", book, StringComparison.Ordinal);
        Assert.Contains("if (_bagStatus != null) _bagStatus.Value = item.Name + \" : \" + said;", book, StringComparison.Ordinal);
        // V3.14 : la ligne du journal nomme aussi ce qui tient le combat (V314EssaiNuitTests).
        Assert.Contains("Debug.Log(\"Sac : porter \" + item.Id + \" (place \" + place + \") : \" + refusal", book, StringComparison.Ordinal);
        Assert.Contains("_session.World.GearCombatHolder", book, StringComparison.Ordinal);
        string shops = Game("ShopsView.cs");
        Assert.Contains("hide = AwningRules.ShouldHide(hidden, player, AwningRules.Distance(minX, maxX, minZ, maxZ, eye.x, eye.z),", shops, StringComparison.Ordinal);
        Assert.Contains("if (hide != hidden) roof.SetActive(!hide);", shops, StringComparison.Ordinal);
    }
}
