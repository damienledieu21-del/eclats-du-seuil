using System.Text.Json;
using System.Text.Json.Nodes;
using EdS.Data.Characters;
using EdS.Data.Items;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Scenarios;
using EdS.Data.Zones;
using EdS.Domain.Combat;
using EdS.Domain.Numerics;
using EdS.Runtime;
using EdS.Simulation.Engine;
using EdS.TestSupport;
using EdS.World;
using static EdS.Data.Tests.GrandeCarteLieux;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.18 (décision de Damien du 11 décembre 2026) : au moins huit sortes de monstres par donjon, avec des créatures nouvelles. Dix-neuf
/// espèces nouvelles (<see cref="DungeonCreatures"/>), posées dans les treize zones des sept donjons des Vallons ; la crypte de la chapelle
/// gagne deux ailes pour les recevoir. Aucun format ne change : les créatures sont faites des mécanismes du moteur qui existent (cône, bande,
/// cercle, zone qui reste, charge, poussée, altérations, soutien aux alliés).
/// </summary>
[Trait("Category", "World")]
public sealed class V318CreaturesDonjonsTests
{
    private static readonly string Scenarios = Path.Combine(AppContext.BaseDirectory, "scenarios");

    private static ItemCatalog Items => ItemJsonReader.ReadFile(ItemJsonReader.PathIn(DataDirectory), ShippedData).Catalog!;

    private static CharacterProgression Progression => ProgressionJsonReader.ReadFile(ProgressionJsonReader.PathIn(DataDirectory), ShippedData).Progression!;

    /// <summary>Les sept donjons des Vallons et leurs zones (MONDE.md, section V3.18).</summary>
    public static readonly (string Name, string[] Zones)[] Dungeons =
    {
        ("Grotte de la cascade", new[] { "zone.grotte_cascade" }),
        ("Mines de la carrière", new[] { "zone.mine_galeries", "zone.mine_filons", "zone.mine_cristaux" }),
        ("Crypte de l'abbaye", new[] { "zone.crypte_abbaye", "zone.crypte_tombeau" }),
        ("Crypte de la chapelle", new[] { "zone.crypte_chapelle" }),
        ("Égouts du Bourg", new[] { "zone.egouts_collecteur", "zone.egouts_citerne" }),
        ("Galeries du Seuil", new[] { "zone.galeries_seuil", "zone.galeries_eclats" }),
        ("Grottes noyées", new[] { "zone.grottes_noyees_bassins", "zone.grottes_noyees_epaves" }),
    };

    private static readonly Lazy<Dictionary<string, ZoneDefinition>> Loaded = new(() => Dungeons.SelectMany(d => d.Zones).ToDictionary(id => id, id =>
    {
        ZoneLoadResult r = ZoneJsonReader.Read(File.ReadAllText(ZoneJsonReader.PathIn(DataDirectory, id)), Scenarios, ShippedData, Items);
        Assert.True(r.IsValid, id + " : " + r.Report);
        return r.Zone!;
    }));

    private static ZoneDefinition Zone(string id) => Loaded.Value[id];

    private static IEnumerable<ZoneDefinition> AllZones => Dungeons.SelectMany(d => d.Zones).Select(Zone);

    // V3.22 : les rares nommées (« _rare_ ») ont leurs propres tests.
    private static IEnumerable<AssailantSetup> Creatures(ZoneDefinition z) => z.Setup.Combatants.OfType<AssailantSetup>().Where(c => !c.Id.Contains("_rare_"));

    private static IEnumerable<CombatantSetup> Fighters(ZoneDefinition z) => z.Setup.Combatants.Concat(z.Chiefs.SelectMany(b => b.Forms));

    private static double Dist((double X, double Z) a, (double X, double Z) b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));

    private static readonly string[] OldSorts = { "araignee_cristal", "golem_cristal", "rat_geant", "rat", "loup_echo", "moine_echo", "bandit_arc", "bandit", "ours" };

    /// <summary>La sorte d'une créature : son espèce nouvelle, sinon l'espèce d'avant reconnue au début de son identifiant.</summary>
    private static string Sort(string id) =>
        DungeonCreatures.Of(id)?.Prefix ?? OldSorts.First(p => id.StartsWith(p, StringComparison.Ordinal));

    private static string[] SortsOf((string Name, string[] Zones) dungeon) =>
        dungeon.Zones.SelectMany(z => Creatures(Zone(z))).Select(c => Sort(c.Id)).Distinct().OrderBy(s => s, StringComparer.Ordinal).ToArray();

    // --- La décision : huit sortes par donjon, une signature par donjon -------------------------------------------------------------

    [Fact]
    public void Au_moins_huit_sortes_de_monstres_par_donjon()
    {
        // Sans compter les chefs. Le tableau est celui de MONDE.md (section V3.18).
        var expected = new Dictionary<string, string[]>
        {
            ["Grotte de la cascade"] = new[] { "araignee_cristal", "chauve_souris", "crapaud", "feu_follet", "loup_echo", "noye_echo", "ours", "salamandre" },
            ["Mines de la carrière"] = new[] { "araignee_cristal", "bandit", "bandit_arc", "bandit_brute", "chauve_souris", "feu_follet", "loup_echo", "mineur_echo", "molosse", "ours" },
            ["Crypte de l'abbaye"] = new[] { "chauve_souris", "feu_follet", "gisant", "moine_echo", "moine_echo_chantre", "moine_echo_chapelain", "moine_echo_copiste", "rampant", "rat" },
            ["Crypte de la chapelle"] = new[] { "chauve_souris", "feu_follet", "fossoyeur_echo", "gisant", "moine_echo", "moine_echo_copiste", "rampant", "rat", "rat_geant" },
            ["Égouts du Bourg"] = new[] { "bandit", "bandit_alchimiste", "bandit_arc", "bandit_brute", "crapaud", "loup_echo", "molosse", "noye_echo", "rat", "rat_geant" },
            ["Galeries du Seuil"] = new[] { "araignee_cristal", "eclat_vivant", "eveille_echo", "feu_follet", "golem_cristal", "loup_echo", "ours", "traqueur_envers" },
            ["Grottes noyées"] = new[] { "bandit", "bandit_arc", "bandit_brute", "crabe", "crapaud", "feu_follet", "loup_echo", "molosse", "noye_echo" },
        };
        Assert.Equal(7, Dungeons.Length);
        foreach (var dungeon in Dungeons)
        {
            string[] sorts = SortsOf(dungeon);
            Assert.True(sorts.Length >= 8, dungeon.Name + " : " + sorts.Length + " sortes");
            Assert.Equal(expected[dungeon.Name], sorts);
            // Des créatures nouvelles dans chaque donjon (au moins trois espèces nouvelles).
            Assert.True(sorts.Count(s => DungeonCreatures.All.Any(n => n.Prefix == s)) >= 3, dungeon.Name);
        }
        // Avant le V3.18 : 2, 4, 1, 0, 5, 4 et 3 sortes.
        Assert.Equal(new[] { 2, 4, 1, 0, 5, 4, 3 }, Dungeons.Select(d => d.Zones.SelectMany(z => Creatures(Zone(z))).Where(c => !V318TestData.Added(c.Id))
            .Select(c => Sort(c.Id)).Distinct().Count()));
        Assert.Equal(84, AllZones.SelectMany(Creatures).Count(c => V318TestData.Added(c.Id)));
    }

    [Fact]
    public void Chaque_donjon_a_sa_signature()
    {
        // Une espèce nouvelle qu'on ne trouve que là.
        var signatures = new Dictionary<string, string[]>
        {
            ["Grotte de la cascade"] = new[] { "salamandre" },
            ["Mines de la carrière"] = new[] { "mineur_echo" },
            ["Crypte de l'abbaye"] = new[] { "moine_echo_chantre", "moine_echo_chapelain" },
            ["Crypte de la chapelle"] = new[] { "fossoyeur_echo" },
            ["Égouts du Bourg"] = new[] { "bandit_alchimiste" },
            ["Galeries du Seuil"] = new[] { "eclat_vivant", "eveille_echo", "traqueur_envers" },
            ["Grottes noyées"] = new[] { "crabe" },
        };
        foreach (var dungeon in Dungeons)
        {
            string[] own = SortsOf(dungeon).Where(s => DungeonCreatures.All.Any(n => n.Prefix == s)
                && Dungeons.Where(o => o.Name != dungeon.Name).All(o => !SortsOf(o).Contains(s))).ToArray();
            Assert.Equal(signatures[dungeon.Name], own);
        }
        // Chacune des dix-neuf espèces sert au moins une fois.
        string[] used = AllZones.SelectMany(Creatures).Select(c => DungeonCreatures.Of(c.Id)?.Prefix).Where(p => p != null).Distinct().OrderBy(p => p, StringComparer.Ordinal).ToArray()!;
        Assert.Equal(DungeonCreatures.All.Select(s => s.Prefix).OrderBy(p => p, StringComparer.Ordinal), used);
        Assert.Equal(19, DungeonCreatures.All.Count);
    }

    // --- Règles des créatures ---------------------------------------------------------------------------------------------------

    private static string Shape(AssailantSetup c) => string.Join("|", new[]
    {
        c.Team, c.Health.ToString(), c.Armor.ToString(), c.MagicResistance.ToString(), c.StatusResistance.ToString(), c.FirstAttackMs.ToString(), c.IntervalMs.ToString(),
        c.Placement!.Radius.ToString(), c.Behavior!.MaxRange.ToString(), c.Behavior.MinRange.ToString(), c.Behavior.AggroRange.ToString(), c.Behavior.Pack.ToString(),
        c.Behavior.Encircle.ToString(),
    }.Concat(c.Attacks.Select(a => a.Id + ":" + a.RawDamage + ":" + a.DamageType + ":" + a.Shape + ":" + a.TelegraphMs + ":" + string.Join("+", a.Applies.Select(s => s.Status)))));

    [Fact]
    public void Une_espece_a_les_memes_regles_partout_et_un_role_a_elle()
    {
        var bySpecies = AllZones.SelectMany(Creatures).Where(c => DungeonCreatures.IsNew(c.Id)).GroupBy(c => DungeonCreatures.Of(c.Id)!.Prefix).ToList();
        Assert.Equal(19, bySpecies.Count);
        // Mêmes chiffres dans tous les donjons (le niveau du lieu les porte, comme pour les loups-échos et les ours).
        Assert.All(bySpecies, g => Assert.Single(g.Select(Shape).Distinct()));
        // Deux espèces n'ont jamais les mêmes règles ni le même rôle écrit.
        Assert.Equal(19, bySpecies.Select(g => Shape(g.First())).Distinct().Count());
        Assert.Equal(19, DungeonCreatures.All.Select(s => s.Role).Distinct().Count());
        Assert.Equal(19, DungeonCreatures.All.Select(s => s.Name).Distinct().Count());
        Assert.Equal(19, DungeonCreatures.All.Select(s => s.Model).Distinct().Count());

        AssailantSetup Of(string prefix) => bySpecies.Single(g => g.Key == prefix).First();
        double Aggro(string prefix) => Of(prefix).Behavior!.AggroRange!.Value.Raw / 1e4;
        // Embusqués : ils ne voient qu'à 5 m au plus ; le molosse flaire de loin.
        Assert.All(new[] { "salamandre", "rampant", "traqueur_envers" }, p => Assert.True(Aggro(p) <= 5, p));
        Assert.True(Aggro("molosse") >= 10);
        // À distance : ils reculent quand on approche.
        string[] ranged = { "bandit_alchimiste", "crapaud", "eclat_vivant", "feu_follet", "moine_echo_chantre", "moine_echo_copiste" };
        Assert.Equal(ranged, bySpecies.Where(g => g.First().Behavior!.MinRange > Fixed.Zero).Select(g => g.Key).OrderBy(k => k, StringComparer.Ordinal));
        // Essaims : peu de vie, en groupe de trois au moins (deux rampants sous la chapelle).
        Assert.All(new[] { "chauve_souris", "rampant" }, p => Assert.True(Of(p).Health <= 85 && Of(p).Behavior!.Pack, p));
        // Élites et gardes lourds : bien plus de vie que le loup-écho (160).
        Assert.All(new[] { "bandit_brute", "gisant", "moine_echo_chapelain", "eveille_echo" }, p => Assert.True(Of(p).Health >= 330, p));
        // Blindés : le crabe et le gisant.
        Assert.All(new[] { "crabe", "gisant" }, p => Assert.True(Of(p).Armor >= Fixed.FromInt(30), p));
        // Zones qui restent au sol : le crapaud-buffle et l'alchimiste.
        Assert.Equal(new[] { "bandit_alchimiste", "crapaud" }, bySpecies.Where(g => g.First().Attacks.Any(a => a.Shape == AttackShape.Persistent)).Select(g => g.Key)
            .OrderBy(k => k, StringComparer.Ordinal));
        // Soutien : le psaume du chantre protège tous ses alliés (altération posée sur « allAllies »).
        Assert.Contains(Of("moine_echo_chantre").Attacks.Single(a => a.Id == "psaume_des_morts").Applies, s => s.Status == "bastionAbsolute");
        Assert.DoesNotContain(bySpecies.Where(g => g.Key != "moine_echo_chantre").SelectMany(g => g.First().Attacks).SelectMany(a => a.Applies), s => s.Status == "bastionAbsolute");
        // Chaque altération d'ennemi sert : saignement, brûlure, ralentissement, fragilité, étourdissement.
        Assert.Equal(new[] { "bastionAbsolute", "bleed", "burn", "fragility", "freeze", "stun" },
            bySpecies.SelectMany(g => g.First().Attacks).SelectMany(a => a.Applies).Select(s => s.Status).Distinct().OrderBy(s => s, StringComparer.Ordinal));
    }

    // --- Places sûres ---------------------------------------------------------------------------------------------------------

    [Fact]
    public void Creatures_et_chefs_a_8_m_hors_d_aggro_et_hors_de_la_garde_des_portes()
    {
        // Règles des dessous (V2.45.1 et suivantes) pour toutes les créatures, d'avant et nouvelles : 8 m au moins de chaque porte, au-delà de
        // la garde des portes (12 m), hors de portée d'aggro de bord à bord (rayons, 0,5 m de marge).
        double hero = Math.Max(ZoneValidator.CharacterRadius.Raw / 1e4, 0.9);
        double guard = AdventureSession.RestSafety.Raw / 1e4;
        int pairs = 0;
        foreach (ZoneDefinition z in AllZones)
            foreach (Door d in z.Doors)
                foreach (CombatantSetup c in Fighters(z))
                {
                    double centre = Dist(P(c.Placement!.Position), P(d.Position));
                    Assert.True(centre >= 8, $"{z.Id} / {d.Id} : {c.Id}");
                    // La garde des portes vaut depuis les cryptes (V2.48) : exigée de toutes les créatures ajoutées (la grotte et la mine d'avant ne la suivaient pas).
                    if (V318TestData.Added(c.Id)) Assert.True(centre > guard, $"{z.Id} / {d.Id} : {c.Id} à {centre:0.##} m");
                    Fixed aggro = Assert.IsType<AssailantSetup>(c).Behavior!.AggroRange!.Value;
                    double edge = centre - c.Placement.Radius.Raw / 1e4 - hero;
                    Assert.True(edge > aggro.Raw / 1e4 + 0.5, $"{z.Id} / {d.Id} : {c.Id} à {edge:0.###} m de bord à bord");
                    pairs++;
                }
        Assert.True(pairs > 84 + 60);
    }

    [Fact]
    public void Creatures_nouvelles_dans_l_aire_loin_du_decor_des_autres_et_a_pied_de_l_entree()
    {
        foreach (ZoneDefinition z in AllZones)
        {
            var space = z.Setup.Space!;
            (double X, double Z) min = P(space.Min), max = P(space.Max);
            var flood = V228cSurfaceTests.Flood(space.Obstacles, min, max, P(z.SafePoints[0].Position), 0.5);
            var fighters = Fighters(z).ToList();
            foreach (AssailantSetup c in Creatures(z).Where(c => V318TestData.Added(c.Id)))
            {
                (double x, double zz) = P(c.Placement!.Position);
                double r = c.Placement.Radius.Raw / 1e4;
                Assert.True(x - r >= min.X + 0.5 && x + r <= max.X - 0.5 && zz - r >= min.Z + 0.5 && zz + r <= max.Z - 0.5, z.Id + " : " + c.Id + " au bord de l'aire");
                // Ni dans un mur, ni dans l'eau, ni sur un escalier : 0,5 m au moins entre son bord et tout obstacle.
                foreach (var o in space.Obstacles)
                    Assert.True(GroundRelief.PolygonDistance(o.Points.Select(P).ToList(), x, zz) >= r + 0.5, $"{z.Id} : {c.Id} contre {o.Id}");
                Assert.True(V228cSurfaceTests.Reaches(flood.Reached, min, (x, zz), 0.5), z.Id + " : " + c.Id + " hors d'atteinte");
                // Jamais l'une sur l'autre, et pas dans les pattes d'un chef (6 m).
                foreach (CombatantSetup other in fighters.Where(o => o.Id != c.Id))
                {
                    double gap = Dist((x, zz), P(other.Placement!.Position)) - r - other.Placement.Radius.Raw / 1e4;
                    Assert.True(gap >= 0.5, $"{z.Id} : {c.Id} et {other.Id}");
                }
                foreach (CombatantSetup form in z.Chiefs.SelectMany(b => b.Forms))
                    Assert.True(Dist((x, zz), P(form.Placement!.Position)) >= 6, $"{z.Id} : {c.Id} près de {form.Id}");
                // Sa population : elle revient, tenue en laisse.
                Population p = z.Populations.Single(q => q.Creature == c.Id);
                Assert.InRange(p.RespawnMs, 90_000, 300_000);
                Assert.True(p.LeashRange.Raw / 1e4 >= 10, c.Id);
            }
        }
    }

    [Fact]
    public void Toutes_les_equipes_d_un_niveau_sont_en_treve()
    {
        // Revue Codex de la PR #245 : deux équipes ennemies d'une même zone demandent une trêve (les monstres ne se battent pas entre eux).
        foreach (ZoneDefinition z in AllZones)
        {
            string[] teams = Fighters(z).Select(c => c.Team).Distinct().OrderBy(t => t, StringComparer.Ordinal).ToArray();
            for (int i = 0; i < teams.Length; i++)
                for (int j = i + 1; j < teams.Length; j++)
                    Assert.Contains(z.Setup.Truces, t => (t.A == teams[i] && t.B == teams[j]) || (t.A == teams[j] && t.B == teams[i]));
            Assert.All(z.Setup.Truces, t => Assert.True(teams.Contains(t.A) && teams.Contains(t.B) && t.A != t.B, z.Id));
        }
        // Les équipes : bêtes des cavernes, bandits et leurs molosses, échos, cristaux, rats, meute.
        Assert.Equal(new[] { "bandits", "cavernes", "choeur", "cristaux", "echos", "meute", "rats" },
            AllZones.SelectMany(Fighters).Select(c => c.Team).Distinct().OrderBy(t => t, StringComparer.Ordinal));
        Assert.All(AllZones.SelectMany(Creatures).Where(c => Sort(c.Id) is "chauve_souris" or "salamandre" or "crabe" or "crapaud"), c => Assert.Equal("cavernes", c.Team));
        Assert.All(AllZones.SelectMany(Creatures).Where(c => Sort(c.Id) is "molosse" or "bandit_brute" or "bandit_alchimiste"), c => Assert.Equal("bandits", c.Team));
        // Relecture indépendante de la PR #364 : le chantre et les copistes forment le « chœur », une équipe à part. Le psaume du chantre
        // (altération posée sur tous ses alliés, où qu'ils soient) ne protège donc que le chœur : jamais un chef, jamais les autres échos.
        Assert.All(AllZones.SelectMany(Creatures).Where(c => Sort(c.Id) is "moine_echo_chantre" or "moine_echo_copiste"), c => Assert.Equal("choeur", c.Team));
        Assert.All(AllZones.SelectMany(Creatures).Where(c => c.Team == "choeur"), c => Assert.True(Sort(c.Id) is "moine_echo_chantre" or "moine_echo_copiste", c.Id));
        Assert.DoesNotContain(AllZones.SelectMany(z => z.Chiefs).SelectMany(b => b.Forms), f => f.Team == "choeur");
        ZoneDefinition tombeau = Zone("zone.crypte_tombeau");
        Assert.All(tombeau.Chiefs.Single().Forms, f => Assert.Equal("echos", f.Team));
        Assert.Equal("choeur", Creatures(tombeau).Single(c => Sort(c.Id) == "moine_echo_chantre").Team);
    }

    // --- La crypte de la chapelle, agrandie -------------------------------------------------------------------------------------

    [Fact]
    public void Crypte_de_la_chapelle_deux_ailes_pour_ses_creatures()
    {
        ZoneDefinition crypte = Zone("zone.crypte_chapelle");
        Assert.Equal(((-30.0, -3.0), (30.0, 17.0)), (P(crypte.Setup.Space!.Min), P(crypte.Setup.Space!.Max)));
        Assert.Equal(new[] { ("crypte_de_la_chapelle", 6), ("ossuaire_des_humbles", 6), ("caveau_des_bedeaux", 7) }, crypte.Places.Select(p => (p.Id, p.MinLevel)));
        // La salle d'origine ne change pas : la dalle, le point sûr, le sacristain et son autel.
        Assert.Equal((0.0, -1.5), P(crypte.Doors.Single().Position));
        Assert.Equal((0.0, 0.0), P(crypte.SafePoints.Single().Position));
        Assert.Equal((0.0, 12.5), P(crypte.Chiefs.Single().Forms.Single().Placement!.Position));
        foreach (string id in new[] { "sarcophage_crypte_6", "gisant_crypte_7", "autel_crypte_2", "coffre_crypte_2" }) Assert.Contains(crypte.Setup.Space!.Obstacles, o => o.Id == id);
        // Deux passages de 3 m dans ses murs (z de 3 à 6), un vers chaque aile ; les pièces du kit de crypte seulement, sans grille.
        foreach (string side in new[] { "ouest", "est" })
        {
            var wall = crypte.Setup.Space!.Obstacles.Where(o => o.Id.StartsWith("mur_crypte_aile_" + side, StringComparison.Ordinal)).ToList();
            Assert.Equal(2, wall.Count);
            Assert.Equal(new[] { 3.0, 6.0 }, new[] { wall.Min(o => o.Points.Max(p => P(p).Z)), wall.Max(o => o.Points.Min(p => P(p).Z)) });
        }
        string[] kit = { "mur_crypte", "pilier_crypte", "gisant_crypte", "candelabre_crypte", "sarcophage_crypte", "ossuaire_crypte", "bougies_crypte", "autel_crypte", "coffre_crypte" };
        Assert.All(crypte.Setup.Space!.Obstacles, o => Assert.True(kit.Any(p => o.Id.StartsWith(p, StringComparison.Ordinal)), o.Id));
        Assert.Empty(CryptLooks.Arches(crypte.Setup.Space!.Obstacles));
        // Toutes ses créatures sont dans les ailes, aucune dans la salle du sacristain.
        Assert.Equal(15, Creatures(crypte).Count());
        Assert.All(Creatures(crypte), c => Assert.True(Math.Abs(P(c.Placement!.Position).X) > 8, c.Id));
    }

    // --- Butin ----------------------------------------------------------------------------------------------------------------

    /// <summary>V3.23.27 : table d'origine d'une table des grottes noyées (ses drops d'avant, plus les paliers des butins), sinon la table elle-même.</summary>
    internal static string? DrownedBase(string? loot) => loot switch
    {
        "loot.noyees.bandit_bassins" or "loot.noyees.bandit_epaves" => "loot.bandit",
        "loot.noyees.brute_bassins" => "loot.bandit_brute",
        "loot.noyees.echo_bassins" or "loot.noyees.echo_epaves" => "loot.echo",
        "loot.noyees.crabe_bassins" or "loot.noyees.crabe_epaves" => "loot.crabe",
        "loot.noyees.capitaine" => "loot.chef_des_bandits",
        _ => loot,
    };

    [Fact]
    public void Butin_des_creatures_nouvelles()
    {
        ItemCatalog items = Items;
        var expected = new Dictionary<string, string?>
        {
            ["chauve_souris"] = "loot.chauve_souris", ["salamandre"] = "loot.salamandre", ["crabe"] = "loot.crabe", ["crapaud"] = "loot.crapaud", ["molosse"] = null,
            ["bandit_brute"] = "loot.bandit_brute", ["bandit_alchimiste"] = "loot.bandit_alchimiste", ["noye_echo"] = "loot.echo", ["mineur_echo"] = "loot.mineur_echo",
            ["gisant"] = "loot.gisant", ["moine_echo_chantre"] = "loot.echo", ["moine_echo_copiste"] = "loot.echo", ["moine_echo_chapelain"] = "loot.chapelain",
            ["rampant"] = "loot.echo", ["fossoyeur_echo"] = "loot.mineur_echo", ["feu_follet"] = "loot.feu_follet", ["eclat_vivant"] = null,
            ["traqueur_envers"] = "loot.echo", ["eveille_echo"] = "loot.eveille_perdu",
        };
        foreach (Population p in AllZones.SelectMany(z => z.Populations).Where(p => DungeonCreatures.IsNew(p.Creature) && p.Rare is null))   // V3.22 : sauf les rares nommées
        {
            Assert.Equal(expected[DungeonCreatures.Of(p.Creature)!.Prefix], DrownedBase(p.Loot));   // V3.23.27 : les tables des grottes noyées gardent la leur
            if (p.Loot != null) Assert.True(items.TryGetLoot(p.Loot, out _), p.Loot);
        }
        // Les rats géants des cryptes n'ont pas l'anneau perdu des égouts ; les rats et les araignées restent sans butin.
        Assert.All(AllZones.SelectMany(z => z.Populations).Where(p => p.Creature.StartsWith("rat_geant_crypte", StringComparison.Ordinal)), p => Assert.Equal("loot.rat_geant_crypte", p.Loot));
        Assert.All(AllZones.SelectMany(z => z.Populations).Where(p => p.Rare is null && Sort(p.Creature) is "rat" or "araignee_cristal"), p => Assert.Null(p.Loot));   // V3.22 : sauf les rares nommées
        Assert.True(items.TryGetLoot("loot.rat_geant_crypte", out LootTable crypt));
        Assert.DoesNotContain(crypt.Drops, d => d.Item == "item.anneau_perdu_des_egouts");
        // Douze tables nouvelles, faites d'objets du catalogue ; quatre matériaux nouveaux, qui se revendent.
        string[] tables = { "loot.chauve_souris", "loot.salamandre", "loot.crabe", "loot.crapaud", "loot.bandit_brute", "loot.bandit_alchimiste", "loot.mineur_echo", "loot.gisant",
            "loot.chapelain", "loot.eveille_perdu", "loot.feu_follet", "loot.rat_geant_crypte" };
        JsonNode merchants = JsonNode.Parse(File.ReadAllText(Path.Combine(DataDirectory, "world", "merchants.json")))!;
        string values = merchants.ToJsonString();
        foreach (string id in tables)
        {
            Assert.True(items.TryGetLoot(id, out LootTable table), id);
            Assert.All(table.Drops, d => Assert.True(items.Item(d.Item) != null && d.Count >= 1 && d.ChancePercent is >= 1 and <= 100, id + " : " + d.Item));
            // Tirage par la clé de la mort, jamais par une horloge : la même clé donne le même butin.
            string Roll(string key) => string.Join(",", Loot.Roll(table, key).Select(r => r.Item + "x" + r.Count));
            Assert.Equal(Roll("zone.crypte_abbaye/1/death/gisant_crypte1"), Roll("zone.crypte_abbaye/1/death/gisant_crypte1"));
        }
        foreach ((string id, string name) in new[] { ("item.aile_de_chauve_souris", "Aile de chauve-souris"), ("item.peau_de_salamandre", "Peau de salamandre"),
                     ("item.pince_de_crabe", "Pince de crabe des roches"), ("item.glande_de_crapaud", "Glande de crapaud-buffle") })
        {
            ItemDefinition item = items.Item(id);
            Assert.Equal((name, ItemType.Material), (item.Name, item.Type));
            Assert.Contains("\"item\":\"" + id + "\",\"value\":", values);
        }
        // Sur cent morts d'un crabe, la pince tombe souvent mais pas toujours (60 % puis 20 %).
        Assert.True(items.TryGetLoot("loot.crabe", out LootTable crabe));
        int claws = Enumerable.Range(0, 100).Sum(i => Loot.Roll(crabe, "zone.grottes_noyees_bassins/" + i + "/death/crabe_noyees1").Sum(r => r.Count));
        Assert.InRange(claws, 50, 110);
    }

    // --- Apparences et noms -----------------------------------------------------------------------------------------------------

    [Fact]
    public void Apparences_de_repli_et_noms_des_creatures_nouvelles()
    {
        foreach (string id in AllZones.SelectMany(Creatures).Select(c => c.Id).Where(DungeonCreatures.IsNew).SelectMany(id => new[] { id, id + "_v3" }))
        {
            DungeonSpecies s = DungeonCreatures.Of(id)!;
            Assert.Equal(s.Fallback == DungeonFallback.Wolf ? StyleSlot.Wolf : StyleSlot.Character, StyleRules.ForCombatant(id, false));
            Assert.Equal(s.Height, StyleRules.BeastHeight(id));
            Assert.Equal(s.Voiced, StyleRules.Voiced(id));
            Assert.Equal(s.Model, DungeonCreatures.ModelOf(id));
            Assert.Equal(0, StyleRules.Cubs(id));
            Assert.False(StyleRules.IsRat(id) || StyleRules.IsCrystalCreature(id));
            // Rendu d'écho : celui de l'espèce, même revenue après sa mort ; les moines gardent celui des moines revenus.
            EchoKind echo = id.StartsWith("moine_echo", StringComparison.Ordinal) ? EchoKind.Returned : s.Echo;
            Assert.Equal(echo, EchoLooks.Of(id));
            Assert.Equal(echo, EchoLooks.Of(id, afterDeath: true));
            string name = DisplayNames.Of(id);
            Assert.False(name.Contains('_') || name.Any(char.IsDigit) || name.Length == 0, id + " : " + name);
        }
        // Corps humains : les bandits en bandits, les moines en robe, le gisant et l'Éveillé perdu en armes.
        Assert.Equal("bandit", StyleRules.CharacterOf("bandit_brute_mine1"));
        Assert.Equal("bandit", StyleRules.CharacterOf("bandit_alchimiste_egout2"));
        Assert.Equal(HumanOutfit.Clergy, HumanLooks.For("moine_echo_chantre_tombeau1", "moine_echo_chantre_tombeau1").Outfit);
        Assert.Equal(HumanOutfit.Guard, HumanLooks.OutfitOf("gisant", "gisant"));
        Assert.Equal(HumanOutfit.Guard, HumanLooks.OutfitOf("eveille", "eveille"));
        // Boules de lumière : jamais un corps ; les autres jamais des boules.
        Assert.Equal(new[] { "eclat_vivant", "feu_follet" }, DungeonCreatures.All.Where(s => s.Fallback == DungeonFallback.Orb).Select(s => s.Prefix).OrderBy(p => p, StringComparer.Ordinal));
        Assert.True(DungeonCreatures.IsOrb("feu_follet_grotte1_v2") && !DungeonCreatures.IsOrb("gisant_crypte1") && !DungeonCreatures.IsOrb("loup_echo_grotte1"));
        // Noms : celui de l'espèce, ou celui du lieu pour les bandits et leurs molosses.
        Assert.Equal("Chauve-souris des cavernes", DisplayNames.Of("chauve_souris_grotte2_v3"));
        Assert.Equal("Gisant relevé", DisplayNames.Of("gisant_chapelle1"));
        Assert.Equal("Brute des pilleurs", DisplayNames.Of("bandit_brute_mine1"));
        Assert.Equal("Brute des contrebandiers", DisplayNames.Of("bandit_brute_egout1_v2"));
        Assert.Equal("Molosse des pilleurs d'épaves", DisplayNames.Of("molosse_noyees1"));
        Assert.Equal("Alchimiste des contrebandiers", DisplayNames.Of("bandit_alchimiste_egout2"));
        Assert.Equal("Chantre revenu", DisplayNames.Of("moine_echo_chantre_tombeau1"));
        Assert.Equal("Traqueur de l'Envers", DisplayNames.Of("traqueur_envers_salle1"));
        Assert.Equal("Rat des cryptes", DisplayNames.Of("rat_crypte4"));
        Assert.Equal("Rat géant", DisplayNames.Of("rat_geant_crypte1"));
        Assert.Equal("Moine revenu", DisplayNames.Of("moine_echo_chapelle2"));
        Assert.Equal("Araignée de cristal", DisplayNames.Of("araignee_cristal_grotte1"));
        // Les créatures d'avant ne changent pas, et un nom proche n'est pas une espèce nouvelle.
        Assert.Null(DungeonCreatures.Of("loup_echo_grotte1"));
        Assert.Null(DungeonCreatures.Of("moine_echo_crypte1"));
        Assert.Null(DungeonCreatures.Of("bandit_mine_galerie1"));
        Assert.Null(DungeonCreatures.Of("crabes"));
        Assert.Null(DungeonCreatures.Of(null));
        Assert.Equal("moine_echo_copiste", DungeonCreatures.Of("MOINE_ECHO_COPISTE_chapelle1")!.Prefix);
        Assert.Equal("Loup-écho des galeries", DisplayNames.Of("loup_echo_galerie5_v2"));
        Assert.Equal(EchoKind.Night, EchoLooks.Of("loup_echo_mine1"));
        // Chaque attaque annoncée a son nom écrit.
        foreach (string attack in AllZones.SelectMany(Creatures).SelectMany(c => c.Attacks).Select(a => a.Id).Distinct())
        {
            string shown = DisplayNames.Attack(attack);
            Assert.False(shown.Contains('_') || shown.Length == 0, attack);
        }
        Assert.Equal("Fauchage de pierre", DisplayNames.Attack("fauchage_de_pierre"));
        Assert.Equal("Flaque d'acide", DisplayNames.Attack("flaque_acide"));
        Assert.Equal("Râle des noyés", DisplayNames.Attack("rale_des_noyes"));
    }

    // --- Le moteur les joue -----------------------------------------------------------------------------------------------------

    private static CombatSetup Trial()
    {
        ScenarioLoadResult result = ScenarioJsonReader.ReadFile(ScenarioPath("espace_creatures_donjons"), ShippedData);
        Assert.True(result.IsValid, result.Report.ToString());
        return result.Setup!;
    }

    [Fact]
    public void Scenario_d_essai_chaque_attaque_jouee_deterministe_et_rejouee()
    {
        // scenarios/espace_creatures_donjons.json : sept Éveillés, chacun face à trois espèces (dix-neuf en tout), douze secondes.
        CombatSetup setup = Trial();
        var log = new MemoryCombatLog();
        CombatEngine.Run(setup, log);
        var again = new MemoryCombatLog();
        CombatEngine.Run(Trial(), again);
        Assert.Equal(log.Lines, again.Lines);
        Assert.Equal(ReplayStatus.Identical, CombatLogReplayer.Replay(log.Lines.ToArray(), ShippedData).Status);
        List<JsonElement> events = log.Lines.Skip(1).Select(l => JsonDocument.Parse(l).RootElement.Clone()).ToList();
        string Kind(JsonElement e) => e.GetProperty("event").GetString()!;
        // Les règles de l'essai sont celles des donjons : mêmes chiffres, espèce par espèce.
        var trial = setup.Combatants.OfType<AssailantSetup>().ToDictionary(c => DungeonCreatures.Of(c.Id)!.Prefix, Shape);
        Assert.Equal(19, trial.Count);
        foreach (AssailantSetup c in AllZones.SelectMany(Creatures).Where(c => DungeonCreatures.IsNew(c.Id)))
            Assert.Equal(trial[DungeonCreatures.Of(c.Id)!.Prefix], Shape(c));
        // Chaque attaque de chaque espèce est lancée au moins une fois, et personne ne meurt en douze secondes.
        string[] started = events.Where(e => Kind(e) == "attackStarted").Select(e => e.GetProperty("attack").GetString()!).Distinct().OrderBy(a => a, StringComparer.Ordinal).ToArray();
        string[] all = setup.Combatants.OfType<AssailantSetup>().SelectMany(c => c.Attacks).Select(a => a.Id).Distinct().OrderBy(a => a, StringComparer.Ordinal).ToArray();
        Assert.Equal(all, started);
        Assert.Equal(38, all.Length);
        Assert.DoesNotContain(events, e => Kind(e) == "died");
        // Les altérations sont posées : sur les Éveillés (saignement, brûlure, ralentissement, fragilité, étourdissement) et, pour le psaume
        // du chantre, sur ses alliés du chœur seulement (relecture indépendante : jamais les autres échos, donc jamais un chef).
        var applied = events.Where(e => Kind(e) == "stateApplied").Select(e => (State: e.GetProperty("state").GetString()!, On: e.GetProperty("combatant").GetString()!)).ToList();
        foreach (string state in new[] { "bleed", "burn", "freeze", "fragility", "stun" })
            Assert.Contains(applied, a => a.State == state && a.On.StartsWith("eveille_", StringComparison.Ordinal) && !a.On.StartsWith("eveille_echo", StringComparison.Ordinal));
        var warded = applied.Where(a => a.State == "bastionAbsolute").Select(a => a.On).Distinct().ToList();
        Assert.Equal(new[] { "moine_echo_chantre1", "moine_echo_copiste1" }, warded.OrderBy(id => id, StringComparer.Ordinal));   // le chœur seulement
        Assert.All(warded, id => Assert.Equal("choeur", setup.Combatants.Single(c => c.Id == id).Team));
        // Les zones qui restent au sol frappent plusieurs fois.
        Assert.Contains(events, e => Kind(e) == "attackStarted" && e.GetProperty("attack").GetString() == "flaque_acide" && e.GetProperty("pulses").GetInt32() == 5);
        Assert.Contains(events, e => Kind(e) == "attackStarted" && e.GetProperty("attack").GetString() == "feu_gregeois" && e.GetProperty("pulses").GetInt32() == 6);
        // Les charges partent (salamandre, molosse, traqueur).
        Assert.True(events.Count(e => Kind(e) == "charged") >= 3);
    }

    [Fact]
    public void Dans_chaque_niveau_toutes_les_creatures_sont_la_a_l_arrivee()
    {
        foreach (ZoneDefinition z in AllZones)
        {
            var w = new WorldSession(new WorldSave(z.Id, 0, 0, Array.Empty<string>(), PlayerCharacters.Create("bastion", "class.bastion", Progression)), z, ShippedData, Progression, Items);
            for (int i = 0; i < 40; i++) w.Step();
            // V3.21 : le fantôme de la crypte (une créature de la nuit, à ses heures) n'est pas là de jour, à 8 h.
            Assert.All(z.Populations.Where(p => p.Hours is null && !p.Summoned), p => Assert.True(w.Zone.Engine.View(p.Creature).IsPresent, z.Id + " : " + p.Creature));   // V3.22 : une rare nommée vient par son catalogue
            // Au calme à l'entrée : personne n'est engagé contre le héros, qui garde toute sa vie.
            CombatantView hero = w.Zone.Engine.View(w.CombatantId);
            Assert.Equal(hero.MaxHealth, hero.Health);
        }
    }

    // --- Le modèle du gisant relevé (Tripo) et l'atelier -------------------------------------------------------------------------

    private static string Repo(params string[] path) => Path.Combine(new[] { Lot93UnityPackageTests.Root }.Concat(path).ToArray());

    [Fact]
    public void Gisant_releve_modele_livre_avec_ses_animations()
    {
        Assert.Contains("gisant_releve", DungeonCreatures.MadeModels);   // V3.18.1 : les autres modèles sont faits aussi (V3181ModelesTests)
        string folder = Repo("unity", DungeonCreatures.AssetFolder);
        foreach (string file in new[] { "gisant_releve.fbx", "gisant_releve_couleur.jpg", "gisant_releve_normale.png" })
            Assert.True(new FileInfo(Path.Combine(folder, file)).Length > 50_000, file);
        // Seuls les modèles attendus sont dans le dossier (un fichier d'un autre nom ne serait jamais pris).
        Assert.All(Directory.GetFiles(folder, "*.fbx").Select(Path.GetFileNameWithoutExtension), n => Assert.Contains(n, DungeonCreatures.Models));
        JsonNode measure = JsonNode.Parse(File.ReadAllText(Repo("scripts", "atelier", "donjons", "mesures.json")))!["gisant_releve"]!;
        Assert.Equal(DungeonCreatures.Of("gisant_crypte1")!.Height, (double)measure["taille"]![2]!);
        Assert.InRange((int)measure["triangles"]!, 5_000, 20_000);
        Assert.True((int)measure["os"]! >= 20 && (bool)measure["relief"]!);
        // Quatre prises au nom que choisit StyleRules.Clip : attente, marche (sur place), attaque, mort.
        string[] takes = measure["prises"]!.AsObject().Select(p => p.Key).ToArray();
        Assert.Equal(new[] { "Idle", "Walk", "Attack", "Death" }, takes);
        Assert.Equal("Idle", StyleRules.Clip(takes.Select(t => "gisant_releve|" + t), StyleMotion.Idle)!.Split('|')[1]);
        Assert.Equal("Walk", StyleRules.Clip(takes.Select(t => "gisant_releve|" + t), StyleMotion.Walk)!.Split('|')[1]);
        Assert.Equal("Attack", StyleRules.Clip(takes.Select(t => "gisant_releve|" + t), StyleMotion.Attack)!.Split('|')[1]);
        Assert.Equal("Death", StyleRules.Clip(takes.Select(t => "gisant_releve|" + t), StyleMotion.Death)!.Split('|')[1]);
        Assert.True(StyleRules.Loops("gisant_releve|Idle") && StyleRules.Loops("gisant_releve|Walk") && !StyleRules.Loops("gisant_releve|Attack") && !StyleRules.Loops("gisant_releve|Death"));
        Assert.NotNull(measure["prises"]!["Walk"]!["derive_retiree"]);   // la marche de Tripo avançait : rendue sur place
        // Branchements dans Unity : modèle pris par son nom, boule de lumière, préparation de l'éditeur.
        Assert.Contains("Resources.Load<GameObject>(DungeonCreatures.Folder + dungeon.Model)", File.ReadAllText(Repo("unity", "Assets", "EdS", "Game", "StyleLook.cs")));
        Assert.Contains("DungeonCreatureLook.Orb(body, id)", File.ReadAllText(Repo("unity", "Assets", "EdS", "Game", "ArenaView.cs")));
        Assert.Contains("DungeonCreatureLook.Orb(body, m.Id)", File.ReadAllText(Repo("unity", "Assets", "EdS", "Game", "SectorCrowdView.cs")));
        // Relecture indépendante de la PR #364 : aucune matière par créature (copies partagées par espèce, rendues avec la vue).
        string looks = File.ReadAllText(Repo("unity", "Assets", "EdS", "Game", "DungeonCreatureLook.cs"));
        Assert.Contains("DungeonCreatureLook.Tint(look, dungeon);", File.ReadAllText(Repo("unity", "Assets", "EdS", "Game", "StyleLook.cs")));
        Assert.Contains("StyleLook.Retint(look,", looks);
        Assert.Contains("OrbMaterials.TryGetValue(color, out Material shared)", looks);
        Assert.DoesNotContain(".materials", looks);
        Assert.Contains("DungeonCreatureLook.Release();", File.ReadAllText(Repo("unity", "Assets", "EdS", "Game", "ArenaView.cs")));
        Assert.Contains("DungeonCreaturePieces(notes);", File.ReadAllText(Repo("unity", "Assets", "EdS", "Editor", "EdsStyle.cs")));
    }

    [Fact]
    public void Atelier_fiches_depenses_et_estimation_des_credits()
    {
        JsonNode sheets = JsonNode.Parse(File.ReadAllText(Repo("scripts", "atelier", "donjons", "modeles.json")))!;
        // V3.18.1 : les fiches des chefs (« chef », sans « creature ») sont dans le même fichier ; elles ont leurs tests (V3181ModelesTests).
        var models = sheets["modeles"]!.AsArray().Where(m => m!["creature"] != null).ToList();
        string style = (string)sheets["style"]!;
        // Une fiche par espèce, au nom de son modèle ; le feu follet n'en a pas (boule de lumière faite par le code).
        Assert.Equal(DungeonCreatures.All.Where(s => s.Prefix != "feu_follet").Select(s => (s.Prefix, s.Model, s.Height)).OrderBy(s => s.Prefix, StringComparer.Ordinal),
            models.Select(m => ((string)m!["creature"]!, (string)m["nom"]!, (double)m["hauteur"]!)).OrderBy(s => s.Item1, StringComparer.Ordinal));
        Assert.All(models, m => Assert.True(((string)m!["description"]! + " " + style).Length <= 1024, (string)m["code"]!));
        Assert.Contains("gisant_releve", models.Where(m => (string)m!["etat"]! == "fait").Select(m => (string)m!["nom"]!));
        // Dépenses réelles : une seule créature, 95 crédits sur les 160 (modèle 20, squelette 25, cinq animations à 10 dont une écartée).
        JsonNode spent = JsonNode.Parse(File.ReadAllText(Repo("scripts", "atelier", "donjons", "depenses.json")))!;
        Assert.Equal(95, (int)spent["total"]!);
        Assert.Equal(95, spent["taches"]!.AsArray().Sum(t => (int)t!["credits"]!));
        Assert.All(spent["taches"]!.AsArray(), t => Assert.Equal(("D01", "success"), ((string)t!["code"]!, (string)t["etat"]!)));
        Assert.True((int)spent["total"]! <= 160);
        // Estimation du reste (PR, MONDE.md) : 20 par modèle, 25 par squelette, 10 par animation.
        int model = (int)sheets["prix"]!["modele"]!, rig = (int)sheets["prix"]!["rig"]!, take = (int)sheets["prix"]!["animation"]!;
        Assert.Equal((20, 25, 10), (model, rig, take));
        int Cost(JsonNode m) => model + (m["rig"] != null ? rig : 0) + take * m["prises"]!.AsArray().Count;
        // V3.18.1 : les dix-sept autres sont faites ; l'estimation du V3.18 était de 1 160 crédits, le prix des fiches finales est de 1 135
        // (la chauve-souris n'a pas de squelette chez Tripo : 25 de moins), les essais refaits en plus (depenses.json, « v3181 »).
        var others = models.Where(m => (string)m!["code"]! != "D01").ToList();
        Assert.Equal(17, others.Count);
        Assert.Equal(1135, others.Sum(m => Cost(m!)));
        Assert.Equal(new[] { 20, 55, 85 }, others.Select(m => Cost(m!)).Distinct().OrderBy(c => c));
        // Aucun secret dans l'atelier : la clé est lue dans un fichier hors du dépôt, jamais écrite.
        foreach (string file in Directory.GetFiles(Repo("scripts", "atelier", "donjons")))
        {
            string text = File.ReadAllText(file);
            Assert.DoesNotContain("tsk_", text);
            Assert.DoesNotContain("Bearer tsk", text);
        }
    }
}
