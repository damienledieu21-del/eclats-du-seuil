using EdS.Data.Allies;
using EdS.Data.Saves;
using EdS.Data.Zones;
using EdS.Simulation.Engine;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23.9 (essai en jeu du 15 décembre 2026, build de main 765c817, sauvegarde d'essai « vallons-piege » : Bastion niveau 25, Gaspard et
/// Cendre actifs, reprise au pied des échelles de la mine des cristaux) : le héros immobile sur le point sûr, Gaspard et Cendre tombaient en
/// une vingtaine de secondes, sans qu'aucune créature ne les attaque. Rejoué sans Unity : « suivre » prenait le piège « cristaux
/// tranchants » (assaillant immortel de l'équipe des pièges, sans distance d'engagement, donc engagé d'emblée, à 12 m du héros, dans la
/// laisse) pour l'ennemi le plus proche ; ils allaient le frapper sans fin (4 310 dégâts sur un piège aux PV infinis) et ses lames
/// tournoyantes les abattaient (Cendre à 20,5 s, Gaspard à 22,5 s). Moteur 0.40.0 : un compagnon ne prend jamais de lui-même un ennemi aux
/// PV infinis. La règle était déjà écrite (MONDE.md, relecture de la PR #370 : « un compagnon ne vise jamais un piège ») mais son test
/// regardait la cible sélectionnée et l'ordre, pas la cible des attaques, dans une crypte dont tous les pièges ont une distance d'engagement.
/// </summary>
[Trait("Category", "World")]
public sealed class V3239CompagnonsMineTests
{
    private static WorldSession Mine()
    {
        ZoneDefinition zone = V321DonjonsMondeTests.Load("zone.mine_cristaux");
        var troop = new SavedCompanions(2, new[] { new SavedCompanion("companion.cendre"), new SavedCompanion("companion.gaspard") },
            new[] { "companion.gaspard", "companion.cendre" });
        WorldSession w = V321DonjonsMondeTests.Open(zone, V321DonjonsMondeTests.HeroAt(25).WithCompanions(troop));
        CompanionCatalog catalog = EdS.Data.Json.CompanionJsonReader.ReadFile(EdS.Data.Json.CompanionJsonReader.PathIn(DataDirectory)).Catalog!;
        w.UseCompanions(catalog);
        return w;
    }

    [Fact]
    public void Heros_immobile_au_pied_des_echelles_les_compagnons_ne_vont_pas_au_piege()
    {
        WorldSession w = Mine();
        Assert.Contains(w.Traps, t => t.Trap.Id == "cristaux_tranchants" && t.Combatant != null);
        long trapDamage = 0, onTraps = 0;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < 1200; i++)   // une minute, le héros ne bouge pas
        {
            w.Step();
            CombatEngine e = w.Zone.Engine;
            foreach (string id in w.CompanionsHere)
            {
                seen.Add(id);
                CombatantView c = e.View(id);
                Assert.False(c.CurrentTarget != null && w.IsTrap(c.CurrentTarget), $"{id} vise le piège {c.CurrentTarget} (tick {i})");
            }
            foreach (DealtDamage d in e.DealtLastTick)
            {
                if (w.IsTrap(d.Source) && e.View(d.Target).CompanionOwner != null) trapDamage += d.Amount;
                if (w.IsTrap(d.Target) && e.View(d.Source).CompanionOwner != null) onTraps += d.Amount;
            }
        }
        Assert.Equal(new[] { "cendre", "gaspard" }, seen.OrderBy(x => x, StringComparer.Ordinal));
        Assert.Equal((0L, 0L), (trapDamage, onTraps));
        CombatEngine end = w.Zone.Engine;
        foreach (string id in new[] { "gaspard", "cendre" })
        {
            CombatantView c = end.View(id);
            Assert.True(c.IsPresent && !c.IsDead, id + " est tombé");
            Assert.Equal(c.MaxHealth, c.Health);
        }
        Assert.False(w.Character.Companions.Find("companion.gaspard")!.Down);
        Assert.False(w.Character.Companions.Find("companion.cendre")!.Down);
        Assert.Equal(w.Zone.Engine.View(w.CombatantId).MaxHealth, w.Zone.Engine.View(w.CombatantId).Health);
    }
}
