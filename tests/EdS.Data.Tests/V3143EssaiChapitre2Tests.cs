using System.Text.Json.Nodes;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.Simulation.Engine;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.14.3 (essai joué du 10 décembre 2026, chapitre 2 de bout en bout) : le chapitre 2 joué par la session du jeu
/// (<see cref="AdventureSession"/>), comme l'essai : partie du début du chapitre 2 (Gaspard, niveau 6, équipement du chapitre 1), marche
/// jusqu'au bourg par la route, portes, dialogues à la touche F, boutique de Mathurin et son bouton Parler, voyage rapide, guilde. Le combat
/// de l'archer des ruines est annoncé à l'histoire sans être livré (comme <see cref="V192Chapitre2Tests"/> : son équilibre est une question
/// posée à Damien). Défauts corrigés : l'invite de la touche F suit ce qu'elle fait (« commercer » seulement si la boutique s'ouvre) ; la
/// quête qui attend un marchand le rappelle (invite et boutique).
/// </summary>
[Trait("Category", "World")]
public class V3143EssaiChapitre2Tests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v3143_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    internal static AdventureSession Load(string save)
    {
        AdventureSession a = AdventureSession.Load(DataDirectory, Path.Combine(AppContext.BaseDirectory, "scenarios"), save);
        a.Advance(0.05);
        return a;
    }

    /// <summary>
    /// Partie du début du chapitre 2, faite depuis une vraie partie neuve sauvegardée : niveau 6, l'équipement d'Odile et de Maëlle porté,
    /// le chapitre 1 fini jusqu'à Gaspard, la porte du moulin ouverte, reprise au camp de la carrière.
    /// </summary>
    private AdventureSession ChapterTwo()
    {
        AdventureSession a = Load(ChapterTwoSave(_folder, 740, "camp_de_la_carriere"));
        Assert.Null(a.SaveProblem);
        Assert.Equal(6, a.World.Level);
        a.DrainMessages();
        return a;
    }

    /// <summary>
    /// V3.14.4 : la sauvegarde du début du chapitre 2 (aussi celle de la fin du chapitre 1, chez Gaspard), écrite dans
    /// <paramref name="folder"/> : <paramref name="xp"/> points d'expérience, reprise au point sûr <paramref name="resume"/> ; rend son chemin.
    /// </summary>
    internal static string ChapterTwoSave(string folder, long xp, string resume)
    {
        string save = Path.Combine(folder, "partie", "sauvegarde.json");
        AdventureSession fresh = Load(save);
        fresh.Save();
        JsonObject root = JsonNode.Parse(File.ReadAllText(save))!.AsObject();
        JsonObject data = root["data"]!.AsObject(), hero = data["character"]!.AsObject();
        hero["xp"] = xp;
        var gear = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["belt"] = "item.ceinture_de_corde", ["bracers"] = "item.brassards_de_cuir", ["chest"] = "item.gambison", ["cloak"] = "item.cape_de_laine",
            ["feet"] = "item.bottes_de_cuir", ["hands"] = "item.gants_de_cuir", ["head"] = "item.coiffe_de_cuir", ["legs"] = "item.braies_de_toile",
            ["shard"] = "item.eclat_du_seuil_endormi", ["shield"] = "item.targe_d_osier", ["shoulders"] = "item.epaulieres_de_cuir",
            ["weapon"] = "item.hachette_du_bucheron",
        };
        var equipment = new JsonObject();
        foreach (KeyValuePair<string, string> g in gear) equipment[g.Key] = g.Value;
        hero["equipment"] = equipment;
        hero["inventory"] = new JsonArray(new JsonObject { ["item"] = "item.potion_de_soin", ["count"] = 2 });
        hero["money"] = 230;
        JsonObject story = hero["story"]!.AsObject();
        story["facts"] = new JsonArray(new[] { "fact.ch1.silhouette", "fact.ch1.souvenir.a_revivre", "fact.croc_gris.vaincu", "fact.met.maelle", "fact.met.odile",
            "fact.moulin.porte_ouverte", "fact.traces.recit" }.OrderBy(f => f, StringComparer.Ordinal).Select(f => (JsonNode)f!).ToArray());
        story["quests"] = new JsonObject
        {
            ["quest.reveil"] = new JsonObject { ["step"] = "done", ["progress"] = 0 },
            ["quest.traces_sous_le_moulin"] = new JsonObject { ["step"] = "gaspard", ["progress"] = 0 },
        };
        story["tracked"] = "quest.traces_sous_le_moulin";
        data["resume"] = new JsonObject { ["safePoint"] = resume };
        var consumed = data["consumed"]!.AsArray().Select(n => (string)n!).ToList();
        consumed.AddRange(new[] { "zone.vallons/passage/moulin", "zone.vallons/safe/camp_de_la_carriere" });
        data["consumed"] = new JsonArray(consumed.Distinct(StringComparer.Ordinal).OrderBy(c => c, StringComparer.Ordinal).Select(c => (JsonNode)c!).ToArray());
        File.WriteAllText(save, root.ToJsonString());
        File.Delete(save + ".bak");
        return save;
    }

    private static (double X, double Z) Pos(AdventureSession a)
    {
        GroundVector p = a.World.Zone.Engine.View(a.World.CombatantId).Position!.Value;
        return (p.X.Raw / (double)Fixed.One.Raw, p.Z.Raw / (double)Fixed.One.Raw);
    }

    /// <summary>
    /// Marche par les points donnés, sans combattre (le joueur passe son chemin) ; rend faux si le personnage tombe ou reste bloqué 4 s, ou
    /// si la zone change.
    /// </summary>
    private static bool Walk(AdventureSession a, params (double X, double Z)[] points)
    {
        string zone = a.World.Definition!.Id;
        foreach ((double X, double Z) to in points)
        {
            (double X, double Z) last = Pos(a);
            double since = 0;
            for (double t = 0; ; t += 0.1)
            {
                if (t > 300 || a.MustContinue || a.World.Definition!.Id != zone) return false;
                (double x, double z) = Pos(a);
                double dx = to.X - x, dz = to.Z - z;
                if (Math.Sqrt(dx * dx + dz * dz) < 0.5) break;
                a.Combat.SetMove(dx, dz);
                a.Advance(0.1);
                if ((since += 0.1) >= 4)
                {
                    (double nx, double nz) = Pos(a);
                    if (Math.Sqrt((nx - last.X) * (nx - last.X) + (nz - last.Z) * (nz - last.Z)) < 1) return false;
                    last = (nx, nz);
                    since = 0;
                }
            }
        }
        a.Combat.SetMove(0, 0);
        a.Advance(0.1);
        return !a.MustContinue;
    }

    /// <summary>F près d'un PNJ, puis les réponses données ; rend le premier nœud ouvert.</summary>
    private static string? Talk(AdventureSession a, params int[] choices)
    {
        Assert.True(a.Interact());
        string? first = a.Dialogue?.Node;
        foreach (int c in choices) Assert.Equal(DialogueRefusal.None, a.Choose(c));
        a.CloseDialogue();
        a.Advance(0.2);
        return first;
    }

    private static string? Step(AdventureSession a, string quest) => a.World.Narrative!.CurrentStep(quest)?.Id;

    private static void Door(AdventureSession a, string zone)
    {
        Assert.True(a.UseDoor());
        a.Advance(0.2);
        Assert.Equal(zone, a.World.Definition!.Id);
    }

    private const string Bourg = "quest.bourg_d_aube";

    [Fact]
    public void Le_chapitre_2_se_joue_de_bout_en_bout_par_la_session_du_jeu()
    {
        AdventureSession a = ChapterTwo();
        // Gaspard, au camp de la carrière : « J'irai au bourg. »
        Assert.True(Walk(a, (26.5, -12.5)));
        Assert.Equal("ch1_souvenir", Talk(a, 1));
        Assert.Equal("chapelle", Step(a, Bourg));
        // La route du bourg, en passant (le sanglier et l'archer des ruines engagent en chemin, puis lâchent).
        Assert.True(Walk(a, (22, -4), (20.5, 0.5), (7.5, 0.5), (1.8, -0.2), (-8, 1), (-16, 1), (-24, -1), (-50, -1), (-80, -1), (-99, -1), (-300, -20),
            (-500, -40), (-697, -50), (-710, -50), (-1010, -70)), "la route du bourg");
        Assert.True(Walk(a, (-1052, -35), (-1081, -35), (-1086, -38), (-1099, -38), (-1105, -39.6)), "les rues du bourg");
        Assert.Contains(a.TravelDestinations(), d => d.SafePoint == "place_du_bourg");
        // Sœur Albe, dans la chapelle (l'allée du milieu, entre les bancs).
        Door(a, "zone.chapelle");
        Assert.True(Walk(a, (0, -5.5), (0, 2.6), (3.0, 3.0)));
        Assert.Equal("ch2_eclat", Talk(a, 0, 1, 0));
        Assert.Equal("mathurin", Step(a, Bourg));
        Assert.True(Walk(a, (0, 2.6), (0, -6.6)));
        Door(a, "zone.vallons");
        // Mathurin : F ouvre sa boutique ; l'invite et la boutique rappellent que la quête l'attend ; le bouton Parler ouvre son dialogue.
        Assert.True(Walk(a, (-1101, -38), (-1098, -33), (-1101, -31.2)));
        Door(a, "zone.auberge");
        Assert.True(Walk(a, (3.75, 1.75)));
        Assert.Equal("npc.aubergiste", a.NpcInReach!.Id);
        Assert.True(a.OpensShop(a.NpcInReach));
        Assert.True(a.AwaitsTalk(a.NpcInReach));
        Assert.True(a.Interact());
        Assert.NotNull(a.Shop);
        Assert.True(a.ShopkeeperAwaited);
        Assert.True(a.TalkToShopkeeper());
        Assert.Equal("ch2_vol", a.Dialogue?.Node);
        Assert.Equal(DialogueRefusal.None, a.Choose(1));
        Assert.Equal(DialogueRefusal.None, a.Choose(0));
        a.Advance(0.2);
        Assert.Equal("renart", Step(a, Bourg));
        Assert.True(Walk(a, (1.8, 0), (1.8, -3.0), (0.3, -3.7)));
        Door(a, "zone.vallons");
        // Renart : son étal est fermé avant son aveu ; F ouvre son dialogue (et l'invite dit « parler »).
        Assert.True(Walk(a, (-1098, -33), (-1092, -38), (-1086, -38), (-1080, -37.6)));
        Assert.Equal("npc.renart", a.NpcInReach!.Id);
        Assert.False(a.OpensShop(a.NpcInReach));
        Assert.Equal("ch2_piste", Talk(a, 0, 0));
        Assert.Equal("ruines", Step(a, Bourg));
        // Les ruines : voyage rapide au camp ; la victoire sur l'archer qui fait le guet est annoncée à l'histoire (sans le combat).
        Assert.Equal(TravelRefusal.None, a.Travel("zone.vallons", "camp_de_la_carriere"));
        a.Advance(0.2);
        a.World.Narrative!.Defeated("archer", "archer");
        a.Advance(0.2);
        Assert.Equal("retour", Step(a, Bourg));
        Assert.Equal(1, a.World.Inventory.Count("item.bourse_d_eclats"));
        Assert.Equal(TravelRefusal.None, a.Travel("zone.vallons", "place_du_bourg"));
        a.Advance(0.2);
        // La bourse rendue à Sœur Albe (« Voici : Bourse d'éclats volés ×1 », sa troisième réponse : V3.23.8, « Autre chose à me demander ? »
        // passe devant, les livraisons suivant les réponses du nœud).
        Assert.True(Walk(a, (-1086, -38), (-1099, -38), (-1105, -39.6)));
        Door(a, "zone.chapelle");
        Assert.True(Walk(a, (0, -5.5), (0, 2.6), (3.0, 3.0)));
        Assert.Equal("ch2_bourse", Talk(a, 2));
        Assert.Equal("guilde", Step(a, Bourg));
        Assert.True(Walk(a, (0, 2.6), (0, -6.6)));
        Door(a, "zone.vallons");
        // La guilde : F ouvre le tableau de Dame Brunehilde ; on s'inscrit.
        Assert.True(Walk(a, (-1106, -38), (-1112, -38), (-1123, -38.6)));
        Door(a, "zone.guilde");
        Assert.True(Walk(a, (0, 1.0)));
        Assert.True(a.Interact());
        Assert.True(a.GuildOpen);
        Assert.Equal(GuildRefusal.None, a.JoinGuild());
        a.CloseGuild();
        a.Advance(0.2);
        Assert.Equal("aveu", Step(a, Bourg));
        Assert.True(Walk(a, (0, -2.7)));
        Door(a, "zone.vallons");
        // Renart avoue : fin du chapitre 2.
        Assert.True(Walk(a, (-1112, -38), (-1099, -38), (-1086, -38), (-1080, -37.6)));
        Assert.Equal("ch2_aveu", Talk(a, 1, 0));
        Assert.True(a.World.Narrative!.IsDone(Bourg));
        Assert.True(a.World.Narrative.Knows("fact.ch2.vers_les_champs"));
    }
    [Fact]
    public void Sans_PNJ_ni_quete_rien_n_est_attendu()
    {
        AdventureSession a = ChapterTwo();
        Assert.False(a.OpensShop(null!));
        Assert.False(a.AwaitsTalk(null!));
        Assert.False(a.ShopkeeperAwaited);   // aucune boutique ouverte
    }

    private static string Read(params string[] parts) =>
        File.ReadAllText(Path.Combine(new[] { Lot93UnityPackageTests.Root }.Concat(parts).ToArray())).Replace("\r\n", "\n");

    [Fact]
    public void L_invite_la_boutique_et_les_annonces_suivent_la_regle()
    {
        string game = Read("unity", "Assets", "EdS", "Game", "EdsGame.cs");
        Assert.Contains("if (a.OpensShop(npc))", game, StringComparison.Ordinal);
        Assert.Contains("a.AwaitsTalk(npc) ? \"text.ui.trade_hint_talk\" : \"text.ui.trade_hint\"", game, StringComparison.Ordinal);
        Assert.DoesNotContain("if (a.IsMerchant(npc.Id)) return Hint(", game, StringComparison.Ordinal);
        Assert.Contains("if (_adventure != null && _adventure.Dialogue != null)", game, StringComparison.Ordinal);
        string shop = Read("unity", "Assets", "EdS", "Game", "AdventureBook.Merchant.cs");
        Assert.Contains("bool awaited = a.ShopkeeperAwaited;", shop, StringComparison.Ordinal);
        Assert.Contains("UiKit.Show(_shopTalkQuest.Rect, awaited);", shop, StringComparison.Ordinal);
        string fr = Read("data", "v0", "world", "texts", "fr.json");
        Assert.Contains("\"text.ui.trade_hint_talk\": \"F : commercer avec {0} · pour ta quête : son bouton Parler\"", fr, StringComparison.Ordinal);
        Assert.Contains("\"text.ui.shop.talk_quest\": \"Parler (quête)\"", fr, StringComparison.Ordinal);
        Assert.Contains("\"text.ui.shop.talk_awaited\":", fr, StringComparison.Ordinal);
    }
}
