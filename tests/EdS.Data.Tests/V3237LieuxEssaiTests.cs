using System.Collections.Concurrent;
using System.Text;
using EdS.Data.Characters;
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
/// <para>V3.23.11 (sauvegarde v40) : un lieu qui a une cible part d'une place exacte à 2 ou 3 m d'elle (1,5 m pour le ponton, 2 m pour le
/// juge), face à elle ; le point sûr du lieu reste celui de la reprise si la place ne va pas. Les lieux des donjons sont devant leur entrée,
/// dehors.</para>
/// </summary>
[Trait("Category", "World")]
public class V3237LieuxEssaiTests
{
    private static readonly string Data = Path.Combine(AppContext.BaseDirectory, "data", "v0");
    private static readonly string Scenarios = Path.Combine(AppContext.BaseDirectory, "scenarios");

    private static readonly ConcurrentDictionary<string, Lazy<EssaiSaveResult>> Built = new();
    private static readonly Lazy<GameProbe> Probe = new(() => new GameProbe());

    private static EssaiSaveResult Result(string lieu) => Built.GetOrAdd(lieu, l => new Lazy<EssaiSaveResult>(() => EssaiSave.Build(Data, Scenarios, l))).Value;

    private static AdventureSession Open(string lieu, long? civilUtc = null)
    {
        string folder = Path.Combine(Path.GetTempPath(), "eds_v3237_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "essai.json");
        File.WriteAllText(path, Result(lieu).Text, new UTF8Encoding(false));
        // V3.23.11 : la glace se juge un jour d'hiver (la date réelle, connue au chargement comme dans le jeu).
        long? civil = civilUtc ?? (lieu == "glace" ? EssaiSave.WinterProbe : null);
        AdventureSession a = civil is long c ? AdventureSession.LoadAt(Data, Scenarios, path, c) : AdventureSession.Load(Data, Scenarios, path);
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

    private static readonly Lazy<CharacterProgression> Progression = new(() =>
        ProgressionJsonReader.ReadFile(ProgressionJsonReader.PathIn(Data), GameDataLoader.Load(Data).Data!).Progression!);

    /// <summary>V3.23.11 : la sauvegarde du lieu chargée sans date (comme avant V3.23.11 : la date arrive après le chargement).</summary>
    private static AdventureSession LoadPlain(string lieu)
    {
        string folder = Path.Combine(Path.GetTempPath(), "eds_v3237_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "essai.json");
        File.WriteAllText(path, Result(lieu).Text, new UTF8Encoding(false));
        AdventureSession a = AdventureSession.Load(Data, Scenarios, path);
        a.Advance(0.1);
        return a;
    }

    /// <summary>V3.23.14 : sans les lieux calculés à la fabrication (Grand Solitaire, rares nommées : <c>V32314EssaiTests</c>).</summary>
    public static IEnumerable<object[]> Lieux() => EssaiSave.Places.Where(p => !EssaiSave.IsDynamic(p.Id)).Select(p => new object[] { p.Id });

    [Fact]
    public void Les_lieux_sont_ceux_de_l_aide_et_leurs_points_surs_existent_dans_les_donnees()
    {
        string[] ids = EssaiSave.Places.Select(p => p.Id).ToArray();
        Assert.Equal(ids.Length, ids.Distinct().Count());
        foreach (string expected in new[] { "bourg", "village", "lac", "arene", "crypte", "guilde", "chenil", "machefer", "glace", "concours", "ponton", "forge", "runes",
            "cascade", "mine", "abbaye", "egouts", "galeries", "noyees", "piege", "enigme" })
            Assert.Contains(expected, ids);
        foreach (EssaiPlace place in EssaiSave.Places)
        {
            ZoneDefinition zone = Probe.Value.Zones.Single(z => z.Id == place.Zone);
            Assert.Contains(zone.SafePoints, s => s.Id == place.SafePoint);
            Assert.Contains(place.Id, EssaiSave.Usage, StringComparison.Ordinal);   // l'aide les liste tous
        }
        // V3.23.11 : les donjons des Vallons (hors la crypte de la chapelle, lieu « crypte », et les égouts, lieu « egouts » au levier de leur
        // piège) ont chacun un lieu devant leur entrée, dehors : la cible est la porte des Vallons qui mène à leur première zone.
        ZoneDefinition vallons = Probe.Value.Zones[0];
        var dungeons = new[] { ("cascade", "zone.grotte_cascade"), ("mine", "zone.mine_galeries"), ("abbaye", "zone.crypte_abbaye"),
            ("galeries", "zone.galeries_seuil"), ("noyees", "zone.grottes_noyees_bassins") };
        foreach ((string id, string zone) in dungeons)
        {
            EssaiPlace place = EssaiSave.PlaceOf(id);
            Assert.Equal(vallons.Id, place.Zone);
            Door door = vallons.Doors.Single(d => d.To == zone);
            Assert.Equal((door.Position.X.Raw / 1e4, door.Position.Z.Raw / 1e4), (place.Target!.X, place.Target.Z));
        }
        Assert.Equal("zone.egouts_collecteur", EssaiSave.PlaceOf("egouts").Zone);
    }

    [Theory]
    [MemberData(nameof(Lieux))]
    public void Chaque_lieu_se_charge_a_sa_place_franchissable_face_a_sa_cible(string lieu)
    {
        EssaiPlace place = EssaiSave.PlaceOf(lieu);
        EssaiSaveResult result = Result(lieu);
        // V3.23.11 : format v40, relue et réécrite à l'identique.
        Assert.Equal(48, SaveValidator.CurrentSchemaVersion);   // V3.24.2 : 43 (chronique du Bourg) ; V3.24.1 : 42 (cloches) ; V3.23.12 : 41 (dégâts du héros lui-même)
        Assert.Equal(place.Zone, result.Save.Zone);
        Assert.Equal(place.SafePoint, result.Save.Resume!.SafePoint);
        SaveLoadResult reread = SaveJsonReader.Read(result.Text);
        Assert.True(reread.IsValid, reread.Report.ToString());
        Assert.Equal(result.Text, SaveJsonReader.Write(reread.Save!));
        AdventureSession adventure = Open(lieu);
        Assert.Equal(place.Zone, adventure.World.Definition!.Id);
        ZoneDefinition zone = Probe.Value.Zones.Single(z => z.Id == place.Zone);
        SafePoint point = zone.SafePoints.Single(s => s.Id == place.SafePoint);
        Assert.Equal(place.SafePoint, adventure.World.LastSafePoint);
        (double x, double z) = Where(adventure);
        CombatSpace space = zone.Setup.Space!;
        var walls = new ObstacleIndex(space.Obstacles.Select(o => new ConvexPolygon(o.Points)).ToArray());
        long r = ZoneValidator.CharacterRadius.Raw;
        if (place.Target is EssaiTarget t)
        {
            // Une place exacte, à la distance voulue de la cible, face à elle, prise telle quelle au chargement.
            SavedResumePosition spot = result.Save.Resume.Position!;
            Assert.Equal(spot.Facing, adventure.ResumedAtPlace);
            double sx = spot.At.X.Raw / 1e4, sz = spot.At.Z.Raw / 1e4;
            Assert.True(Math.Abs(x - sx) < 0.05 && Math.Abs(z - sz) < 0.05, $"{lieu} : arrivé en ({x} ; {z}), place sauvegardée ({sx} ; {sz})");
            double d = Math.Sqrt((t.X - sx) * (t.X - sx) + (t.Z - sz) * (t.Z - sz));
            IReadOnlyList<double> wanted = EssaiSave.ApproachMeters(place);
            Assert.True(d >= wanted.Min() - 0.01 && d <= wanted.Max() + 0.01 && d <= t.MaxMeters + 0.01, $"{lieu} : {t.What} à {d:0.###} m");
            Assert.InRange(d, 1.25, 3.01);
            // Le regard va vers la cible : même direction (produit vectoriel nul à l'arrondi près, produit scalaire positif).
            double fx = spot.Facing.X.Raw / 1e4, fz = spot.Facing.Z.Raw / 1e4, tx = t.X - sx, tz = t.Z - sz;
            Assert.True(fx * tx + fz * tz > 0 && Math.Abs(fx * tz - fz * tx) / Math.Sqrt(fx * fx + fz * fz) < 0.01, $"{lieu} : regard ({fx} ; {fz}) vers ({tx} ; {tz})");
            // Franchissable : dans les bornes, et hors de tout obstacle de la zone sauf la glace l'hiver (passage saisonnier ouvert).
            Assert.True(spot.At.X.Raw - r >= space.Min.X.Raw && spot.At.X.Raw + r <= space.Max.X.Raw && spot.At.Z.Raw - r >= space.Min.Z.Raw && spot.At.Z.Raw + r <= space.Max.Z.Raw);
            if (lieu != "glace") Assert.False(walls.AnyOverlapsCircle(spot.At.X.Raw, spot.At.Z.Raw, r), $"{lieu} : la place touche un obstacle");
            Assert.True(WorldSession.ResumePlaceFree(result.Save, zone, Progression.Value, spot.At, AdventureSession.ZoneId,
                lieu == "glace" ? WorldSession.SeasonalOpenKeys(zone, adventure.World.Seasons, EssaiSave.WinterProbe) : null, adventure.World.DungeonBook));
            Assert.False(WorldSession.NearTrap(adventure.World.DungeonBook, zone.Id, spot.At), $"{lieu} : place à l'attention d'un piège");
            Assert.Contains(result.Summary, l => l.StartsWith("À voir : ", StringComparison.Ordinal) && l.Contains(t.What, StringComparison.Ordinal));
            // Les compagnons apparaissent près du héros, comme d'habitude.
            adventure.Advance(1);
            int near = 0;
            foreach (string id in adventure.World.Zone.Engine.CombatantIds)
                if (adventure.World.CompanionOfCombatant(id) is string companion && adventure.World.Zone.Engine.View(id).Position is GroundVector c)
                {
                    Assert.True(Math.Sqrt(Math.Pow(c.X.Raw / 1e4 - sx, 2) + Math.Pow(c.Z.Raw / 1e4 - sz, 2)) < 12, $"{lieu} : {companion} loin du héros");
                    near++;
                }
            Assert.True(near > 0 || zone.Indoor || adventure.World.Definition!.Sheltered, $"{lieu} : aucun compagnon près du héros");
        }
        else
        {
            // Sans cible : au point sûr, exactement, comme en V3.23.7 (aucune place exacte écrite).
            Assert.Null(result.Save.Resume.Position);
            Assert.Null(adventure.ResumedAtPlace);
            double sx = point.Position.X.Raw / 1e4, sz = point.Position.Z.Raw / 1e4;
            Assert.True(Math.Abs(x - sx) < 0.05 && Math.Abs(z - sz) < 0.05, $"arrivé en ({x} ; {z}), point sûr en ({sx} ; {sz})");
            Assert.False(walls.AnyOverlapsCircle(point.Position.X.Raw, point.Position.Z.Raw, r), $"{lieu} : le point sûr touche un obstacle");
        }
        Assert.Contains(result.Summary, l => l.StartsWith($"Lieu « {lieu} »", StringComparison.Ordinal));
        // Même personnage qu'au Bourg, à l'heure près et à Brisecanne près (seuls le lieu, l'heure du concours et le chenil changent).
        Assert.Equal(25, adventure.World.Level);
        Assert.Contains("companion.gaspard", adventure.World.Companions.Recruited.Select(c => c.Id));
    }

    [Theory]
    [InlineData("cascade", "zone.grotte_cascade")]
    [InlineData("mine", "zone.mine_galeries")]
    [InlineData("abbaye", "zone.crypte_abbaye")]
    [InlineData("galeries", "zone.galeries_seuil")]
    [InlineData("noyees", "zone.grottes_noyees_bassins")]
    public void Donjon_devant_son_entree_un_pas_puis_la_porte(string lieu, string dungeon)
    {
        AdventureSession a = Open(lieu);
        EssaiTarget t = EssaiSave.PlaceOf(lieu).Target!;
        Assert.Null(a.DoorInReach);   // 2,5 m : la porte se passe à 2 m
        Assert.True(WalkTo(a, t.X, t.Z, 1.5), $"{lieu} : la porte n'est pas atteinte");
        Assert.Equal(dungeon, a.DoorInReach!.To);
        Assert.True(a.UseDoor(), $"{lieu} : porte refusée");
        a.Advance(0.1);
        Assert.Equal(dungeon, a.World.Definition!.Id);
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
        // V3.23.11 : le fermier est aux champs, à 2,5 m, face au héros : à portée de parole (3 m) sans bouger ; le dernier pas du dressage fait arriver Brisecanne.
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
        Assert.Equal(DialogueRefusal.None, a.World.Talk("npc.machefer", out DialogueView? view));   // V3.23.11 : devant la cage, à 2,5 m, sans bouger
        Assert.Equal("v323_marche", view!.Node);
        a.CloseDialogue();
    }

    [Fact]
    public void Glace_la_glace_s_ouvre_a_la_date_reelle_d_hiver_et_les_appats_sont_en_sac()
    {
        // V3.23.11 : chargée un jour d'hiver (date réelle connue au chargement), la partie reprend sur la glace, à 2,5 m du trou : on y pêche.
        AdventureSession winter = Open("glace");
        FishingSpot hole = winter.World.FishingBook!.Spots.Single(s => s.Id == "trou_dans_la_glace");
        Assert.NotNull(winter.ResumedAtPlace);
        winter.Advance(0.1);
        GroundVector me = winter.World.Zone.Engine.View(winter.World.CombatantId).Position!.Value;
        Assert.Equal("trou_dans_la_glace", winter.World.FishingSpotNear(me)?.Id);
        // Hors de l'hiver (ou sans date au chargement), la glace n'est pas là : la place ne vaut pas, la partie reprend aux pontons.
        SafePoint pontons = Probe.Value.Zones[0].SafePoints.Single(s => s.Id == "pontons_du_lac");
        foreach (AdventureSession off in new[] { Open("glace", EssaiSave.ParisToUtc(new DateTime(2027, 6, 15, 12, 0, 0))), LoadPlain("glace") })
        {
            Assert.Null(off.ResumedAtPlace);
            (double px, double pz) = Where(off);
            Assert.True(Math.Abs(px - pontons.Position.X.Raw / 1e4) < 0.05 && Math.Abs(pz - pontons.Position.Z.Raw / 1e4) < 0.05, $"({px} ; {pz})");
            Assert.False(off.World.SpotOpen(hole));
        }
        AdventureSession a = LoadPlain("glace");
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
        // Le point sûr de reprise reste les pontons du grand lac (la bande de glace est à l'est, le trou à environ 206 m).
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
        Assert.True(w.NearContestJudge);   // V3.23.11 : à 2 m du juge, près de l'étang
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
    public void Pieges_leviers_a_portee_et_premier_levier_de_l_enigme_devant_soi()
    {
        // V3.23.11 : devant le levier du piège de l'égout et de celui des cristaux, à 2,5 m : à portée de désarmement (2 m + l'emprise), sans bouger.
        foreach ((string lieu, string trap) in new[] { ("egouts", "fil_des_contrebandiers"), ("piege", "cristaux_tranchants") })
        {
            AdventureSession a = Open(lieu);
            a.Advance(0.5);
            Assert.Equal(DungeonRefusal.None, a.World.CanDisarm(trap));
            // V3.23.11 : le levier est hors de l'attention du piège (là où il frappe) : la place devant le levier s'écrit et se reprend.
            Assert.Equal(DungeonRefusal.None, a.World.Disarm(trap));
            a.Advance(0.1);
            Assert.NotNull(a.World.Save().Resume!.Position);
        }
        // Le premier levier de l'énigme des ruines (« lune ») à 2,5 m ; les trois autres à moins de 20 m.
        (double ex, double ez) = Where(Open("enigme"));
        Assert.InRange(Math.Sqrt((20.5 - ex) * (20.5 - ex) + (-9 - ez) * (-9 - ez)), 2.45, 2.55);
        Assert.All(new[] { (22.5, -4.0), (22.5, 4.0), (20.5, 9.0) }, lever => Assert.True(Math.Sqrt((lever.Item1 - ex) * (lever.Item1 - ex) + (lever.Item2 - ez) * (lever.Item2 - ez)) < 20));
    }

    [Fact]
    public void Piege_desarme_puis_sauvegarde_dans_son_attention_point_sur_seul_car_rearme_au_chargement()
    {
        // Revue Codex de la PR #383 : les désarmements ne sont pas sauvegardés ; le chargement réarme le piège. Désarmé puis approché à 6 m de
        // sa place (attention : 8 m), le héros n'a pas de place écrite ; et une place dans cette attention est refusée à la reprise.
        AdventureSession a = Open("egouts");
        Assert.Equal(DungeonRefusal.None, a.World.Disarm("fil_des_contrebandiers"));
        // Une place libre à moins de 8 m du piège (-22 ; 12), à plus de 12,5 m des rats de départ (hors combat) : la première d'une liste fixe.
        ZoneDefinition collecteur = Probe.Value.Zones.Single(zd => zd.Id == "zone.egouts_collecteur");
        (double X, double Z)[] rats = { (-13, 8), (-12, 9.5), (-14, 9.5) };
        (double tx, double tz) = new[] { (-26.0, 6.0), (-25.0, 6.0), (-27.0, 7.0), (-25.0, 5.5), (-24.0, 5.0), (-26.0, 8.0), (-27.0, 9.0) }
            .First(c => Math.Sqrt(Math.Pow(c.Item1 + 22, 2) + Math.Pow(c.Item2 - 12, 2)) < 7.8
                && rats.All(r => Math.Sqrt(Math.Pow(c.Item1 - r.X, 2) + Math.Pow(c.Item2 - r.Z, 2)) > 12.5)
                && WorldSession.ResumePlaceFree(Result("egouts").Save, collecteur, Progression.Value,
                    new GroundVector(Fixed.Parse(c.Item1.ToString(System.Globalization.CultureInfo.InvariantCulture)), Fixed.Parse(c.Item2.ToString(System.Globalization.CultureInfo.InvariantCulture))), AdventureSession.ZoneId));
        Assert.True(WalkTo(a, tx, tz, 0.3), $"couloir vers le piège ({tx} ; {tz})");
        (double x, double z) = Where(a);
        GroundVector here = a.World.Zone.Engine.View(a.World.CombatantId).Position!.Value;
        Assert.True(WorldSession.NearTrap(a.World.DungeonBook, "zone.egouts_collecteur", here), $"({x} ; {z})");
        Assert.False(a.World.InCombat);
        Assert.Null(a.World.ResumePlace);
        Assert.Null(a.World.Save().Resume!.Position);
        // À la lecture : la même place, libre au sens des murs et des créatures, est refusée parce qu'un piège y sera armé.
        EssaiSaveResult egouts = Result("egouts");
        ZoneDefinition zone = Probe.Value.Zones.Single(zd => zd.Id == "zone.egouts_collecteur");
        WorldSave there = egouts.Save.WithResume(egouts.Save.Resume!.WithPosition(new SavedResumePosition(here, CombatantPlacement.DefaultFacing)));
        Assert.True(WorldSession.ResumePlaceFree(there, zone, Progression.Value, here, AdventureSession.ZoneId));
        Assert.False(WorldSession.ResumePlaceFree(there, zone, Progression.Value, here, AdventureSession.ZoneId, null, a.World.DungeonBook));
        string folder = Path.Combine(Path.GetTempPath(), "eds_v3237_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "piege.json");
        File.WriteAllText(path, SaveJsonReader.Write(there), new UTF8Encoding(false));
        AdventureSession again = AdventureSession.Load(Data, Scenarios, path);
        Assert.Null(again.ResumedAtPlace);
        again.Advance(0.1);
        SafePoint start = zone.SafePoints.Single(sp => sp.Id == "sous_la_bouche_du_marche");
        Assert.Equal(start.Position, again.World.Zone.Engine.View(again.World.CombatantId).Position);
    }

    [Fact]
    public void Manche_de_l_arene_en_cours_point_sur_seul()
    {
        AdventureSession a = Open("arene");
        WorldSession w = a.World;
        Assert.NotNull(w.ResumePlace);   // aux gradins, hors manche : la place s'écrit
        GroundVector master = w.NpcPosition(w.Narrative!.Book.Npc(w.ArenaBook!.Master));
        Assert.True(WalkTo(a, master.X.Raw / 1e4, master.Z.Raw / 1e4, 2.2), "jusqu'au maître de l'arène");
        Assert.Equal(ArenaRefusal.None, w.StartArena("premier_sang"));
        Assert.NotNull(w.ArenaNow);
        Assert.False(w.InCombat);   // pendant la pause avant la première vague : seule la manche en cours compte
        Assert.Null(w.ResumePlace);
        Assert.Null(w.Save().Resume!.Position);
    }

    [Fact]
    public void Ponton_et_forge_et_runes_a_portee_sans_bouger()
    {
        AdventureSession ponton = Open("ponton");
        GroundVector me = ponton.World.Zone.Engine.View(ponton.World.CombatantId).Position!.Value;
        Assert.Equal("ponton_ouest", ponton.World.FishingSpotNear(me)?.Id);
        Assert.Equal(ForgeRefusal.None, Open("forge").World.CanForgeHere());
        Assert.Equal(ForgeRefusal.None, Open("runes").World.CanEngraveHere());
        Assert.Equal(DialogueRefusal.None, Open("runes").World.Talk("npc.ysarn", out _));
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
        Assert.Contains("\"position\": { \"at\": [", File.ReadAllText(path), StringComparison.Ordinal);   // V3.23.11 : la place exacte est écrite
        Assert.Equal(1, EssaiSave.Run(new[] { Path.Combine(folder, "x.json"), "--lieu", "eclipse", "--data", Data, "--scenarios", Scenarios }, TextWriter.Null, TextWriter.Null));   // V3.24.7 : « lune » existe désormais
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
