using System.Text;
using System.Text.RegularExpressions;
using EdS.Data.Arena;
using EdS.Data.Zones;
using EdS.Domain.Combat;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.Simulation.Engine;
using EdS.Tools.Saves;
using EdS.World;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23.6 (essai en jeu du 15 décembre 2026, sauvegarde d'essai « arene », Bastion de niveau 25) : « Premier sang » était annoncée
/// « Vagues (3) · niveau 14 » au panneau d'Edwige, alors que ses combattants entrent au niveau du personnage moins la facilité (23 :
/// loups de 618 PV, morsure de 76 brut ; zones en mélange, règle de la V3.22 inchangée). Le panneau dit maintenant le niveau auquel les
/// combattants entrent, le même que celui de la session.
/// </summary>
[Trait("Category", "World")]
public class V3236FosseNiveauTests
{
    private static readonly string Data = Path.Combine(AppContext.BaseDirectory, "data", "v0");
    private static readonly string Scenarios = Path.Combine(AppContext.BaseDirectory, "scenarios");

    private static readonly Lazy<EssaiSaveResult> Arene = new(() => EssaiSave.Build(Data, Scenarios, "arene"));

    private static AdventureSession Loaded()
    {
        string folder = Path.Combine(Path.GetTempPath(), "eds_v3236_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "essai.json");
        File.WriteAllText(path, Arene.Value.Text, new UTF8Encoding(false));
        return AdventureSession.Load(Data, Scenarios, path);
    }

    private static int LevelIn(string kind)
    {
        Match m = Regex.Match(kind, @"niveau (\d+)");
        Assert.True(m.Success, kind);
        return int.Parse(m.Groups[1].Value);
    }

    [Fact]
    public void Panneau_dit_le_niveau_des_combattants_pas_celui_de_depart()
    {
        AdventureSession a = Loaded();
        WorldSession w = a.World;
        Assert.True(w.InArena);
        Assert.Equal(25, w.Level);
        ZoneScaling s = w.Definition!.Scaling!;
        Assert.Equal(2, s.EaseLevels);
        ArenaBook book = w.ArenaBook!;
        Assert.Equal(10, book.Challenges.Count);
        IReadOnlyList<ArenaEntry> entries = a.ArenaEntries();
        Assert.Equal(book.Challenges.Select(c => c.Id), entries.Select(e => e.Id));
        foreach (ArenaChallenge c in book.Challenges)
        {
            ArenaEntry e = entries.Single(x => x.Id == c.Id);
            // Niveau 25 moins la facilité (2) : 23 pour les épreuves de 14 à 22, 24 pour le duel contre Gontran (niveau 24).
            Assert.Equal(Math.Max(c.Level, 23), LevelIn(e.Kind));
            Assert.Equal(Math.Max(c.Level, 23), w.ArenaFighterLevel(c));
        }
        Assert.Equal("Vagues (3) · niveau 23", entries.Single(x => x.Id == "premier_sang").Kind);
        Assert.Equal("Duel · niveau 24", entries.Single(x => x.Id == "duel_gontran").Kind);
    }

    [Fact]
    public void Les_combattants_entrent_au_niveau_dit_par_le_panneau()
    {
        AdventureSession a = Loaded();
        WorldSession w = a.World;
        CombatEngine e = w.Zone.Engine;
        string hero = w.CombatantId;
        // Auprès d'Edwige (gradins → barrière).
        for (int k = 0; k < 1200 && w.CanUseArena() != ArenaRefusal.None; k++)
        {
            GroundVector me = e.View(hero).Position!.Value;
            double dx = -0.5 - me.X.Raw / 1e4, dz = -13 - me.Z.Raw / 1e4, d = Math.Sqrt(dx * dx + dz * dz);
            e.Submit(new CombatCommand(e.CurrentTick * 50, hero, new GroundVector(Fixed.FromRaw((long)(dx / d * 1e4)), Fixed.FromRaw((long)(dz / d * 1e4)))));
            a.Advance(0.05);
        }
        Assert.Equal(ArenaRefusal.None, w.StartArena("premier_sang"));
        int level = LevelIn(a.ArenaEntries().Single(x => x.Id == "premier_sang").Kind);
        for (int i = 0; i < 200 && !e.CombatantIds.Any(w.IsArenaFighter); i++) a.Advance(0.05);
        string[] wolves = e.CombatantIds.Where(w.IsArenaFighter).ToArray();
        Assert.Equal(2, wolves.Length);
        // Loup de la Fosse écrit au niveau 1 (170 PV, morsure 10) : +12 % de PV et +30 % de dégâts bruts par niveau au-dessus.
        foreach (string id in wolves)
        {
            Assert.StartsWith("loup_arene_", id, StringComparison.Ordinal);
            Assert.Equal(170L * (100 + 12 * (level - 1)) / 100, e.View(id).MaxHealth);
            AssailantSetup wolf = (AssailantSetup)e.JoinedCombatants.Single(c => c.Id == id);
            Assert.Equal(10L * (100 + 30 * (level - 1)) / 100, wolf.Attacks.Single().RawDamage);
        }
        Assert.Equal(618L, e.View(wolves[0]).MaxHealth);
    }
}
