using EdS.Runtime;
using Xunit.Abstractions;
namespace EdS.Data.Tests;
public class TmpEquipTests
{
    private readonly ITestOutputHelper _out;
    public TmpEquipTests(ITestOutputHelper o) => _out = o;
    [Fact]
    public void Equip()
    {
        string dir = Path.Combine(Path.GetTempPath(), "eds_eq_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        File.Copy("/tmp/essai/sauvegarde.json", Path.Combine(dir, "sauvegarde.json"));
        AdventureSession a = AdventureSession.Load(ScenarioTestData.DataDirectory, Path.Combine(AppContext.BaseDirectory, "scenarios"), Path.Combine(dir, "sauvegarde.json"));
        a.Advance(0.05);
        a.DrainMessages();
        var st = a.World.Inventory.Stacks;
        for (int i = 0; i < st.Count; i++) _out.WriteLine($"EQ place {i} : {st[i].Item}");
        _out.WriteLine($"EQ niveau {a.World.Level} combat {a.World.InCombat}");
        int p = st.ToList().FindIndex(s => s.Item == "item.brassards_de_cuir");
        _out.WriteLine($"EQ refus {a.Equip(p)} : {string.Join(" | ", a.DrainMessages())}");
    }
}
