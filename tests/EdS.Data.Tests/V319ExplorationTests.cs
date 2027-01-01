using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using EdS.Data.Collections;
using EdS.Data.Exploration;
using EdS.Data.Items;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Validation;
using EdS.Data.Zones;
using EdS.Domain.Combat;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Domain.Stats;
using EdS.Runtime;
using EdS.Simulation.Engine;
using EdS.World;
using Xunit;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.19 (chantier 25 du plan jusqu'à l'alpha, plan des Vallons au max) : exploration récompensée. Catalogue <c>exploration.json</c>
/// (version 1) et son validateur unique à chemin précis ; moteur d'énigmes pur et déterministe (<see cref="PuzzleRules"/>) ; sauvegarde
/// v35 (<c>character.exploration</c>) ; trésors cachés, pierres gravées, cartes au trésor, énigmes et chasses dans une session du monde, avec
/// leurs refus atomiques ; l'aventure (touche d'action, carnet, marques à dessiner).
/// </summary>
[Trait("Category", "World")]
public sealed class V319ExplorationTests : IDisposable
{
    private static readonly WorldClock Clock = new(50);
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v319_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private static IReadOnlyList<ZoneDefinition> Linked { get; } = new[] { GrandeCarteLieux.Vallons.Value }.Concat(V16TestData.Interiors).ToList();

    private static string Shipped => File.ReadAllText(ExplorationJsonReader.PathIn(DataDirectory));

    private static ExplorationLoadResult Read(Action<JsonObject>? mutate = null)
    {
        JsonObject root = JsonNode.Parse(Shipped)!.AsObject();
        mutate?.Invoke(root["data"]!.AsObject());
        return ExplorationJsonReader.Read(root.ToJsonString(), Linked, ItemsCatalog, Texts);
    }

    private static ExplorationBook Book { get; } = Read().Book!;

    // --- Données et formats -----------------------------------------------------------------------------------------------

    [Fact]
    public void Donnees_livrees_valides_versions_schemas_et_textes()
    {
        ExplorationLoadResult r = Read();
        Assert.True(r.IsValid, r.Report.ToString());
        Assert.Equal((2, 50, 35), (ExplorationValidator.CurrentSchemaVersion, SaveValidator.CurrentSchemaVersion, SaveValidator.ExplorationSince));   // V3.20 : la forge poussée prend la 36   // V3.22 : rares nommées et arène du camp
        Assert.Equal((35, 17, 6, 16, 5, 7, 13), (Book.Treasures.Count, Book.Stones.Count, Book.Maps.Count, Book.Puzzles.Count, Book.Hunts.Count, Book.Bells.Count, Book.Echoes.Count));   // V3.24.1 : sept cloches, deux énigmes et la salle cachée
        Assert.True(MiniJsonSchema.Load(Path.Combine(AppContext.BaseDirectory, "data", "schemas", "exploration.schema.json")).IsValid(JsonDocument.Parse(Shipped).RootElement));
        // Rangs : du premier à 0 au dernier, atteint avec tout le catalogue (« Grand Cartographe des Vallons »).
        Assert.Equal(0, Book.Ranks[0].At);
        Assert.Equal(Book.All.Count, Book.Ranks[^1].At);
        Assert.Equal("Grand Cartographe des Vallons", Texts.Get(Book.Ranks[^1].Name));
        // Les Vallons, l'Envers et les dessous ont chacun leurs découvertes ; les quatre genres d'énigmes sont là.
        Assert.Contains(Book.All, d => d.Zone == "zone.envers_vallons");
        Assert.Contains(Book.All, d => d.Zone == "zone.crypte_chapelle");
        Assert.Contains(Book.All, d => d.Zone == "zone.mine_filons");
        Assert.Equal(new[] { PuzzleKind.Sequence, PuzzleKind.Rotate, PuzzleKind.Toggle, PuzzleKind.Pairs }, Book.Puzzles.Select(p => p.PuzzleKind).Distinct().OrderBy(k => k));
        // Chaque carte au trésor s'obtient : dans un trésor, une énigme, une chasse, ou chez un marchand.
        IEnumerable<string> given = Book.All.SelectMany(d => d.Rewards.Items.Select(i => i.Item));
        foreach (TreasureMap m in Book.Maps)
            Assert.True(given.Contains(m.Item) || ShippedMerchants.Merchants.Any(x => x.Offers.Any(o => o.Item == m.Item)), m.Id);
        // Aucune découverte ne donne sa propre carte, ni une carte qu'on ne peut avoir qu'après elle (pas de boucle) : vérifié par le validateur
        // pour les découvertes requises ; ici, chaque énigme a au moins deux coups et une solution.
        Assert.All(Book.Puzzles, p => Assert.InRange(p.Shortest, PuzzleRules.MinMoves, 64));
        // Les cartes ne s'empilent pas et sont des objets du catalogue ; les nouvelles récompenses ont leur icône cherchée.
        Assert.All(Book.Maps, m => Assert.Equal(1, ItemsCatalog.Item(m.Item).Stack));
        Assert.Equal(393, ItemsCatalog.Items.Count);   // V3.25.6 : le banc des noces ; V3.25.1 : la lettre cachetée de Bérenger ; V3.24.6d : cinq pièces de la poissonnerie et du comptoir, l'enseigne du maître artisan ; V3.24.6c : neuf pièces de la menuiserie et du lapidaire ; V3.24.8 : l'épée de bois du prince ; V3.24.6b : forge-armurerie et officine (7 objets) ; V3.24.9 : le cadre des Vallons ; V3.24.5 : la pierre foudroyée ; V3.24.6 : pain bénit, galette des Lanternes, pièce montée ; V3.24.2 : le marteau de Brisaille ; V3.23.27 : 38 objets des dessous et des plats de saison ; V3.24.1 : le sifflet du Cerf d'Aube et la chanson du colporteur   // V3.23 : deux poissons de la glace et trois objets du procès de Mâchefer ; V3.17 (236), les dix objets de l'exploration et les vingt-quatre de la forge poussée (V3.20), l'Éclat d'Érance et le livre du frère Gaucelin (V3.21)   // V3.22 : rares nommées et arène du camp
    }

    public static IEnumerable<object[]> Refus() => new[]
    {
        R("zone_inconnue", d => d["treasures"]![0]!["zone"] = "zone.ailleurs", "$.data.treasures[0].zone"),
        R("place_dans_un_obstacle", d => d["stones"]![0]!["position"] = new JsonArray(28, 68), "$.data.stones[0].position"),
        R("texte_absent", d => d["stones"]![1]!["text"] = "text.v319.inconnu", "$.data.stones[1].text"),
        R("fouille_d_une_pierre", d => d["stones"]![5]!["legible"]!["search"] = true, "$.data.stones[5].legible.search"),
        R("moment_inconnu", d => d["treasures"]![2]!["hidden"]!["phases"] = new JsonArray("midi"), "$.data.treasures[2].hidden.phases[0]"),
        R("decouverte_requise_inconnue", d => d["treasures"]![1]!["hidden"]!["requires"] = new JsonArray("stone.inconnue"), "$.data.treasures[1].hidden.requires[0]"),
        R("decouverte_se_requiert", d => d["treasures"]![1]!["hidden"]!["requires"] = new JsonArray("treasure.cache_des_seuillards"), "$.data.treasures[1].hidden.requires[0]"),
        R("objet_inconnu", d => d["treasures"]![0]!["rewards"]!["items"]![0]!["item"] = "item.inconnu", "$.data.treasures[0].rewards.items[0].item"),
        R("tresor_sans_recompense", d => d["treasures"]![0]!["rewards"] = new JsonObject(), "$.data.treasures[0].rewards"),
        R("indice_sans_cachette", d => d["treasures"]![0]!["clue"] = "text.v319.treasure.cache_des_seuillards.clue", "$.data.treasures[0].clue"),
        R("carte_empilable", d => d["maps"]![0]!["item"] = "item.eclat_de_seuil", "$.data.maps[0].item"),
        R("carte_rayon_11", d => d["maps"]![0]!["radius"] = 11, "$.data.maps[0].radius"),
        R("ordre_absent", d => d["puzzles"]![0]!.AsObject().Remove("solution"), "$.data.puzzles[0].solution"),
        R("ordre_element_inconnu", d => d["puzzles"]![0]!["solution"]![0] = "soleil", "$.data.puzzles[0].solution[0]"),
        R("pierre_9_faces", d => d["puzzles"]![1]!["elements"]![0]!["faces"] = 9, "$.data.puzzles[1].elements[0].faces"),
        R("lien_vers_soi", d => d["puzzles"]![1]!["elements"]![0]!["links"] = new JsonArray("or"), "$.data.puzzles[1].elements[0].links[0]"),
        R("plaques_deja_resolues", d => { foreach (JsonNode? e in d["puzzles"]![2]!["elements"]!.AsArray()) e!["initial"] = 1; }, "$.data.puzzles[2]"),
        R("symbole_seul", d => d["puzzles"]![4]!["elements"]![0]!["pair"] = "autre", "$.data.puzzles[4].elements"),
        R("leurres_trop_nombreux", d => d["puzzles"]![3]!["solution"] = new JsonArray("toi", "qui"), "$.data.puzzles[3].elements"),
        R("element_trop_loin", d => d["puzzles"]![0]!["elements"]![0]!["position"] = new JsonArray(60, 0), "$.data.puzzles[0].elements[0].position"),
        R("bete_inconnue", d => d["hunts"]![0]!["beast"] = "loup_geant", "$.data.hunts[0].beast"),
        R("trace_trop_loin", d => d["hunts"]![0]!["steps"]![1]!["position"] = new JsonArray(-40, -70), "$.data.hunts[0].steps[1].position"),
        R("taniere_loin_de_la_bete", d => d["hunts"]![1]!["den"]!["position"] = new JsonArray(40, 140), "$.data.hunts[1].den.position"),
        R("premier_rang", d => d["ranks"]![0]!["at"] = 1, "$.data.ranks[0].at"),
        R("rangs_en_desordre", d => d["ranks"]![2]!["at"] = 2, "$.data.ranks[2].at"),
        R("champ_inconnu", d => d["treasures"]![0]!["bonus"] = 1, "$.data.treasures[0].bonus"),
    };

    private static object[] R(string name, Action<JsonObject> mutate, string path) => new object[] { name, mutate, path };

    [Theory]
    [MemberData(nameof(Refus))]
    public void Refus_au_chemin_precis(string name, Action<JsonObject> mutate, string path)
    {
        ExplorationLoadResult r = Read(mutate);
        Assert.False(r.IsValid, name);
        Assert.Contains(r.Report.Errors, e => e.Path == path);
    }

    [Fact]
    public void Donnees_reduites_sans_l_Envers_laissent_ses_decouvertes_de_cote()
    {
        // Sans l'Envers parmi les zones reliées (une porte retirée) : refusé en lecture stricte, au chemin précis ; dans l'aventure, ses
        // découvertes (et celles qui les requièrent, l'urne des âmes après la pierre de Celui-qui-Attend) sont laissées de côté.
        var without = Linked.Where(z => z.Id != "zone.envers_vallons").ToList();
        ExplorationLoadResult strict = ExplorationJsonReader.Read(Shipped, without, ItemsCatalog, Texts);
        Assert.False(strict.IsValid);
        Assert.Contains(strict.Report.Errors, e => e.Path == "$.data.stones[11].zone");
        string path = Path.Combine(_folder, "exploration.json");
        Directory.CreateDirectory(_folder);
        File.WriteAllText(path, Shipped);
        ExplorationLoadResult lenient = ExplorationJsonReader.ReadFile(path, without, ItemsCatalog, Texts, skipUnlinked: true);
        Assert.True(lenient.IsValid, lenient.Report.ToString());
        Assert.DoesNotContain(lenient.Book!.All, d => d.Zone == "zone.envers_vallons");
        Assert.Null(lenient.Book.TreasureOf("urne_des_ames"));
        // V3.24.1 : la salle des Sept Couronnes (dans les Vallons) requiert la cloche de l'Envers : laissée de côté aussi, et le Cerf d'Aube avec.
        Assert.Equal(Book.All.Count - Book.All.Count(d => d.Zone == "zone.envers_vallons") - 1, lenient.Book.All.Count);
        Assert.Null(lenient.Book.Crowns);
    }

    [Fact]
    public void Recompenses_d_equipement_nommees_et_bornees()
    {
        // Relecture indépendante de la PR #366 : les quatre pièces d'équipement ajoutées par la V3.19, données par l'exploration, sont
        // « nommées » (hors de l'équipement « typique » des tests d'équilibre) ; en échange, aucune ne fixe un nouveau plafond : stat par stat,
        // pas plus que la meilleure pièce nommée déjà au jeu (tout emplacement), et au total pas plus que la meilleure pièce nommée de son
        // emplacement. (Les autres pièces données, l'amulette de l'aube, la relique de la chapelle, le pendentif du lac, étaient déjà au jeu.)
        string[] expected = { "item.bague_du_pisteur", "item.boussole_des_seuillards", "item.cape_du_cartographe", "item.collier_des_sept_couronnes" };
        var given = new HashSet<string>(Book.All.SelectMany(d => d.Rewards.Items).Select(r => r.Item), StringComparer.Ordinal);
        ItemDefinition[] rewards = expected.Select(ItemsCatalog.Item).ToArray();
        Assert.All(rewards, r => Assert.Contains(r.Id, given));
        Assert.All(rewards, r => Assert.Equal(ItemType.Equipment, r.Type));
        List<ItemDefinition> others = ItemsCatalog.Items.Where(i => i.Type == ItemType.Equipment && i.Named && !expected.Contains(i.Id)).ToList();
        int Total(GearBonus b) => Enumerable.Range(0, GearBonus.Fields.Count).Sum(f => b[f]);
        foreach (ItemDefinition r in rewards)
        {
            Assert.True(r.Named, r.Id);
            for (int f = 0; f < GearBonus.Fields.Count; f++)
                Assert.True(r.Bonus[f] <= others.Max(o => o.Bonus[f]), $"{r.Id} : {GearBonus.Fields[f]} {r.Bonus[f]}");
            Assert.True(Total(r.Bonus) <= others.Where(o => o.Slot == r.Slot).Max(o => Total(o.Bonus)), $"{r.Id} : total {Total(r.Bonus)}");
        }
    }

    /// <summary>Les places à atteindre d'une découverte : les éléments d'une énigme, les traces et la tanière d'une chasse, sinon sa place.</summary>
    private static IEnumerable<(string Name, GroundVector Position)> Spots(Discovery d) => d switch
    {
        Puzzle p => p.Elements.Select(e => (d.Key + "." + e.Id, e.Position)),
        Hunt h => h.Steps.Select((s, i) => (d.Key + ".trace" + i, s.Position)).Append((d.Key + ".taniere", h.Den.Position)),
        _ => new[] { (d.Key, d.Position) },
    };

    [Fact]
    public void Lieux_gardes_mais_jamais_sous_une_creature()
    {
        // Relecture indépendante de la PR #366 : un lieu peut être gardé (sujet 30), mais aucune créature n'apparaît sur lui (au moins 1,5 m
        // entre sa place de départ et chaque place à atteindre : emprises de la créature et du personnage, plus une marge).
        const decimal Apart = 1.5m;
        var near = new List<string>();
        foreach (Discovery d in Book.All)
        {
            ZoneDefinition zone = Linked.Single(z => z.Id == d.Zone);
            foreach ((string name, GroundVector at) in Spots(d))
                foreach (CombatantSetup c in zone.Setup.Combatants)
                    if (c is AssailantSetup && c.Placement is CombatantPlacement place && !ExplorationValidator.Beyond(at, place.Position, Apart))
                        near.Add($"{name} : {c.Id}");
        }
        Assert.Empty(near);
        // Les deux cas relevés restent gardés, à quelques mètres : l'écho du cloître près du reliquaire, l'archer près du mot « pas ».
        double Gap(GroundVector a, GroundVector b) => Math.Sqrt(Math.Pow((a.X.Raw - b.X.Raw) / 1e4, 2) + Math.Pow((a.Z.Raw - b.Z.Raw) / 1e4, 2));
        GroundVector Spawn(string id) => GrandeCarteLieux.Vallons.Value.Setup.Combatants.Single(c => c.Id == id).Placement!.Position;
        Assert.InRange(Gap(Book.TreasureOf("reliquaire_du_cloitre")!.Position, Spawn("echo_abbaye1")), 3, 6);
        Assert.InRange(Gap(Book.PuzzleOf("phrase_de_la_tour")!.Elements.Single(e => e.Id == "pas").Position, Spawn("archer2")), 3, 6);
    }

    [Fact]
    public void Decouvertes_requises_en_boucle_refusees()
    {
        ExplorationLoadResult r = Read(d =>
        {
            d["stones"]![5]!["legible"]!["requires"] = new JsonArray("treasure.cache_des_seuillards");   // la pierre requiert la cache, qui la requiert
        });
        Assert.False(r.IsValid);
        Assert.Contains(r.Report.Errors, e => e.Code == ValidationCode.InvalidValue && e.Message.Contains("boucle", StringComparison.Ordinal));
    }

    // --- Moteur d'énigmes ---------------------------------------------------------------------------------------------------

    /// <summary>Un plus court chemin vers la solution (parcours en largeur sur les coups), pour jouer une énigme jusqu'au bout.</summary>
    private static List<int> SolutionOf(Puzzle p)
    {
        var start = PuzzleRules.Initial(p);
        var seen = new Dictionary<PuzzleState, List<int>> { [start] = new List<int>() };
        var queue = new Queue<PuzzleState>();
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            PuzzleState s = queue.Dequeue();
            for (int e = 0; e < p.Elements.Count; e++)
            {
                PuzzleMove move = PuzzleRules.Apply(p, s, e, out PuzzleState next);
                if (move == PuzzleMove.Refused || seen.ContainsKey(next)) continue;
                var path = new List<int>(seen[s]) { e };
                if (move == PuzzleMove.Solved) return path;
                seen[next] = path;
                queue.Enqueue(next);
            }
        }
        throw new Xunit.Sdk.XunitException("sans solution : " + p.Id);
    }

    [Fact]
    public void Moteur_d_enigmes_proprietes_sur_les_enigmes_livrees()
    {
        foreach (Puzzle p in Book.Puzzles)
        {
            PuzzleState start = PuzzleRules.Initial(p);
            Assert.False(PuzzleRules.IsSolved(p, start), p.Id);
            List<int> path = SolutionOf(p);
            Assert.Equal(p.Shortest, path.Count);   // le plus court chemin trouvé ici est celui que le validateur a prouvé
            PuzzleState s = start;
            foreach (int e in path)
            {
                IReadOnlyList<int> before = s.Values;
                PuzzleMove move = PuzzleRules.Apply(p, s, e, out PuzzleState next);
                Assert.NotEqual(PuzzleMove.Refused, move);
                Assert.Equal(before, s.Values);   // l'état joué n'est jamais modifié
                s = next;
            }
            Assert.True(PuzzleRules.IsSolved(p, s), p.Id);
            Assert.Equal(path.Count, s.Moves);
            // Résolue, l'énigme refuse tout coup ; un élément hors de l'énigme aussi : l'état rendu est le même objet.
            Assert.Equal(PuzzleMove.Refused, PuzzleRules.Apply(p, s, 0, out PuzzleState same));
            Assert.Same(s, same);
            Assert.Equal(PuzzleMove.Refused, PuzzleRules.Apply(p, start, -1, out same));
            Assert.Equal(PuzzleMove.Refused, PuzzleRules.Apply(p, start, p.Elements.Count, out same));
            Assert.Same(start, same);
            // Déterministe : le même chemin rejoué donne le même état.
            PuzzleState again = start;
            foreach (int e in path) PuzzleRules.Apply(p, again, e, out again);
            Assert.Equal(s, again);
        }
    }

    [Fact]
    public void Ordre_une_erreur_remet_au_debut_et_les_leurres_aussi()
    {
        Puzzle levers = Book.PuzzleOf("leviers_des_ruines")!;
        int I(string id) => levers.ElementOf(id)!.Index;
        PuzzleState s = PuzzleRules.Initial(levers);
        Assert.Equal(PuzzleMove.Advanced, PuzzleRules.Apply(levers, s, I("levant"), out s));
        Assert.Equal(PuzzleMove.Advanced, PuzzleRules.Apply(levers, s, I("couchant"), out s));
        Assert.Equal(PuzzleMove.Wrong, PuzzleRules.Apply(levers, s, I("etoile"), out s));
        Assert.Equal(0, s.Cursor);
        // Une erreur sur le premier élément de l'ordre compte comme un nouveau départ.
        Assert.Equal(PuzzleMove.Advanced, PuzzleRules.Apply(levers, s, I("levant"), out s));
        Assert.Equal(PuzzleMove.Wrong, PuzzleRules.Apply(levers, s, I("levant"), out s));
        Assert.Equal(1, s.Cursor);
        Puzzle phrase = Book.PuzzleOf("phrase_de_la_tour")!;
        PuzzleState f = PuzzleRules.Initial(phrase);
        PuzzleRules.Apply(phrase, f, phrase.ElementOf("toi")!.Index, out f);
        Assert.Equal(PuzzleMove.Wrong, PuzzleRules.Apply(phrase, f, phrase.ElementOf("ouvre")!.Index, out f));   // un leurre
        Assert.Equal(0, f.Cursor);
        Assert.Equal("Phrase de la tour : «  … »", ExplorationLooks.Status(phrase, f, Texts.Get, e => Texts.Get(e.Name)));
        PuzzleRules.Apply(phrase, f, phrase.ElementOf("toi")!.Index, out f);
        PuzzleRules.Apply(phrase, f, phrase.ElementOf("qui")!.Index, out f);
        Assert.Equal("Phrase de la tour : « « Toi » « qui » … »", ExplorationLooks.Status(phrase, f, Texts.Get, e => Texts.Get(e.Name)));
    }

    [Fact]
    public void Symboles_une_erreur_defait_toutes_les_paires()
    {
        Puzzle p = Book.PuzzleOf("symboles_du_gue")!;
        int I(string id) => p.ElementOf(id)!.Index;
        PuzzleState s = PuzzleRules.Initial(p);
        Assert.Equal(PuzzleMove.Selected, PuzzleRules.Apply(p, s, I("loup"), out s));
        Assert.Equal(PuzzleMove.Deselected, PuzzleRules.Apply(p, s, I("loup"), out s));
        PuzzleRules.Apply(p, s, I("loup"), out s);
        Assert.Equal(PuzzleMove.Matched, PuzzleRules.Apply(p, s, I("lune"), out s));
        Assert.Equal(PuzzleMove.Refused, PuzzleRules.Apply(p, s, I("lune"), out PuzzleState same));   // déjà associé : rien ne change
        Assert.Same(s, same);
        Assert.Contains("1 paire(s) sur 3", ExplorationLooks.Status(p, s, Texts.Get, e => Texts.Get(e.Name)), StringComparison.Ordinal);
        PuzzleRules.Apply(p, s, I("reine"), out s);
        Assert.Contains("choisi : La reine", ExplorationLooks.Status(p, s, Texts.Get, e => Texts.Get(e.Name)), StringComparison.Ordinal);
        Assert.Equal(PuzzleMove.Mismatched, PuzzleRules.Apply(p, s, I("cle"), out s));
        Assert.All(Enumerable.Range(0, s.Count), i => Assert.Equal(0, s[i]));
        Assert.Equal(-1, s.Cursor);
    }

    [Fact]
    public void Plaques_et_pierres_un_tour_complet_revient_au_meme()
    {
        Puzzle plates = Book.PuzzleOf("plaques_du_cloitre")!;
        PuzzleState s = PuzzleRules.Initial(plates);
        PuzzleRules.Apply(plates, s, 1, out PuzzleState once);
        PuzzleRules.Apply(plates, once, 1, out PuzzleState twice);
        Assert.Equal(s, twice);   // presser deux fois la même dalle ne change rien
        Assert.Equal(new[] { 1, 1, 1, 0, 1, 0 }, once.Values);   // la dalle du nord et ses voisines
        Puzzle stones = Book.PuzzleOf("pierres_des_couronnes")!;
        PuzzleState t = PuzzleRules.Initial(stones), u = t;
        for (int i = 0; i < 4; i++) PuzzleRules.Apply(stones, u, 4, out u);   // la dernière pierre n'entraîne personne : quatre faces, un tour
        Assert.Equal(t, u);
        Assert.Equal(PuzzleMove.Turned, PuzzleRules.Apply(stones, t, 0, out PuzzleState turned));
        Assert.Equal((2, 0), (turned[0], turned[1]));   // la pierre d'or et sa voisine de fer tournent ensemble (3 + 1 = 0)
    }

    // --- Sauvegarde v35 -----------------------------------------------------------------------------------------------------

    private static SavedCharacter Explorer(params string[] done) =>
        Hero().WithExploration(new SavedExploration(done, new[] { new KeyValuePair<string, int>("harde_des_bergers", 2) }));

    private static string SaveText(SavedCharacter hero) => SaveJsonReader.Write(new WorldSave("zone.vallons", 0, 0, new[] { PlayerCharacters.PlacesKey }, hero));

    [Fact]
    public void Sauvegarde_v35_aller_retour_v33_et_v34_relues()
    {
        SavedCharacter hero = Explorer("stone.pierre_des_vergers", "puzzle.leviers_des_ruines", "treasure.coffre_de_la_lavandiere");
        string json = SaveText(hero);
        Assert.Contains(SaveVersion.Current, json, StringComparison.Ordinal);
        Assert.Contains("\"exploration\": {\"done\": [\"puzzle.leviers_des_ruines\", \"stone.pierre_des_vergers\", \"treasure.coffre_de_la_lavandiere\"], \"hunts\": {\"harde_des_bergers\": 2}}", json, StringComparison.Ordinal);
        SaveLoadResult r = SaveJsonReader.Read(json);
        Assert.True(r.IsValid, r.Report.ToString());
        Assert.Equal(hero.Exploration.Done, r.Save!.Character!.Exploration.Done);
        Assert.Equal(2, r.Save.Character.Exploration.StageOf("harde_des_bergers"));
        Assert.Equal(json, SaveJsonReader.Write(r.Save));
        // Une sauvegarde v33 (sans exploration) est lue, rien de découvert, et réécrite en v35.
        string v33 = SaveText(Hero()).Replace(SaveVersion.Current, "\"schemaVersion\": 33");
        SaveLoadResult old = SaveJsonReader.Read(v33);
        Assert.True(old.IsValid, old.Report.ToString());
        Assert.True(old.Save!.Migrated);
        Assert.True(old.Save.Character!.Exploration.IsEmpty);
        Assert.Contains(SaveVersion.Current, SaveJsonReader.Write(old.Save), StringComparison.Ordinal);
        Assert.True(MiniJsonSchema.Load(Path.Combine(AppContext.BaseDirectory, "data", "schemas", "save.schema.json")).IsValid(JsonDocument.Parse(json).RootElement));
        // Une sauvegarde v34 (collections et sacs du V3.17, sans exploration) est lue telle quelle et réécrite en v35, sans rien perdre.
        SavedCharacter collector = Hero().WithCollections(new SavedCollections(new[] { new KeyValuePair<string, long>("species.loup", 12) },
            new[] { "exploit.premier_sang" }, new[] { "book.livre_des_vallons" }, Array.Empty<string>(), null)).WithBags(new[] { "item.besace_de_toile" });
        string current = SaveText(collector);
        Assert.DoesNotContain("\"exploration\"", current, StringComparison.Ordinal);
        SaveLoadResult v34 = SaveJsonReader.Read(current.Replace(SaveVersion.Current, "\"schemaVersion\": 34"));
        Assert.True(v34.IsValid, v34.Report.ToString());
        Assert.True(v34.Save!.Migrated);
        Assert.Equal((12L, "item.besace_de_toile"), (v34.Save.Character!.Collections.WinsOf("species.loup"), v34.Save.Character.Bags.Single()));
        Assert.Equal(current, SaveJsonReader.Write(v34.Save));   // réécrite en v35 octet pour octet
        // Une v34 qui porterait l'exploration est refusée au chemin précis.
        SaveLoadResult early = SaveJsonReader.Read(SaveText(collector.WithExploration(hero.Exploration)).Replace(SaveVersion.Current, "\"schemaVersion\": 34"));
        Assert.Contains(early.Report.Errors, e => e.Path == "$.data.character.exploration" && e.Code == ValidationCode.UnknownField);
    }

    [Theory]
    [InlineData("v33", "$.data.character.exploration")]
    [InlineData("cle", "$.data.character.exploration.done[0]")]
    [InlineData("ordre", "$.data.character.exploration.done[1]")]
    [InlineData("vide", "$.data.character.exploration")]
    [InlineData("etape", "$.data.character.exploration.hunts.harde_des_bergers")]
    [InlineData("finie", "$.data.character.exploration.hunts.harde_des_bergers")]
    public void Sauvegarde_v35_refus_au_chemin_precis(string cas, string path)
    {
        string json = SaveText(Explorer("stone.pierre_des_vergers", "treasure.coffre_de_la_lavandiere"));
        const string block = "\"exploration\": {\"done\": [\"stone.pierre_des_vergers\", \"treasure.coffre_de_la_lavandiere\"], \"hunts\": {\"harde_des_bergers\": 2}}";
        Assert.Contains(block, json, StringComparison.Ordinal);
        string bad = cas switch
        {
            "v33" => json.Replace(SaveVersion.Current, "\"schemaVersion\": 33"),
            "cle" => json.Replace("\"stone.pierre_des_vergers\"", "\"pierre.vergers\""),
            "ordre" => json.Replace("[\"stone.pierre_des_vergers\", \"treasure.coffre_de_la_lavandiere\"]", "[\"stone.pierre_des_vergers\", \"stone.pierre_des_vergers\"]"),
            "vide" => json.Replace(block, "\"exploration\": {}"),
            "etape" => json.Replace("\"harde_des_bergers\": 2", "\"harde_des_bergers\": 0"),
            _ => json.Replace("\"treasure.coffre_de_la_lavandiere\"]", "\"treasure.coffre_de_la_lavandiere\", \"hunt.harde_des_bergers\"]"),
        };
        SaveLoadResult r = SaveJsonReader.Read(bad);
        Assert.False(r.IsValid, cas);
        Assert.Contains(r.Report.Errors, e => e.Path == path);
    }

    [Fact]
    public void Etat_sauvegarde_construit_et_refuse()
    {
        var s = new SavedExploration(new[] { "stone.b", "stone.a" }, new[] { new KeyValuePair<string, int>("piste", 3) });
        Assert.Equal(new[] { "stone.a", "stone.b" }, s.Done);
        SavedExploration done = s.WithDone("hunt.piste");   // une chasse finie quitte les chasses en cours
        Assert.Equal(0, done.StageOf("piste"));
        Assert.True(done.Has("hunt.piste"));
        Assert.Same(done, done.WithDone("hunt.piste"));
        Assert.Equal(5, s.WithStage("piste", 5).StageOf("piste"));
        Assert.Empty(s.WithStage("piste", 0).Hunts);
        Assert.Throws<ArgumentException>(() => new SavedExploration(new[] { "stone.a", "stone.a" }, Array.Empty<KeyValuePair<string, int>>()));
        Assert.Throws<ArgumentException>(() => new SavedExploration(new[] { "STONE.a" }, Array.Empty<KeyValuePair<string, int>>()));
        Assert.Throws<ArgumentException>(() => new SavedExploration(new[] { "hunt.piste" }, new[] { new KeyValuePair<string, int>("piste", 1) }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SavedExploration(Array.Empty<string>(), new[] { new KeyValuePair<string, int>("piste", 65) }));
    }

    // --- Dans une session du monde ------------------------------------------------------------------------------------------

    /// <summary>Partie des Vallons, entrée en (<paramref name="x"/>, <paramref name="z"/>) à la minute absolue <paramref name="minute"/>, exploration livrée.</summary>
    private static WorldSession At(double x, double z, SavedCharacter hero, long minute = 8 * 60, bool calm = true)
    {
        // Les lieux de l'exploration sont souvent gardés (sujet 30 : trésors « gardés ») : pour les tests des règles, les créatures à moins de
        // 45 m sont emmenées dans la plaine de l'est, sur une aire dégagée.
        ZoneDefinition zone = calm ? Zone(x, z, root => Calm(root, x, z)) : Zone(x, z);
        var w = new WorldSession(new WorldSave("zone.vallons", WorldEventSchedule.TickAt(Clock, minute), 0, new[] { PlayerCharacters.PlacesKey }, hero), zone,
            ShippedData, Progression, ItemsCatalog, safePoint: "place_du_village");
        w.UseExploration(Book);
        w.Step();
        return w;
    }

    private static void Calm(JsonObject root, double x, double z)
    {
        int moved = 0;
        foreach (JsonNode? c in root["data"]!["combatants"]!.AsArray())
        {
            if (c?["type"]?.GetValue<string>() != "assailant" || !(c["position"] is JsonArray p)) continue;
            double dx = p[0]!.GetValue<double>() - x, dz = p[1]!.GetValue<double>() - z;
            if (dx * dx + dz * dz > 45 * 45) continue;
            c["position"] = new JsonArray(600 + 3 * (moved % 20), -220 + 3 * (moved / 20));
            moved++;
        }
    }

    private static void WalkTo(WorldSession w, double x, double z)
    {
        CombatEngine e = w.Zone.Engine;
        for (int i = 0; i < 1200; i++)
        {
            GroundVector me = e.View(w.CombatantId).Position!.Value;
            double dx = x - me.X.Raw / 1e4, dz = z - me.Z.Raw / 1e4, d = Math.Sqrt(dx * dx + dz * dz);
            long now = e.CurrentTick * 50;
            if (d < 0.5)
            {
                e.Submit(new CombatCommand(now, w.CombatantId, CombatAction.Stop));
                w.Step();
                return;
            }
            e.Submit(new CombatCommand(now, w.CombatantId, new GroundVector(Fixed.FromRaw((long)(dx / d * 1e4)), Fixed.FromRaw((long)(dz / d * 1e4)))));
            w.Step();
        }
        throw new Xunit.Sdk.XunitException($"pas arrivé en ({x}, {z})");
    }

    [Fact]
    public void Tresor_visible_ouvert_une_seule_fois_et_sauvegarde()
    {
        WorldSession w = At(-9, -21.6, Hero());
        Treasure t = Assert.IsType<Treasure>(w.TreasureInReach);
        Assert.Equal("coffre_de_la_lavandiere", t.Id);
        Assert.Equal(DiscoveryRefusal.Unknown, w.OpenTreasure("inconnu", out _));
        Assert.Equal(DiscoveryRefusal.OutOfReach, w.OpenTreasure("coffre_des_mineurs", out _));
        long xp = w.Character.Xp, money = w.Character.Money;
        Assert.Equal(DiscoveryRefusal.None, w.OpenTreasure(t.Id, out DiscoveryNotice? n));
        Assert.Equal(DiscoveryNoticeKind.TreasureOpened, n!.Kind);
        Assert.Equal((1, 2), (w.Inventory.Count("item.carte_du_vieux_saule"), w.Inventory.Count("item.potion_de_soin")));
        Assert.Equal((xp + 40, money + 120), (w.Character.Xp, w.Character.Money));
        Assert.True(w.Discovered(t.Key));
        // Une deuxième ouverture ne donne rien (le coffre reste visible, vide).
        Assert.Equal(DiscoveryRefusal.AlreadyDone, w.OpenTreasure(t.Id, out _));
        Assert.Equal(1, w.Inventory.Count("item.carte_du_vieux_saule"));
        Assert.Contains(t, w.TreasuresShown);   // toujours dessiné, couvercle levé
        Assert.Null(w.TreasureInReach);   // mais il ne prend plus la touche d'action (la primevère du ruisseau, tout près, se récolte)
        WorldSave saved = SaveJsonReader.Read(SaveJsonReader.Write(w.Save())).Save!;
        Assert.True(saved.Character!.Exploration.Has(t.Key));
        Assert.Equal(1, w.DiscoveriesDone);
        Assert.Equal("text.v319.rank.promeneur", w.ExplorerRank!.Name);
    }

    [Fact]
    public void Hauts_faits_et_livres_du_V317_branches()
    {
        // Les grandeurs de l'exploration (collections v2) : un trésor ouvert fait obtenir « Premier trésor » au tick suivant ; les pierres,
        // cartes, énigmes et chasses ont les leurs, jusqu'au titre « Enfant des Vallons » pour toutes les découvertes.
        CollectionsBook collections = CollectionsJsonReader.ReadFile(CollectionsJsonReader.PathIn(DataDirectory), Texts, ItemsCatalog).Book!;
        Assert.Equal((5, 2), (CollectionsValidator.CurrentSchemaVersion, CollectionsValidator.ExplorationMetricsSince));   // V3.22 : rares nommées et arène du camp
        var metrics = new[] { CollectionMetric.Treasures, CollectionMetric.Stones, CollectionMetric.TreasureMaps, CollectionMetric.Puzzles, CollectionMetric.HuntsDone,
            CollectionMetric.Exploration };
        Assert.All(metrics, m => Assert.Contains(collections.Exploits, e => e.When.Metric == m));
        Exploit all = collections.Exploits.Single(e => e.Id == "exploit.enfant_des_vallons");
        Assert.Equal((Book.All.Count, true), ((int)all.When.AtLeast, all.Hidden));
        Assert.Equal((long)Book.Treasures.Count, collections.Exploits.Single(e => e.Id == "exploit.tous_les_tresors").When.AtLeast);
        Assert.Equal((long)Book.Stones.Count, collections.Exploits.Single(e => e.Id == "exploit.memoire_d_orsedia").When.AtLeast);
        // Des livres du V3.17 au fond des trésors, d'une pierre, d'une énigme et d'une chasse qui en parlent.
        foreach (string book in new[] { "item.livre_ordre_des_seuillards", "item.livre_nuit_de_la_lune_fendue", "item.livre_chronique_des_sept_couronnes",
            "item.livre_psautier_de_l_abbaye", "item.livre_memoires_du_guet", "item.livre_loup_blanc_et_la_bergere", "item.livre_chanson_de_sire_galeran" })
            Assert.Contains(Book.All, d => d.Rewards.Items.Any(i => i.Item == book));
        WorldSession w = At(-9, -21.6, Hero());
        w.UseCollections(collections);
        for (int i = 0; i < CollectionsSessionTicks; i++) w.Step();
        w.DrainCollectionEvents();
        Assert.Equal(0, w.Metric(CollectionMetric.Treasures));
        Assert.Equal(DiscoveryRefusal.None, w.OpenTreasure("coffre_de_la_lavandiere", out _));
        Assert.Equal((1L, 1L), (w.Metric(CollectionMetric.Treasures), w.Metric(CollectionMetric.Exploration)));
        w.Step();
        Assert.Contains(w.DrainCollectionEvents(), e => e.Kind == CollectionEventKind.ExploitUnlocked && e.Id == "exploit.premier_tresor");
        Assert.Contains("exploit.premier_tresor", w.Character.Collections.Exploits);
    }

    private const int CollectionsSessionTicks = WorldSession.CollectionsCheckTicks + 1;

    [Fact]
    public void Collections_version_1_encore_lue_sans_les_grandeurs_de_l_exploration()
    {
        JsonObject root = JsonNode.Parse(File.ReadAllText(CollectionsJsonReader.PathIn(DataDirectory)))!.AsObject();
        root["schemaVersion"] = 1;
        JsonArray exploits = root["data"]!["exploits"]!.AsArray();
        int first = exploits.Select((e, i) => (e, i)).First(x => (string)x.e!["id"]! == "exploit.premier_tresor").i;
        CollectionsLoadResult refused = CollectionsJsonReader.Read(root.ToJsonString(), Texts, ItemsCatalog);
        Assert.Null(refused.Book);
        Assert.Contains(refused.Report.Errors, e => e.Path == $"$.data.exploits[{first}].when.metric");
        // Sans les hauts faits de l'exploration (ni leurs titres), la version 1 se lit comme avant.
        foreach (JsonNode? e in exploits.Where(e => ((string)e!["text"]!).StartsWith("text.v319.", StringComparison.Ordinal)).ToList()) exploits.Remove(e);
        JsonArray titles = root["data"]!["titles"]!.AsArray();
        foreach (JsonNode? t in titles.Where(t => ((string)t!["id"]!).StartsWith("title.v319.", StringComparison.Ordinal)).ToList()) titles.Remove(t);
        // V3.22 : ni les paliers propres des rares nommées, ni les hauts faits de l'arène et des rares (version 3).
        foreach (JsonNode? s in root["data"]!["bestiary"]!["species"]!.AsArray()) s!.AsObject().Remove("thresholds");
        foreach (JsonNode? e in exploits.Where(e => ((string)e!["id"]!).StartsWith("exploit.v322.", StringComparison.Ordinal)).ToList()) exploits.Remove(e);
        foreach (JsonNode? t in titles.Where(t => ((string)t!["id"]!).StartsWith("title.v322.", StringComparison.Ordinal)).ToList()) titles.Remove(t);
        V3249AlbumCompletTests.WithoutMasterStalls(root);   // V3.24.6d : ni le maître artisan (version 5)
        // V3.24.9 : ni l'album complet (grandeur « postcards » et meuble d'un haut fait : version 4), ni son titre.
        foreach (JsonNode? e in exploits.Where(e => ((string)e!["id"]!).StartsWith("exploit.v3249_", StringComparison.Ordinal)).ToList()) exploits.Remove(e);
        foreach (JsonNode? t in titles.Where(t => ((string)t!["id"]!).StartsWith("title.v3249.", StringComparison.Ordinal)).ToList()) titles.Remove(t);
        CollectionsLoadResult v1 = CollectionsJsonReader.Read(root.ToJsonString(), Texts, ItemsCatalog);
        Assert.True(v1.Book != null, v1.Report.ToString());
        Assert.Equal(1, v1.Book!.SchemaVersion);
    }

    [Fact]
    public void Tresor_refuse_sac_plein_sans_rien_changer()
    {
        ItemDefinition filler = ItemsCatalog.Items.First(i => i.Stack == 1 && i.Slot is null && i.Id != "item.carte_du_vieux_saule");
        SavedCharacter hero = Hero(0, Enumerable.Range(0, ItemsCatalog.InventorySize).Select(_ => new ItemStack(filler.Id, 1)).ToArray());
        WorldSession w = At(-9, -21.6, hero);
        long xp = w.Character.Xp;
        int items = w.Inventory.Stacks.Count;
        Assert.Equal(DiscoveryRefusal.BagFull, w.OpenTreasure("coffre_de_la_lavandiere", out DiscoveryNotice? n));
        Assert.Null(n);
        Assert.Equal((xp, items, false), (w.Character.Xp, w.Inventory.Stacks.Count, w.Discovered("treasure.coffre_de_la_lavandiere")));
    }

    [Fact]
    public void Tresor_cache_indice_fouille_puis_ouverture()
    {
        // Sans la pierre des Seuillards lue, rien : ni indice, ni fouille, ni ouverture.
        WorldSession blind = At(53, -7.5, Hero());
        Assert.Null(blind.ClueNearby);
        Assert.Empty(blind.Search());
        Assert.Equal(DiscoveryRefusal.Hidden, blind.OpenTreasure("cache_des_seuillards", out _));
        // La pierre lue : l'indice tout près, la fouille la trouve, puis on l'ouvre.
        WorldSession w = At(53, -7.5, Hero().WithExploration(new SavedExploration(new[] { "stone.pierre_des_seuillards" }, Array.Empty<KeyValuePair<string, int>>())));
        Assert.Equal("text.v319.treasure.cache_des_seuillards.clue", w.ClueNearby);
        Assert.Null(w.TreasureInReach);   // cachée tant qu'on n'a pas fouillé
        Assert.Equal(DiscoveryRefusal.Hidden, w.OpenTreasure("cache_des_seuillards", out _));
        Treasure found = Assert.Single(w.Search());
        Assert.Equal("cache_des_seuillards", found.Id);
        Assert.Empty(w.Search());   // déjà trouvée
        Assert.Null(w.ClueNearby);
        Assert.Equal(DiscoveryRefusal.None, w.OpenTreasure(found.Id, out _));
        Assert.Equal(1, w.Inventory.Count("item.boussole_des_seuillards"));
    }

    [Fact]
    public void Pierre_lisible_a_l_aube_seulement()
    {
        WorldSession day = At(40, -8.5, Hero());
        EngravedStone s = Assert.IsType<EngravedStone>(day.StoneInReach);
        Assert.Equal("pierre_des_seuillards", s.Id);
        Assert.False(day.StoneLegible(s));
        Assert.Equal(DiscoveryRefusal.Hidden, day.ReadStone(s.Id, out _));
        Assert.False(day.Discovered(s.Key));
        WorldSession dawn = At(40, -8.5, Hero(), WorldClock.MinutesPerDay + 6 * 60);   // jour 1, 6 h
        long xp = dawn.Character.Xp;
        Assert.Equal(DiscoveryRefusal.None, dawn.ReadStone(s.Id, out DiscoveryNotice? n));
        Assert.Equal((DiscoveryNoticeKind.StoneRead, s.Text), (n!.Kind, n.Text));
        Assert.Equal(xp + 90, dawn.Character.Xp);
        Assert.Equal(DiscoveryRefusal.None, dawn.ReadStone(s.Id, out n));   // relue, sans rien de plus
        Assert.Equal(DiscoveryNoticeKind.StoneReread, n!.Kind);
        Assert.Equal(xp + 90, dawn.Character.Xp);
    }

    [Fact]
    public void Carte_au_tresor_creuser_au_bon_endroit()
    {
        SavedCharacter hero = Hero(0, new ItemStack("item.carte_du_vieux_saule", 1));
        WorldSession none = At(2, -110, Hero());
        Assert.False(none.MapHeldHere);
        Assert.Equal(DiscoveryRefusal.NoMap, none.Dig(out _, out _, out _));
        WorldSession far = At(-18, -12, hero);
        Assert.True(far.MapHeldHere);
        Assert.Equal(DiscoveryRefusal.WrongPlace, far.Dig(out TreasureMap? map, out DigHint hint, out _));
        Assert.Equal(("carte_du_vieux_saule", DigHint.Far), (map!.Id, hint));
        WorldSession near = At(2, -122, hero);
        Assert.Equal(DiscoveryRefusal.WrongPlace, near.Dig(out _, out hint, out _));
        Assert.Equal(DigHint.VeryNear, hint);   // 10 m : moins de trois rayons
        WorldSession here = At(2, -110, hero);
        long money = here.Character.Money;
        Assert.Equal(DiscoveryRefusal.None, here.Dig(out _, out _, out DiscoveryNotice? n));
        Assert.Equal(DiscoveryNoticeKind.MapDug, n!.Kind);
        Assert.Equal((0, 1, money + 350), (here.Inventory.Count("item.carte_du_vieux_saule"), here.Inventory.Count("item.remede_de_l_aube"), here.Character.Money));
        Assert.True(here.Discovered("map.carte_du_vieux_saule"));
        Assert.False(here.MapHeldHere);
    }

    [Fact]
    public void Carte_deja_deterree_plus_proposee_par_les_marchands()
    {
        // Relecture indépendante de la PR #366 : une carte vendue dont ce personnage a déterré le trésor n'est plus en vente (ni offre, ni
        // vitrine) ; l'achat passe par le même stock (refusé « pas en vente », rien ne change). Les autres cartes restent proposées.
        TreasureMap smugglers = Book.MapOfItem("item.carte_des_contrebandiers")!, vine = Book.MapOfItem("item.carte_de_la_vigne")!;
        WorldSession Shop(SavedCharacter hero)
        {
            WorldSession w = Play(Zone(-18, -12), hero);
            w.UseExploration(Book);
            return w;
        }
        WorldSession fresh = Shop(Hero(5000));
        Assert.Contains(fresh.Stock("merchant.renart"), o => o.Item == smugglers.Item);
        Assert.Contains(fresh.Stock("merchant.colporteur"), o => o.Item == vine.Item);
        WorldSession dug = Shop(Hero(5000).WithExploration(new SavedExploration(new[] { smugglers.Key }, Array.Empty<KeyValuePair<string, int>>())));
        Assert.DoesNotContain(dug.Stock("merchant.renart"), o => o.Item == smugglers.Item);
        Assert.Contains(dug.Stock("merchant.colporteur"), o => o.Item == vine.Item);
        Assert.Equal(fresh.Stock("merchant.renart").Count - 1, dug.Stock("merchant.renart").Count);
    }

    [Fact]
    public void Enigme_des_leviers_jouee_dans_le_monde()
    {
        WorldSession w = At(23, -9, Hero());
        Puzzle p = Book.PuzzleOf("leviers_des_ruines")!;
        DiscoveryRefusal Pull(string id)
        {
            PuzzleElement e = p.ElementOf(id)!;
            WalkTo(w, e.Position.X.Raw / 1e4 + 1.2, e.Position.Z.Raw / 1e4);
            Assert.Equal(id, w.PuzzleElementInReach!.Value.Element.Id);
            return w.UsePuzzle(p.Id, id, out _, out _);
        }
        Assert.Equal(DiscoveryRefusal.OutOfReach, w.UsePuzzle(p.Id, "couchant", out _, out _));
        Assert.Equal(DiscoveryRefusal.Unknown, w.UsePuzzle(p.Id, "inconnu", out _, out _));
        Assert.Equal(DiscoveryRefusal.None, Pull("levant"));
        Assert.Equal(DiscoveryRefusal.None, Pull("lune"));   // trop tôt : tout se remet en place
        Assert.Equal(0, w.PuzzleStateOf(p.Id)!.Cursor);
        foreach (string id in new[] { "levant", "couchant", "lune" }) Assert.Equal(DiscoveryRefusal.None, Pull(id));
        long xp = w.Character.Xp;
        PuzzleElement star = p.ElementOf("etoile")!;
        WalkTo(w, star.Position.X.Raw / 1e4 + 1.2, star.Position.Z.Raw / 1e4);
        Assert.Equal(DiscoveryRefusal.None, w.UsePuzzle(p.Id, "etoile", out PuzzleMove move, out DiscoveryNotice? n));
        Assert.Equal(PuzzleMove.Solved, move);
        Assert.Equal(p.SolvedText, n!.Text);
        Assert.Equal(xp + 250, w.Character.Xp);
        Assert.True(w.Discovered(p.Key));
        Assert.Equal(DiscoveryRefusal.AlreadyDone, w.UsePuzzle(p.Id, "etoile", out _, out _));
        Assert.Null(w.PuzzleElementInReach);   // une énigme résolue n'a plus d'élément à actionner
        Assert.False(w.ResetPuzzle(p.Id));
    }

    [Fact]
    public void Chasse_sans_bete_suivie_jusqu_a_la_reposee()
    {
        Hunt h = Book.HuntOf("harde_des_bergers")!;
        HuntStep first = h.Steps[0];
        // En plein jour, la harde n'a pas laissé de traces lisibles.
        WorldSession noon = At(first.Position.X.Raw / 1e4 + 1, first.Position.Z.Raw / 1e4, Hero());
        Assert.Equal(DiscoveryRefusal.Hidden, noon.ExamineTrace(h.Id, out _));
        Assert.Empty(noon.TracesInSight);
        // Au crépuscule (19 h 30), on suit les traces une à une jusqu'à la reposée.
        WorldSession w = At(first.Position.X.Raw / 1e4 + 1, first.Position.Z.Raw / 1e4, Hero(), 19 * 60 + 30);
        for (int i = 0; i < h.Traces; i++)
        {
            HuntStep step = h.Steps[i];
            WalkTo(w, step.Position.X.Raw / 1e4 + 1, step.Position.Z.Raw / 1e4);
            (Hunt Hunt, int Stage, HuntStep Step) seen = Assert.Single(w.TracesInSight);
            Assert.Equal(i, seen.Stage);
            Assert.Equal(DiscoveryRefusal.None, w.ExamineTrace(h.Id, out DiscoveryNotice? n));
            Assert.Equal((DiscoveryNoticeKind.TraceFound, step.Text), (n!.Kind, n.Text));
            Assert.Equal(i + 1, w.HuntStage(h));
        }
        Assert.Equal(DiscoveryRefusal.OutOfReach, w.ExamineTrace(h.Id, out _));
        WalkTo(w, h.Den.Position.X.Raw / 1e4 + 1, h.Den.Position.Z.Raw / 1e4);
        Assert.Equal(DiscoveryRefusal.None, w.ExamineTrace(h.Id, out DiscoveryNotice? done));
        Assert.Equal(DiscoveryNoticeKind.HuntDone, done!.Kind);
        Assert.Equal((1, 1), (w.Inventory.Count("item.bague_du_pisteur"), w.Inventory.Count("item.carte_du_moine")));
        Assert.Equal(-1, w.HuntStage(h));
        Assert.Equal(DiscoveryRefusal.AlreadyDone, w.ExamineTrace(h.Id, out _));
    }

    [Fact]
    public void Chasse_a_la_bete_taniere_bete_vaincue_puis_fouille()
    {
        Hunt h = Book.HuntOf("piste_de_la_bete_blanche")!;
        var stage = new SavedExploration(Array.Empty<string>(), new[] { new KeyValuePair<string, int>(h.Id, h.Traces) });
        WorldSession w = At(h.Den.Position.X.Raw / 1e4 + 1.2, h.Den.Position.Z.Raw / 1e4, Hero().WithExploration(stage));
        Population beast = w.Definition!.PopulationOf("loup_blanc")!;
        Assert.False(w.IsAvailable(beast));   // de jour, sans chasse ni quête : le loup blanc ne vient pas
        Assert.Equal(DiscoveryRefusal.None, w.ExamineTrace(h.Id, out DiscoveryNotice? den));
        Assert.Equal(DiscoveryNoticeKind.DenFound, den!.Kind);
        Assert.Equal(h.DenFound, w.HuntStage(h));
        Assert.True(w.IsAvailable(beast));   // la tanière trouvée réclame sa bête, à toute heure
        Assert.Equal(DiscoveryRefusal.BeastAlive, w.ExamineTrace(h.Id, out _));
        w.HuntDefeated("loup2");   // une autre bête ne compte pas
        Assert.Equal(h.DenFound, w.HuntStage(h));
        w.HuntDefeated("loup_blanc");
        Assert.Equal(h.BeastSlain, w.HuntStage(h));
        w.Step();
        Assert.Contains(w.DiscoveryNotices, x => x.Kind == DiscoveryNoticeKind.BeastSlain && x.Key == h.Key);
        long xp = w.Character.Xp;
        Assert.Equal(DiscoveryRefusal.None, w.ExamineTrace(h.Id, out DiscoveryNotice? done));
        Assert.Equal(DiscoveryNoticeKind.HuntDone, done!.Kind);
        Assert.Equal(xp + 900, w.Character.Xp);
        Assert.True(w.Discovered(h.Key));
        Assert.Equal(0, w.ExplorationState.StageOf(h.Id));
    }

    [Fact]
    public void Chasse_etape_sauvegardee_hors_bornes_ramenee_au_catalogue()
    {
        // La sauvegarde ne connaît pas le catalogue (étapes 1 à 64) : une étape d'un autre catalogue est ramenée dans les bornes de celui-ci.
        Hunt beast = Book.HuntOf("piste_de_la_bete_blanche")!, herd = Book.HuntOf("harde_des_bergers")!;
        Assert.NotNull(beast.Beast);
        Assert.Null(herd.Beast);
        Assert.Equal(new[] { 0, 0, 1, beast.Traces, beast.DenFound, beast.BeastSlain, beast.DenFound, beast.DenFound },
            new[] { -3, 0, 1, beast.Traces, beast.DenFound, beast.BeastSlain, beast.BeastSlain + 1, SavedExploration.MaxStage }.Select(beast.Bounded));
        Assert.Equal(new[] { 0, 2, herd.Traces, herd.Traces, herd.Traces },
            new[] { -1, 2, herd.Traces, herd.DenFound, SavedExploration.MaxStage }.Select(herd.Bounded));

        // Au-delà de « bête vaincue » : la tanière est trouvée, la bête reste à vaincre (jamais de fouille sans elle), et elle vient.
        var far = new SavedExploration(Array.Empty<string>(), new[] { new KeyValuePair<string, int>(beast.Id, beast.BeastSlain + 3) });
        WorldSession w = At(beast.Den.Position.X.Raw / 1e4 + 1.2, beast.Den.Position.Z.Raw / 1e4, Hero().WithExploration(far));
        Assert.Equal(beast.DenFound, w.HuntStage(beast));
        long xp = w.Character.Xp;
        Assert.Equal(DiscoveryRefusal.BeastAlive, w.ExamineTrace(beast.Id, out DiscoveryNotice? none));
        Assert.Null(none);
        Assert.Equal(xp, w.Character.Xp);
        Assert.False(w.Discovered(beast.Key));
        Assert.True(w.IsAvailable(w.Definition!.PopulationOf("loup_blanc")!));
        w.HuntDefeated("loup_blanc");
        Assert.Equal(beast.BeastSlain, w.HuntStage(beast));
        Assert.Equal(DiscoveryRefusal.None, w.ExamineTrace(beast.Id, out DiscoveryNotice? slain));
        Assert.Equal(DiscoveryNoticeKind.HuntDone, slain!.Kind);

        // Sans bête, une étape « tanière trouvée » (ou plus) n'attend plus rien : la reposée se fouille, la chasse est faite.
        var den = new SavedExploration(Array.Empty<string>(), new[] { new KeyValuePair<string, int>(herd.Id, herd.DenFound) });
        WorldSession h = At(herd.Den.Position.X.Raw / 1e4 + 1, herd.Den.Position.Z.Raw / 1e4, Hero().WithExploration(den));
        Assert.Equal(herd.Traces, h.HuntStage(herd));
        Assert.Equal(DiscoveryRefusal.None, h.ExamineTrace(herd.Id, out DiscoveryNotice? done));
        Assert.Equal(DiscoveryNoticeKind.HuntDone, done!.Kind);
        Assert.Equal(-1, h.HuntStage(herd));
    }

    [Fact]
    public void Registre_de_l_exploration_plein_refus_atomique()
    {
        // Revue Codex de la PR #366 : une sauvegarde valide peut tenir des clés d'un autre catalogue (gardées telles quelles) jusqu'aux
        // bornes du registre ; une nouvelle chasse, ou une nouvelle découverte, est alors refusée (« registre plein »), sans exception ni
        // changement, au lieu de construire un état hors bornes.
        Hunt herd = Book.HuntOf("harde_des_bergers")!;
        HuntStep first = herd.Steps[0];
        KeyValuePair<string, int>[] Others(int n) => Enumerable.Range(0, n).Select(i => new KeyValuePair<string, int>($"autre_chasse_{i:00}", 1)).ToArray();
        SavedCharacter full = Hero().WithExploration(new SavedExploration(Array.Empty<string>(), Others(SavedExploration.MaxHunts)));
        SaveLoadResult reread = SaveJsonReader.Read(SaveText(full));
        Assert.True(reread.IsValid, reread.Report.ToString());   // la sauvegarde est valide
        WorldSession w = At(first.Position.X.Raw / 1e4 + 1, first.Position.Z.Raw / 1e4, reread.Save!.Character!, 19 * 60 + 30);
        SavedExploration before = w.ExplorationState;
        Assert.Equal(DiscoveryRefusal.RegistryFull, w.ExamineTrace(herd.Id, out DiscoveryNotice? none));
        Assert.Null(none);
        Assert.Same(before, w.ExplorationState);
        Assert.Equal(0, w.HuntStage(herd));
        // Une place libre : la première trace se relève ; une chasse déjà en cours avance même registre plein (aucune entrée de plus).
        WorldSession room = At(first.Position.X.Raw / 1e4 + 1, first.Position.Z.Raw / 1e4,
            Hero().WithExploration(new SavedExploration(Array.Empty<string>(), Others(SavedExploration.MaxHunts - 1))), 19 * 60 + 30);
        Assert.Equal(DiscoveryRefusal.None, room.ExamineTrace(herd.Id, out _));
        Assert.Equal((1, SavedExploration.MaxHunts), (room.HuntStage(herd), room.ExplorationState.Hunts.Count));
        HuntStep second = herd.Steps[1];
        WalkTo(room, second.Position.X.Raw / 1e4 + 1, second.Position.Z.Raw / 1e4);
        Assert.Equal(DiscoveryRefusal.None, room.ExamineTrace(herd.Id, out _));
        Assert.Equal(2, room.HuntStage(herd));

        // Découvertes faites : 1 024 clés d'un autre catalogue ; le coffre de la lavandière ne s'ouvre pas, rien ne change.
        string[] done = Enumerable.Range(0, SavedExploration.MaxDone).Select(i => $"treasure.autre_{i:0000}").ToArray();
        WorldSession chest = At(-9, -21.6, Hero().WithExploration(new SavedExploration(done, Array.Empty<KeyValuePair<string, int>>())));
        Treasure t = Assert.IsType<Treasure>(chest.TreasureInReach);
        (long xp, long money, int stacks) = (chest.Character.Xp, chest.Character.Money, chest.Inventory.Stacks.Count);
        SavedExploration kept = chest.ExplorationState;
        Assert.Equal(DiscoveryRefusal.RegistryFull, chest.OpenTreasure(t.Id, out DiscoveryNotice? nothing));
        Assert.Null(nothing);
        Assert.Equal((xp, money, stacks), (chest.Character.Xp, chest.Character.Money, chest.Inventory.Stacks.Count));
        Assert.Same(kept, chest.ExplorationState);
        Assert.False(chest.Discovered(t.Key));
        Assert.Equal("Ton carnet d'explorateur est plein : cette découverte ne peut plus y être notée.", Texts.Get("text.ui.v319.registry_full"));
    }

    // --- Dans l'aventure ----------------------------------------------------------------------------------------------------

    [Fact]
    public void Aventure_touche_d_action_carnet_et_marques()
    {
        string save = Path.Combine(_folder, "partie", "sauvegarde.json");
        Directory.CreateDirectory(Path.GetDirectoryName(save)!);
        SaveStore.Write(save, new WorldSave("zone.vallons", 0, 0, new[] { PlayerCharacters.PlacesKey },
            Hero(0, new ItemStack("item.carte_du_vieux_saule", 1), new ItemStack("item.carte_renversee", 1))));
        AdventureSession a = Adventure(save);
        a.DrainMessages();
        Assert.NotNull(a.Exploration);
        Assert.Null(a.ExplorationHint);
        // Rien à portée : on fouille (rien), puis on creuse avec la carte de la zone, loin de la cachette.
        Assert.False(a.Interact());
        Assert.Contains(a.DrainMessages(), m => m.StartsWith("Tu creuses… rien. Ce n'est pas ici : Carte du vieux saule", StringComparison.Ordinal));
        ExplorerJournal j = a.ExplorerNotes()!;
        Assert.Equal(("Promeneur des Vallons", "Curieux des Vallons", 3, 0, 99), (j.Rank, j.NextRank, j.NextRankAt, j.Done, j.Total));   // V3.23.27 : 84 (le coffret et la stèle des saules dormants) ; V3.24.1 : 82 (cloches, énigmes, salle)
        Assert.Equal(new[] { "carte_du_vieux_saule", "carte_renversee" }, j.Maps.Select(m => m.Id));
        Assert.Equal(new[] { true, false }, j.Maps.Select(m => m.Here));
        Assert.Equal(7, j.Kinds.Count);   // V3.24.1 : et les cloches des Couronnes ; V3.24.8 : et les Échos retrouvés
        // Pour l'affichage : le même carnet tant que le tick ne change pas, un nouveau ensuite.
        ExplorerJournal shown = a.ExplorerNotesThisTick!;
        Assert.Same(shown, a.ExplorerNotesThisTick);
        Assert.Equal((j.Done, j.Maps.Count), (shown.Done, shown.Maps.Count));
        Assert.True(a.Advance(0.1) > 0);
        Assert.NotSame(shown, a.ExplorerNotesThisTick);
        // Autour du village : le coffre de la lavandière, la pierre des vergers, les leviers des ruines.
        IReadOnlyList<ExplorationMark> marks = a.ExplorationMarks(-18, -12);
        Assert.Contains(marks, m => m.Key == "treasure/coffre_de_la_lavandiere" && m.Kind == ExplorationMarkKind.Treasure && m.Look == "coffre");
        Assert.Contains(marks, m => m.Key == "stone/pierre_des_vergers" && m.Kind == ExplorationMarkKind.Stone);
        Assert.Equal(4, marks.Count(m => m.Key.StartsWith("puzzle/leviers_des_ruines/", StringComparison.Ordinal)));
        Assert.DoesNotContain(marks, m => m.Key.StartsWith("treasure/cache_des_seuillards", StringComparison.Ordinal));   // cachée
    }

    [Fact]
    public void Formes_simples_tailles_couleurs_et_angle()
    {
        Assert.Equal(ExplorationLooks.YawOf("treasure/coffre_de_la_lavandiere"), ExplorationLooks.YawOf("treasure/coffre_de_la_lavandiere"));
        Assert.InRange(ExplorationLooks.YawOf("stone/pierre_des_vergers"), 0, 359);
        foreach (string look in ExplorationValidator.TreasureLooks)
            Assert.True(ExplorationLooks.Size(ExplorationMarkKind.Treasure, look).Height > 0, look);
        foreach (string look in ExplorationValidator.PuzzleLooks)
            Assert.True(ExplorationLooks.Size(ExplorationMarkKind.PuzzleElement, look).Length > 0, look);
        foreach (string look in ExplorationValidator.TraceKinds)
            Assert.True(ExplorationLooks.Size(ExplorationMarkKind.Trace, look).Length > 0, look);
        Assert.NotEqual(ExplorationLooks.Color(ExplorationMarkKind.PuzzleElement, "plaques", 0, false), ExplorationLooks.Color(ExplorationMarkKind.PuzzleElement, "plaques", 1, false));
        Assert.Equal((0.45, 0.05, 0.04), ExplorationLooks.Color(ExplorationMarkKind.Trace, "sang", 0, true));
    }
}
