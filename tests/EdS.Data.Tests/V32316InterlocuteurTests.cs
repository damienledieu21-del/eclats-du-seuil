using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using EdS.Data.Dungeons;
using EdS.Data.Story;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.Tools.Saves;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23.16 (essai en jeu du 18 décembre 2026, build de main f515c10) :
/// <list type="number">
/// <item>la touche F parlait au mauvais PNJ : sauvegarde d'essai « proces-capitaine », le héros à 2,5 m du capitaine Bérenger et face à lui,
/// F ouvrait Mâchefer dans sa cage, puis Gaspard (qui suit la troupe, toujours le plus proche) ; le capitaine n'a jamais pu être choisi.
/// L'interlocuteur se choisit maintenant par <see cref="Interlocutors.Choose"/> : un PNJ de la troupe en dernier quand un autre est à
/// portée, puis celui que le héros regarde, puis celui que la quête attend, puis le plus proche ;</item>
/// <item>chaque lieu d'essai qui part devant un PNJ le donne comme interlocuteur de F dès le départ ;</item>
/// <item>un nom brut (« ECHO NUIT COL PASSAGE ») au-dessus d'un écho de la nuit, au col, près de Givre-Crin : chaque ennemi des zones du jeu
/// a un vrai nom d'affichage (<see cref="DisplayNames.IsNamed"/>).</item>
/// </list>
/// </summary>
[Trait("Category", "World")]
public class V32316InterlocuteurTests
{
    private static readonly string Data = Path.Combine(AppContext.BaseDirectory, "data", "v0");
    private static readonly string Scenarios = Path.Combine(AppContext.BaseDirectory, "scenarios");

    private static GroundVector At(double x, double z) => new(Fixed.FromRaw((long)Math.Round(x * 1e4)), Fixed.FromRaw((long)Math.Round(z * 1e4)));

    private static InterlocutorCandidate C(string id, double x, double z, bool troop = false, int quest = 2) => new(id, At(x, z), troop, quest);

    // --- 1. Le choix de l'interlocuteur (pur) ---------------------------------------------------------------------------------------------

    [Fact]
    public void Le_PNJ_regarde_passe_avant_un_plus_proche_hors_du_cone()
    {
        // Le cas du capitaine : le héros en (0 ; 0) regarde vers +x ; le capitaine à 2,5 m devant, Mâchefer à 1,8 m sur le côté.
        var list = new[] { C("npc.machefer", 0.3, 1.8), C("npc.capitaine", 2.5, 0) };
        Assert.Equal("npc.capitaine", Interlocutors.Choose(list, At(0, 0), At(1, 0)));
        // Regard vers Mâchefer : c'est lui.
        Assert.Equal("npc.machefer", Interlocutors.Choose(list, At(0, 0), At(0, 1)));
        // Sans regard connu : le plus proche, comme avant.
        Assert.Equal("npc.machefer", Interlocutors.Choose(list, At(0, 0), null));
        Assert.Equal("npc.machefer", Interlocutors.Choose(list, At(0, 0), At(0, 0)));
    }

    [Fact]
    public void Le_cone_fait_90_degres_bords_compris()
    {
        Assert.Equal(90, Interlocutors.FacingArcDegrees);
        GroundVector me = At(0, 0), f = At(1, 0);
        Assert.True(Interlocutors.Faces(me, f, At(2, 0)));
        Assert.True(Interlocutors.Faces(me, f, At(2, 2)));      // 45° : bord du cône
        Assert.True(Interlocutors.Faces(me, f, At(2, -2)));
        Assert.False(Interlocutors.Faces(me, f, At(2, 2.1)));   // un peu plus de 45°
        Assert.False(Interlocutors.Faces(me, f, At(-1, 0)));    // derrière
        Assert.True(Interlocutors.Faces(me, f, me));            // sur lui
    }

    [Fact]
    public void Un_PNJ_de_la_troupe_passe_en_dernier_quand_un_autre_est_a_portee()
    {
        // Gaspard suit la troupe : collé au héros, regardé et attendu par une autre quête que celle montrée (le cas de l'essai : « Le Seuil »
        // l'attendait), il passe quand même après le capitaine, derrière le héros.
        var list = new[] { C("npc.gaspard", 0.8, 0, troop: true, quest: 1), C("npc.capitaine", -2.8, 0, quest: 2) };
        Assert.Equal("npc.capitaine", Interlocutors.Choose(list, At(0, 0), At(1, 0)));
        // Seul à portée : on lui parle.
        Assert.Equal("npc.gaspard", Interlocutors.Choose(new[] { list[0] }, At(0, 0), At(1, 0)));
        // Deux PNJ de la troupe seulement : la règle ordinaire entre eux.
        var troop = new[] { C("npc.b", 1, 0, troop: true), C("npc.a", -0.5, 0, troop: true) };
        Assert.Equal("npc.b", Interlocutors.Choose(troop, At(0, 0), At(1, 0)));
        Assert.Null(Interlocutors.Choose(Array.Empty<InterlocutorCandidate>(), At(0, 0), At(1, 0)));
    }

    [Fact]
    public void Un_PNJ_de_la_troupe_attendu_par_la_quete_montree_garde_son_rang()
    {
        // Relecture indépendante de la PR #388 : Gaspard attendu par l'étape de la quête montrée (Quiet le laisse à portée pour cela) ne passe
        // pas après n'importe quel PNJ : il garde le rang « attendu par la quête », après le PNJ regardé et avant le plus proche.
        GroundVector me = At(0, 0), f = At(1, 0);
        InterlocutorCandidate gaspard = C("npc.gaspard", -2, 0, troop: true, quest: 0);   // derrière le héros
        // Un PNJ quelconque plus proche, hors du regard aussi : Gaspard d'abord.
        Assert.Equal("npc.gaspard", Interlocutors.Choose(new[] { gaspard, C("npc.passant", 0, -1) }, me, f));
        // Une autre quête attend le passant : la quête montrée passe avant.
        Assert.Equal("npc.gaspard", Interlocutors.Choose(new[] { gaspard, C("npc.passant", 0, -1, quest: 1) }, me, f));
        // Le PNJ regardé passe avant lui.
        Assert.Equal("npc.capitaine", Interlocutors.Choose(new[] { gaspard, C("npc.capitaine", 2.5, 0) }, me, f));
        // Regardé lui aussi : Gaspard, attendu, avant un PNJ regardé plus proche mais pas attendu.
        InterlocutorCandidate devant = C("npc.gaspard", 2.5, 0, troop: true, quest: 0);
        Assert.Equal("npc.gaspard", Interlocutors.Choose(new[] { devant, C("npc.capitaine", 1, 0) }, me, f));
        // Pas attendu par la quête montrée : de nouveau en dernier.
        Assert.Equal("npc.passant", Interlocutors.Choose(new[] { C("npc.gaspard", 1, 0, troop: true, quest: 2), C("npc.passant", 0, -1) }, me, f));
    }

    [Fact]
    public void Puis_la_quete_puis_la_distance_puis_l_identifiant()
    {
        GroundVector me = At(0, 0), f = At(1, 0);
        // Tous deux dans le cône : celui que la quête montrée attend, même plus loin.
        Assert.Equal("npc.loin", Interlocutors.Choose(new[] { C("npc.pres", 1, 0, quest: 2), C("npc.loin", 2.9, 0, quest: 0) }, me, f));
        // Quête montrée avant une autre quête commencée.
        Assert.Equal("npc.montree", Interlocutors.Choose(new[] { C("npc.autre", 1, 0, quest: 1), C("npc.montree", 2, 0, quest: 0) }, me, f));
        // Aucun hors du cône regardé : la quête départage hors du cône aussi.
        Assert.Equal("npc.attendu", Interlocutors.Choose(new[] { C("npc.pres", -1, 0), C("npc.attendu", -2, 0, quest: 1) }, me, f));
        // Même tout : le plus proche ; même distance : l'identifiant (ordinal), dans n'importe quel ordre d'entrée.
        Assert.Equal("npc.pres", Interlocutors.Choose(new[] { C("npc.loin", 2, 0), C("npc.pres", 1, 0) }, me, f));
        var tie = new[] { C("npc.b", 1, 0.5), C("npc.a", 1, -0.5) };
        Assert.Equal("npc.a", Interlocutors.Choose(tie, me, f));
        Assert.Equal("npc.a", Interlocutors.Choose(tie.Reverse().ToArray(), me, f));
    }

    // --- 2. Les lieux d'essai devant un PNJ ------------------------------------------------------------------------------------------------

    private static readonly ConcurrentDictionary<string, Lazy<EssaiSaveResult>> Built = new();

    /// <summary>Instant réel pris pour les lieux calculés à la fabrication (s'il y en a) : 18 décembre 2026, 0 h 15 à Paris.</summary>
    private static readonly long Now = EssaiSave.ParisToUtc(new DateTime(2026, 12, 18, 0, 15, 0));

    private static AdventureSession Open(string lieu)
    {
        EssaiSaveResult result = Built.GetOrAdd(lieu, l => new Lazy<EssaiSaveResult>(() => EssaiSave.Build(Data, Scenarios, l, Now))).Value;
        string folder = Path.Combine(Path.GetTempPath(), "eds_v32316_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "essai.json");
        File.WriteAllText(path, result.Text, new UTF8Encoding(false));
        long? civil = lieu == "glace" ? EssaiSave.WinterProbe : null;
        AdventureSession a = civil is long c ? AdventureSession.LoadAt(Data, Scenarios, path, c) : AdventureSession.Load(Data, Scenarios, path);
        a.Advance(0.1);   // le personnage entre dans la session
        return a;
    }

    /// <summary>Le PNJ présent (pas de la troupe) qui se tient à la cible du lieu (à 0,75 m près), ou null : le lieu ne part pas devant un PNJ.</summary>
    private static Npc? NpcAtTarget(AdventureSession a, EssaiTarget target)
    {
        GroundVector t = At(target.X, target.Z);
        long limit = 7500L * 7500L;
        return a.World.Narrative?.Book.Npcs
            .Where(n => a.World.NpcHere(n) && !a.World.NpcWithTroop(n))
            .Select(n => (n, p: a.World.NpcPosition(n)))
            .Select(x => (x.n, d: checked((x.p.X.Raw - t.X.Raw) * (x.p.X.Raw - t.X.Raw) + (x.p.Z.Raw - t.Z.Raw) * (x.p.Z.Raw - t.Z.Raw))))
            .Where(x => x.d <= limit).OrderBy(x => x.d).Select(x => x.n).FirstOrDefault();
    }

    /// <summary>Les lieux qui ont une cible et ne se calculent pas à la fabrication (Grand Solitaire, rares : devant une créature).</summary>
    public static IEnumerable<object[]> LieuxAvecCible() =>
        EssaiSave.Places.Where(p => p.Target != null && !p.Id.StartsWith("rare-", StringComparison.Ordinal) && p.Id != "solitaire").Select(p => new object[] { p.Id });

    [Theory]
    [MemberData(nameof(LieuxAvecCible))]
    public void Au_depart_d_un_lieu_devant_un_PNJ_F_parle_a_ce_PNJ(string lieu)
    {
        EssaiPlace place = EssaiSave.PlaceOf(lieu);
        AdventureSession a = Open(lieu);
        if (NpcAtTarget(a, place.Target!) is not Npc expected) return;   // levier, porte, poste de pêche, enclume : pas un PNJ
        Assert.Equal(expected.Id, a.NpcInReach?.Id);
    }

    [Fact]
    public void Les_lieux_devant_un_PNJ_sont_bien_trouves()
    {
        // Le test précédent ne vérifie rien pour un lieu sans PNJ à sa cible : ceux-ci doivent en avoir un. Les lieux des étapes du procès
        // (« proces-… », PR #386) sont vérifiés dès qu'ils existent : sans le choix de V3.23.16, « proces-capitaine » et « proces-verdict »
        // donnaient Mâchefer, dans sa cage, au lieu du capitaine.
        string[] withNpc = { "guilde", "chenil", "machefer", "runes", "proces-thibaut", "proces-doyen", "proces-capitaine", "proces-verdict", "proces-verdict-sans" };
        Assert.Contains("machefer", EssaiSave.Places.Select(p => p.Id));
        foreach (string lieu in withNpc.Where(id => EssaiSave.Places.Any(p => p.Id == id)))
        {
            AdventureSession a = Open(lieu);
            Assert.NotNull(NpcAtTarget(a, EssaiSave.PlaceOf(lieu).Target!));
        }
    }

    [Fact]
    public void Devant_la_cage_le_regard_choisit_entre_Machefer_et_le_capitaine()
    {
        AdventureSession a = Open("machefer");
        Npc machefer = NpcAtTarget(a, EssaiSave.PlaceOf("machefer").Target!)!;
        Assert.Equal(machefer.Id, a.NpcInReach?.Id);
        // Le héros se tourne (un pas) vers chaque autre PNJ à portée qui n'est pas de la troupe : F lui parle.
        GroundVector me = a.World.Zone.Engine.View(a.World.CombatantId).Position!.Value;
        foreach (Npc other in a.World.Narrative!.Book.Npcs.Where(n => n.Id != machefer.Id && a.World.NpcHere(n) && !a.World.NpcWithTroop(n)))
        {
            GroundVector at = a.World.NpcPosition(other);
            double dx = (at.X.Raw - me.X.Raw) / 1e4, dz = (at.Z.Raw - me.Z.Raw) / 1e4;
            if (Math.Sqrt(dx * dx + dz * dz) > 2.6) continue;
            a.Combat.SetMove(dx, dz);
            a.Advance(0.05);
            a.Combat.SetMove(0, 0);
            a.Advance(0.05);
            Assert.Equal(other.Id, a.NpcInReach?.Id);
        }
    }

    // --- 3. Un vrai nom pour chaque ennemi -------------------------------------------------------------------------------------------------

    [Fact]
    public void L_echo_de_la_nuit_du_col_a_un_vrai_nom()
    {
        Assert.Equal("Écho de la nuit du col", DisplayNames.Of("echo_nuit_col_passage1"));
        Assert.Equal("Écho de la nuit du col", DisplayNames.Of("echo_nuit_col_passage1_v2"));
        Assert.True(DisplayNames.IsNamed("echo_nuit_col_passage1"));
        Assert.False(DisplayNames.IsNamed("creature_inconnue_du_test"));
        Assert.Equal("Creature inconnue du test", DisplayNames.Of("creature_inconnue_du_test"));   // le repli reste, mais il ne sert plus
        // Les noms d'un mot déjà justes ne changent pas.
        Assert.Equal(("Loup", "Sanglier", "Cerf", "Ours", "Archer"),
            (DisplayNames.Of("loup3"), DisplayNames.Of("sanglier2_v2"), DisplayNames.Of("cerf1"), DisplayNames.Of("ours1"), DisplayNames.Of("archer2")));
        Assert.Equal("Le Grand Solitaire enragé", DisplayNames.Of("grand_solitaire_enrage_v2"));
    }

    [Theory]
    [InlineData("vieux_brunot", "Le vieux Brunot", "du vieux Brunot", "au vieux Brunot", "le vieux Brunot")]
    [InlineData("vieux_brunot_v2", "Le vieux Brunot", "du vieux Brunot", "au vieux Brunot", "le vieux Brunot")]
    [InlineData("grand_solitaire_calme", "Le Grand Solitaire", "du Grand Solitaire", "au Grand Solitaire", "le Grand Solitaire")]
    [InlineData("grand_solitaire_enrage_v3", "Le Grand Solitaire enragé", "du Grand Solitaire enragé", "au Grand Solitaire enragé", "le Grand Solitaire enragé")]
    [InlineData("grand_solitaire_blesse", "Le Grand Solitaire blessé", "du Grand Solitaire blessé", "au Grand Solitaire blessé", "le Grand Solitaire blessé")]
    [InlineData("le_borgne", "Le Borgne", "du Borgne", "au Borgne", "le Borgne")]
    [InlineData("moine_reflet_abbe", "L'abbé renversé", "de l'abbé renversé", "à l'abbé renversé", "l'abbé renversé")]
    public void Les_noms_avec_article_restent_justes_a_travers_FrenchText(string id, string shown, string of, string to, string plain)
    {
        // Relecture indépendante de la PR #388 : le nom montré tel quel (majuscule de l'article, minuscule du reste), et ses formes « de »,
        // « à » et après « avec » contractées sans déformer la suite (« du vieux Brunot », jamais « de Le vieux Brunot » ni « du Vieux brunot »).
        Assert.True(DisplayNames.IsNamed(id));
        Assert.Equal(shown, DisplayNames.Of(id));
        Assert.Equal(of, FrenchText.Of(DisplayNames.Of(id)));
        Assert.Equal(to, FrenchText.To(DisplayNames.Of(id)));
        Assert.Equal(plain, FrenchText.Plain(DisplayNames.Of(id)));
        Assert.Equal(shown + ".", FrenchText.Sentence(DisplayNames.Of(id)));
    }

    [Fact]
    public void Tout_ennemi_des_zones_du_jeu_a_un_nom_d_affichage_traduit()
    {
        // Toutes les zones du jeu (les Vallons, leurs intérieurs, donjons, l'Envers, la Fosse, le Grand Solitaire) : chaque combattant d'une
        // équipe montrée (les pièges ne portent pas d'étiquette) a un nom pris d'une table, jamais fabriqué de son identifiant.
        var missing = new SortedSet<string>(StringComparer.Ordinal);
        int seen = 0;
        foreach (string file in Directory.GetFiles(Path.Combine(Scenarios, "zones"), "*.json"))
        {
            void Walk(JsonElement e)
            {
                if (e.ValueKind == JsonValueKind.Object)
                {
                    if (e.TryGetProperty("type", out _) && e.TryGetProperty("team", out JsonElement team) && team.ValueKind == JsonValueKind.String
                        && e.TryGetProperty("id", out JsonElement id) && id.ValueKind == JsonValueKind.String && !DungeonValidator.IsTrapTeam(team.GetString()!))
                    {
                        seen++;
                        string name = id.GetString()!;
                        if (!DisplayNames.IsNamed(name)) missing.Add($"{Path.GetFileName(file)} : {name} → « {DisplayNames.Of(name)} »");
                    }
                    foreach (JsonProperty p in e.EnumerateObject()) Walk(p.Value);
                }
                else if (e.ValueKind == JsonValueKind.Array)
                    foreach (JsonElement x in e.EnumerateArray()) Walk(x);
            }
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(file));
            Walk(doc.RootElement);
        }
        Assert.True(seen > 300, $"{seen} combattants seulement : la lecture des zones a changé ?");
        Assert.True(missing.Count == 0, "Sans nom d'affichage :\n" + string.Join("\n", missing));
    }
}
