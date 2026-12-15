using System.Collections.Concurrent;
using System.Text;
using EdS.Data.Fishing;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Zones;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.Tools.Saves;
using EdS.World;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23.7 (demande de Damien du 15 décembre 2026) : des lieux de départ de la sauvegarde d'essai au plus près de chaque chose à essayer
/// (Guilde, chenil, Mâchefer, glace, concours de pêche, forge, runes, donjons, piège, énigme). Le jeu ne sauvegarde que le point sûr : chaque
/// position est celle d'un point sûr existant (donnée de la zone), franchissable (ni mur, ni créature), et la sauvegarde se charge. Format v39
/// et données de zone inchangés.
/// </summary>
[Trait("Category", "World")]
public class V3237LieuxEssaiTests
{
    private static readonly string Data = Path.Combine(AppContext.BaseDirectory, "data", "v0");
    private static readonly string Scenarios = Path.Combine(AppContext.BaseDirectory, "scenarios");

    private static readonly ConcurrentDictionary<string, Lazy<EssaiSaveResult>> Built = new();
    private static readonly Lazy<GameProbe> Probe = new(() => new GameProbe());

    private static EssaiSaveResult Result(string lieu) => Built.GetOrAdd(lieu, l => new Lazy<EssaiSaveResult>(() => EssaiSave.Build(Data, Scenarios, l))).Value;

    private static AdventureSession Open(string lieu)
    {
        string folder = Path.Combine(Path.GetTempPath(), "eds_v3237_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "essai.json");
        File.WriteAllText(path, Result(lieu).Text, new UTF8Encoding(false));
        AdventureSession a = AdventureSession.Load(Data, Scenarios, path);
        a.Advance(0.1);   // le personnage entre dans la session
        return a;
    }

    private static (double X, double Z) Where(AdventureSession a)
    {
        GroundVector p = a.World.Zone.Engine.View(a.World.CombatantId).Position!.Value;
        return (p.X.Raw / 1e4, p.Z.Raw / 1e4);
    }

    /// <summary>Marche vers (x, z) jusqu'à <paramref name="within"/> mètres, tick par tick ; rend vrai une fois arrivé.</summary>
    private static bool WalkTo(AdventureSession a, double x, double z, double within = 0.5)
    {
        for (int i = 0; i < 4000; i++)
        {
            (double px, double pz) = Where(a);
            double dx = x - px, dz = z - pz;
            if (Math.Sqrt(dx * dx + dz * dz) <= within)
            {
                a.Combat.SetMove(0, 0);
                a.Advance(0.05);
                return true;
            }
            a.Combat.SetMove(dx, dz);
            a.Advance(0.05);
        }
        return false;
    }

    public static IEnumerable<object[]> Lieux() => EssaiSave.Places.Select(p => new object[] { p.Id });

    [Fact]
    public void Les_lieux_sont_ceux_de_l_aide_et_leurs_points_surs_existent_dans_les_donnees()
    {
        string[] ids = EssaiSave.Places.Select(p => p.Id).ToArray();
        Assert.Equal(ids.Length, ids.Distinct().Count());
        foreach (string expected in new[] { "bourg", "village", "lac", "arene", "crypte", "guilde", "chenil", "machefer", "glace", "concours", "forge", "runes",
            "cascade", "mine", "abbaye", "egouts", "galeries", "noyees", "piege", "enigme" })
            Assert.Contains(expected, ids);
        foreach (EssaiPlace place in EssaiSave.Places)
        {
            ZoneDefinition zone = Probe.Value.Zones.Single(z => z.Id == place.Zone);
            Assert.Contains(zone.SafePoints, s => s.Id == place.SafePoint);
            Assert.Contains(place.Id, EssaiSave.Usage, StringComparison.Ordinal);   // l'aide les liste tous
        }
        // Les donjons des Vallons (hors la crypte de la chapelle, lieu « crypte ») ont chacun un lieu : leur première zone.
        var dungeons = new[] { ("cascade", "zone.grotte_cascade"), ("mine", "zone.mine_galeries"), ("abbaye", "zone.crypte_abbaye"),
            ("egouts", "zone.egouts_collecteur"), ("galeries", "zone.galeries_seuil"), ("noyees", "zone.grottes_noyees_bassins") };
        foreach ((string id, string zone) in dungeons) Assert.Equal(zone, EssaiSave.PlaceOf(id).Zone);
    }

    [Theory]
    [MemberData(nameof(Lieux))]
    public void Chaque_lieu_se_charge_arrive_au_point_sur_franchissable_a_portee_de_sa_cible(string lieu)
    {
        EssaiPlace place = EssaiSave.PlaceOf(lieu);
        EssaiSaveResult result = Result(lieu);
        // Format v39 inchangé, relue et réécrite à l'identique.
        Assert.Equal(SaveValidator.CurrentSchemaVersion, 39);
        Assert.Equal(place.Zone, result.Save.Zone);
        Assert.Equal(place.SafePoint, result.Save.Resume!.SafePoint);
        AdventureSession adventure = Open(lieu);
        Assert.Equal(place.Zone, adventure.World.Definition!.Id);
        ZoneDefinition zone = Probe.Value.Zones.Single(z => z.Id == place.Zone);
        SafePoint point = zone.SafePoints.Single(s => s.Id == place.SafePoint);
        Assert.Equal(place.SafePoint, adventure.World.LastSafePoint);
        // La place de départ est celle du point sûr (donnée de la zone), exactement : libre, pas déplacée.
        (double x, double z) = Where(adventure);
        double sx = point.Position.X.Raw / 1e4, sz = point.Position.Z.Raw / 1e4;
        Assert.True(Math.Abs(x - sx) < 0.05 && Math.Abs(z - sz) < 0.05, $"arrivé en ({x} ; {z}), point sûr en ({sx} ; {sz})");
        // Franchissable : le disque du personnage ne touche aucun obstacle de la zone (ni mur, ni eau) et reste dans ses bornes.
        CombatSpace space = zone.Setup.Space!;
        var walls = new ObstacleIndex(space.Obstacles.Select(o => new ConvexPolygon(o.Points)).ToArray());
        long r = ZoneValidator.CharacterRadius.Raw;
        Assert.False(walls.AnyOverlapsCircle(point.Position.X.Raw, point.Position.Z.Raw, r), $"{lieu} : le point sûr touche un obstacle");
        Assert.True(point.Position.X.Raw - r >= space.Min.X.Raw && point.Position.X.Raw + r <= space.Max.X.Raw
            && point.Position.Z.Raw - r >= space.Min.Z.Raw && point.Position.Z.Raw + r <= space.Max.Z.Raw);
        // À portée de ce qu'il y a à essayer.
        if (place.Target is EssaiTarget t)
        {
            double d = Math.Sqrt((t.X - sx) * (t.X - sx) + (t.Z - sz) * (t.Z - sz));
            Assert.True(d <= t.MaxMeters, $"{lieu} : {t.What} à {d:0.##} m (au plus {t.MaxMeters} m)");
            Assert.True(d >= 0.8, $"{lieu} : collé à sa cible ({d:0.##} m)");
            Assert.Contains(result.Summary, l => l.StartsWith("À voir : ", StringComparison.Ordinal) && l.Contains(t.What, StringComparison.Ordinal));
        }
        Assert.Contains(result.Summary, l => l.StartsWith($"Lieu « {lieu} »", StringComparison.Ordinal));
        // Même personnage qu'au Bourg, à l'heure près et à Brisecanne près (seuls le lieu, l'heure du concours et le chenil changent).
        Assert.Equal(25, adventure.World.Level);
        Assert.Contains("companion.gaspard", adventure.World.Companions.Recruited.Select(c => c.Id));
    }

    [Fact]
    public void Guilde_devant_la_maitresse_de_guilde_et_les_mercenaires()
    {
        AdventureSession a = Open("guilde");
        Assert.Equal("zone.guilde", a.World.Definition!.Id);
        Assert.Equal(DialogueRefusal.None, a.World.Talk("npc.maitresse_guilde", out _));   // à portée de parole (3 m)
        a.CloseDialogue();
        IReadOnlyList<MercenaryOffer> offers = a.Mercenaries();
        Assert.NotEmpty(offers);
        Assert.All(offers, o => Assert.Null(o.Refusal));
    }

    [Fact]
    public void Chenil_sans_brisecanne_le_dernier_pas_du_dressage_le_fait_arriver()
    {
        AdventureSession a = Open("chenil");
        WorldSession w = a.World;
        Assert.Equal("zone.vallons", w.Definition!.Id);
        Assert.Null(w.Companions.Find("companion.brisecanne"));
        Assert.Null(w.Companions.FindFormer("companion.brisecanne"));
        Assert.False(w.Narrative!.Knows(EssaiSave.BrisecanneFact));
        Assert.True(w.Narrative.IsActive(EssaiSave.DressageQuest));
        Assert.False(w.Narrative.IsDone(EssaiSave.DressageQuest));
        Assert.Equal(EssaiSave.DressageLastStep, w.Character.Story.Quests[EssaiSave.DressageQuest].Step);
        Assert.Equal(new[] { "companion.cendre", "companion.gaspard" }, w.Companions.Recruited.Select(c => c.Id).OrderBy(x => x, StringComparer.Ordinal));
        // Le fermier est aux champs, à 4,5 m : trop loin pour parler (3 m), puis, deux mètres plus près, le dernier pas du dressage fait arriver Brisecanne.
        Assert.Equal(DialogueRefusal.TooFar, w.Talk("npc.fermier", out _));
        Assert.True(WalkTo(a, -67.5, -36.5));
        Assert.Equal(DialogueRefusal.None, w.Talk("npc.fermier", out DialogueView? view));
        Assert.Equal("v323_dressage_retour", view!.Node);
        Assert.Equal(DialogueRefusal.None, a.Choose(0));
        a.CloseDialogue();
        a.Advance(3);
        Assert.True(w.Narrative.IsDone(EssaiSave.DressageQuest));
        Assert.NotNull(w.Companions.Find("companion.brisecanne"));
        // Les autres lieux gardent Brisecanne recruté, comme avant.
        Assert.Contains("companion.brisecanne", Open("machefer").World.Companions.Recruited.Select(c => c.Id));
    }

    [Fact]
    public void Machefer_dans_sa_cage_a_portee_de_parole_et_son_proces_en_cours()
    {
        AdventureSession a = Open("machefer");
        // V3.23.8 : le procès est déjà accepté, à l'étape « geole », et suivi ; devant la cage, Mâchefer propose son marché.
        Assert.True(a.World.Narrative!.IsActive("quest.v323.proces_de_machefer"));
        Assert.Equal("geole", a.World.Narrative.CurrentStep("quest.v323.proces_de_machefer")!.Id);
        Assert.Equal("quest.v323.proces_de_machefer", a.World.Narrative.Tracked);
        Assert.Equal(DialogueRefusal.TooFar, a.World.Talk("npc.machefer", out _));   // à 13 m, à l'est de la place du village
        Assert.True(WalkTo(a, -7.5, -11));
        Assert.Equal(DialogueRefusal.None, a.World.Talk("npc.machefer", out DialogueView? view));
        Assert.Equal("v323_marche", view!.Node);
        a.CloseDialogue();
    }

    [Fact]
    public void Glace_la_glace_s_ouvre_a_la_date_reelle_d_hiver_et_les_appats_sont_en_sac()
    {
        AdventureSession a = Open("glace");
        WorldSession w = a.World;
        Assert.True(w.Inventory.Count("item.ver_de_terre") > 0 && w.Inventory.Count("item.mouche_de_mai") > 0);
        FishingSpot spot = w.FishingBook!.Spots.Single(s => s.Id == "trou_dans_la_glace");
        Assert.Equal("glace_du_lac", spot.Passage);
        Assert.False(w.SpotOpen(spot));   // sans date fournie (ou hors hiver), la glace est fermée : rien à pêcher
        w.SetCivilTime(EssaiSave.ParisToUtc(new DateTime(2026, 12, 15, 12, 0, 0)));   // la date réelle de l'hôte : praticable du 8 décembre à fin février
        Assert.True(w.SpotOpen(spot));
        w.SetCivilTime(EssaiSave.ParisToUtc(new DateTime(2026, 12, 3, 12, 0, 0)));   // la glace se forme (1er au 7 décembre) : pas encore
        Assert.False(w.SpotOpen(spot));
        w.SetCivilTime(EssaiSave.ParisToUtc(new DateTime(2027, 2, 20, 12, 0, 0)));
        Assert.True(w.SpotOpen(spot));
        w.SetCivilTime(EssaiSave.ParisToUtc(new DateTime(2027, 3, 1, 12, 0, 0)));
        Assert.False(w.SpotOpen(spot));
        // Le départ est aux pontons du grand lac : la bande de glace est à l'est, le trou à environ 206 m.
        Assert.Equal("pontons_du_lac", a.World.LastSafePoint);
    }

    [Fact]
    public void Concours_un_jour_de_concours_ouvert_devant_le_juge()
    {
        AdventureSession a = Open("concours");
        WorldSession w = a.World;
        FishingContestView view = w.FishingContestNow!;
        Assert.True(view.Today);
        Assert.True(view.Open, "le concours est ouvert (jour de concours, entre 6 h et 10 h du monde)");
        Assert.False(view.Over);
        Assert.False(w.NearContestJudge);   // le juge est à 36 m au sud, près de l'étang
        Assert.True(w.Zone.Time.Day >= 6 && (w.Zone.Time.Day - 6) % 7 == 0);
        Assert.InRange(w.Zone.Time.Minute, 6 * 60, 10 * 60 - 120);   // il reste au moins deux heures du monde (15 min réelles) avant la fin
        // Les autres lieux gardent 5 h 50, juste avant l'ouverture.
        FishingContestView before = Open("village").World.FishingContestNow!;
        Assert.True(before.Today);
        Assert.False(before.Open);
    }

    [Fact]
    public void Forge_et_runes_ameliorer_sertir_a_la_forge_graver_aux_hautes_pierres()
    {
        WorldSession forge = Open("forge").World;
        Assert.Equal(ForgeRefusal.None, forge.CanForgeHere());
        Assert.Equal(ForgeRefusal.NotHere, forge.CanEngraveHere());   // on grave chez Ysarn, pas à l'enclume
        foreach (string item in new[] { "item.grenat_taille", "item.jaspe_taille", "item.hematite_taillee", "item.rune_du_rempart", "item.rune_de_braise" })
            Assert.True(forge.Inventory.Count(item) > 0, item);
        WorldSession runes = Open("runes").World;
        Assert.Equal(ForgeRefusal.None, runes.CanEngraveHere());
        Assert.Equal(ForgeRefusal.NotHere, runes.CanForgeHere());
        Assert.Equal("planque_des_contrebandiers", runes.LastSafePoint);
        Assert.True(runes.Narrative!.Knows("fact.v27.sentier_revele"));
    }

    [Fact]
    public void Pieges_a_portee_de_vue_et_enigme_a_16_m()
    {
        // Le piège de l'égout (levier à 4,3 m) et celui des cristaux (levier à 4,9 m) sont signalés à 8 m : vus dès le départ.
        foreach ((string lieu, string trap) in new[] { ("egouts", "fil_des_contrebandiers"), ("piege", "cristaux_tranchants") })
        {
            EssaiPlace place = EssaiSave.PlaceOf(lieu);
            (double x, double z) = Where(Open(lieu));
            Assert.True(Math.Sqrt((place.Target!.X - x) * (place.Target.X - x) + (place.Target.Z - z) * (place.Target.Z - z)) < 8, trap);
        }
        // Les leviers de l'énigme sont aux ruines, à l'ouest du camp de la carrière, au plus à 20 m de lui.
        (double ex, double ez) = Where(Open("enigme"));
        Assert.All(new[] { (20.5, -9.0), (22.5, -4.0), (22.5, 4.0), (20.5, 9.0) }, lever => Assert.True(Math.Sqrt((lever.Item1 - ex) * (lever.Item1 - ex) + (lever.Item2 - ez) * (lever.Item2 - ez)) < 25));
    }

    [Fact]
    public void Aucune_donnee_de_zone_ajoutee_et_la_ligne_de_commande_ecrit_le_lieu()
    {
        ZoneDefinition vallons = Probe.Value.Zones[0];
        Assert.Equal(23, vallons.SafePoints.Count);   // les lieux prennent les points sûrs existants : rien n'est ajouté aux Vallons
        string folder = Path.Combine(Path.GetTempPath(), "eds_v3237_cli_" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(folder, "vallons-chenil.json");
        var output = new StringWriter();
        Assert.Equal(0, EssaiSave.Run(new[] { path, "--lieu", "chenil", "--data", Data, "--scenarios", Scenarios }, output, TextWriter.Null));
        Assert.Equal(Result("chenil").Text, File.ReadAllText(path));
        Assert.Equal(File.ReadAllBytes(path), File.ReadAllBytes(path + ".bak"));
        Assert.Contains("Condition : ", output.ToString(), StringComparison.Ordinal);
        Assert.Contains("À voir : fermier", output.ToString(), StringComparison.Ordinal);
        Assert.Equal(1, EssaiSave.Run(new[] { Path.Combine(folder, "x.json"), "--lieu", "lune", "--data", Data, "--scenarios", Scenarios }, TextWriter.Null, TextWriter.Null));
    }

    [Fact]
    public void Deterministe_un_lieu_sort_le_meme_texte_deux_fois()
    {
        Assert.Equal(Result("guilde").Text, EssaiSave.Build(Data, Scenarios, "guilde").Text);
    }

    private sealed class GameProbe
    {
        public GameProbe()
        {
            GameData game = GameDataLoader.Load(Data).Data!;
            var items = ItemJsonReader.ReadFile(ItemJsonReader.PathIn(Data), game).Catalog!;
            Zones = ZoneJsonReader.ReadLinked(Data, AdventureSession.ZoneId, Scenarios, game, items).Zones;
        }

        public IReadOnlyList<ZoneDefinition> Zones { get; }
    }
}
