using System.Text.Json.Nodes;
using EdS.Data.Json;
using EdS.Data.Zones;
using EdS.Domain.Space;
using EdS.Runtime;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.15.2 (essai complet du 10 décembre 2026, défauts 7 et 9) : kit du lac des Aubes et des marais, et feu de camp de Gaspard. Pontons,
/// barques, séchoirs et roseaux posés d'après la rive (<see cref="LakeLooks.Layout"/>), sans hasard, hors des obstacles et des chemins, au
/// bord de l'eau ; cabanes sur pilotis, roselières et ruine de l'île habillées de leurs modèles ; feu de camp branché à la place du
/// cylindre « braises ». Affichage seulement : données de zone et moteur inchangés. Sans Unity.
/// </summary>
[Trait("Category", "World")]
public sealed class V3152LacTests
{
    private static readonly Lazy<ZoneDefinition> Vallons = new(() => ZoneJsonReader.ReadFile(ZoneJsonReader.PathIn(DataDirectory, "zone.vallons"),
        Path.Combine(AppContext.BaseDirectory, "scenarios"), ShippedData, ItemJsonReader.ReadFile(ItemJsonReader.PathIn(DataDirectory), ShippedData).Catalog!).Zone!);

    private static IReadOnlyList<SpaceObstacle> Obstacles => Vallons.Value.Setup.Space!.Obstacles;

    private static JsonNode ZoneJson => JsonNode.Parse(File.ReadAllText(Path.Combine(DataDirectory, "world", "zones", "vallons.json")))!["data"]!;

    /// <summary>Routes de la zone comme la carte les donne au décor.</summary>
    private static readonly Lazy<List<StyleRoad>> Roads = new(() => ZoneJson["roads"]!.AsArray()
        .Select(r => new StyleRoad(r!["id"]!.GetValue<string>(), r["points"]!.AsArray().Select(p => (p![0]!.GetValue<double>(), p[1]!.GetValue<double>())).ToList(),
            r["width"]!.GetValue<double>(), false)).ToList());

    private static readonly Lazy<List<LakePlacement>> Placed = new(() => LakeLooks.Layout(Obstacles, Roads.Value));

    private static string Root => Lot93UnityPackageTests.Root;

    private static string Unity(params string[] path) => File.ReadAllText(Path.Combine(new[] { Root, "unity" }.Concat(path).ToArray()));

    private static (double X, double Z)[] Points(SpaceObstacle o) => o.Points.Select(p => (p.X.Raw / 1e4, p.Z.Raw / 1e4)).ToArray();

    private static (double X0, double Z0, double X1, double Z1) Box(SpaceObstacle o) =>
        (o.Points.Min(p => p.X.Raw) / 1e4, o.Points.Min(p => p.Z.Raw) / 1e4, o.Points.Max(p => p.X.Raw) / 1e4, o.Points.Max(p => p.Z.Raw) / 1e4);

    private static bool Inside((double X, double Z)[] polygon, double x, double z)
    {
        bool inside = false;
        for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
            if ((polygon[i].Z > z) != (polygon[j].Z > z) && x < (polygon[j].X - polygon[i].X) * (z - polygon[i].Z) / (polygon[j].Z - polygon[i].Z) + polygon[i].X) inside = !inside;
        return inside;
    }

    private static double ToSegment(double x, double z, (double X, double Z) a, (double X, double Z) b)
    {
        double vx = b.X - a.X, vz = b.Z - a.Z, l2 = vx * vx + vz * vz;
        double t = l2 < 1e-12 ? 0 : Math.Clamp(((x - a.X) * vx + (z - a.Z) * vz) / l2, 0, 1);
        return Math.Sqrt(Math.Pow(x - a.X - vx * t, 2) + Math.Pow(z - a.Z - vz * t, 2));
    }

    private static double ToEdge((double X, double Z)[] polygon, double x, double z) =>
        Enumerable.Range(0, polygon.Length).Min(i => ToSegment(x, z, polygon[i], polygon[(i + 1) % polygon.Length]));

    private static IEnumerable<SpaceObstacle> Waters => Obstacles.Where(o => o.Id.StartsWith("riviere", StringComparison.Ordinal));

    private static bool InWater(double x, double z) => Waters.Any(o => Inside(Points(o), x, z));

    /// <summary>Distance à la rive : au bord le plus proche d'une eau, pour un point à terre ou dans l'eau.</summary>
    private static double ToShore(double x, double z) => Waters.Min(o => ToEdge(Points(o), x, z));

    // --- Kit ---------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Le_kit_a_neuf_modeles_tous_livres_avec_leurs_textures()
    {
        Assert.Equal(9, LakeLooks.Models.Count);
        Assert.Equal(LakeLooks.Models.Count, LakeLooks.Models.Distinct().Count());
        Assert.All(LakeLooks.Models, m => Assert.EndsWith("_lac", m));
        string folder = Path.Combine(new[] { Root, "unity" }.Concat(LakeLooks.AssetFolder.Split('/')).ToArray());
        foreach (string model in LakeLooks.Models)
        {
            Assert.True(new FileInfo(Path.Combine(folder, model + ".fbx")).Length > 50_000, model);
            Assert.True(new FileInfo(Path.Combine(folder, model + "_couleur.jpg")).Length > 20_000, model);
            Assert.True(new FileInfo(Path.Combine(folder, model + "_normale.png")).Length > 20_000, model);
            var size = LakeLooks.SizeOf(model);
            Assert.True(size.Long >= size.Short && size.Short > 0 && size.Height > 0, model);
        }
        // Rien d'autre dans le dossier que les trois fichiers de chaque modèle (à plat, comme les kits de novembre).
        Assert.Equal(LakeLooks.Models.Count * 3, Directory.GetFiles(folder).Count(f => !f.EndsWith(".meta", StringComparison.Ordinal)));
        Assert.Empty(Directory.GetDirectories(folder));
        Assert.All(Enum.GetValues<LakeProp>(), p => Assert.Contains(LakeLooks.ModelFor(p), LakeLooks.Models));
        Assert.All(Enum.GetValues<LakePiece>().Where(p => p != LakePiece.None), p => Assert.Contains(LakeLooks.ModelFor(p)!, LakeLooks.Models));
        Assert.Null(LakeLooks.ModelFor(LakePiece.None));
        Assert.Equal((0, 0, 0), LakeLooks.SizeOf("inconnu"));
    }

    [Fact]
    public void Les_tailles_du_code_sont_celles_mesurees_a_la_finition_et_les_fiches_decrivent_chaque_modele()
    {
        JsonObject measures = JsonNode.Parse(File.ReadAllText(Path.Combine(Root, "scripts", "atelier", "lac", "mesures.json")))!.AsObject();
        JsonArray sheets = JsonNode.Parse(File.ReadAllText(Path.Combine(Root, "scripts", "atelier", "lac", "modeles.json")))!["modeles"]!.AsArray();
        Assert.Equal(LakeLooks.Models, sheets.Select(s => s!["nom"]!.GetValue<string>()).ToArray());
        string style = JsonNode.Parse(File.ReadAllText(Path.Combine(Root, "scripts", "atelier", "lac", "modeles.json")))!["style"]!.GetValue<string>();
        Assert.All(sheets, s => Assert.InRange(s!["description"]!.GetValue<string>().Length + 1 + style.Length, 200, 1024));   // limite de Tripo
        foreach (string model in LakeLooks.Models)
        {
            JsonNode m = measures[model]!;
            double[] size = m["taille"]!.AsArray().Select(v => v!.GetValue<double>()).ToArray();
            var known = LakeLooks.SizeOf(model);
            Assert.Equal(Math.Max(size[0], size[1]), known.Long, 1);
            Assert.Equal(Math.Min(size[0], size[1]), known.Short, 1);
            Assert.Equal(size[2], known.Height, 1);
            Assert.InRange(m["triangles"]!.GetValue<int>(), 3_000, 12_500);   // allégé à 50 % : léger pour le téléphone
            Assert.True(m["couleur"]!.GetValue<bool>() && m["normale"]!.GetValue<bool>(), model);
        }
        // Le tablier : le plus grand plat de chaque pièce de ponton, mesuré à la finition.
        Assert.Equal(LakeLooks.JettyDeck, measures[LakeLooks.JettyModel]!["plat"]!.GetValue<double>(), 2);
        Assert.Equal(LakeLooks.JettyEndDeck, measures[LakeLooks.JettyEndModel]!["plat"]!.GetValue<double>(), 2);
        Assert.Equal(LakeLooks.ModuleLength, LakeLooks.SizeOf(LakeLooks.JettyModel).Long);
        Assert.Equal(LakeLooks.EndLength, LakeLooks.SizeOf(LakeLooks.JettyEndModel).Long);
        Assert.Equal(LakeLooks.ReedTuft, LakeLooks.SizeOf(LakeLooks.ReedsModel).Long);
        // Les scripts de l'atelier ne portent aucun secret : la clé est lue dans un fichier nommé par l'environnement.
        string order = File.ReadAllText(Path.Combine(Root, "scripts", "atelier", "lac", "tripo_lac.py"));
        Assert.Contains("TRIPO_KEY_FILE", order);
        Assert.DoesNotContain("tsk_", order);
    }

    [Theory]
    [InlineData("Assets/EdS/Modeles/Resources/Lac/ponton_lac.fbx", "ponton_lac")]
    [InlineData("Assets\\EdS\\Modeles\\Resources\\Lac\\barque_lac.FBX", "barque_lac")]
    [InlineData("Assets/EdS/Modeles/Resources/Lac/ponton_lac_couleur.jpg", null)]
    [InlineData("Assets/EdS/Modeles/Resources/Lac/sous/ponton_lac.fbx", null)]
    [InlineData("Assets/EdS/Modeles/Resources/Noyees/ponton_lac.fbx", null)]
    [InlineData("Assets/EdS/Modeles/Resources/Lac/inconnu.fbx", null)]
    [InlineData("", null)]
    public void Un_fichier_du_dossier_donne_son_modele(string path, string? name) => Assert.Equal(name, LakeLooks.NameOf(path));

    // --- Obstacles du marais ---------------------------------------------------------------------------------------------------------

    [Fact]
    public void Les_obstacles_du_marais_ont_leur_piece_et_restent_habilles_sans_le_kit()
    {
        var pieces = Obstacles.Select(o => (o, Piece: LakeLooks.PieceFor(o.Id))).Where(p => p.Piece != LakePiece.None).ToList();
        Assert.Equal(3, pieces.Count(p => p.Piece == LakePiece.Cabin));
        Assert.Equal(5, pieces.Count(p => p.Piece == LakePiece.Reeds));
        Assert.Single(pieces, p => p.Piece == LakePiece.Ruin);
        foreach (var (o, piece) in pieces)
        {
            Assert.Contains("_marais", o.Id);
            Assert.Equal(piece == LakePiece.Reeds, o.Low);   // bas dans les données, bas à l'image
            Assert.Equal(!o.Low, LakeLooks.Occludes(piece));
            // Le repli sans modèle : l'habit d'avant (maison, muret de la « haie », rochers de l'éboulement).
            bool before = TownRules.BuildingFor(o.Id) == StyleBuilding.House || StyleRules.FenceFor(o.Id) == StyleFence.Hedge || StyleRules.RockFace(o.Id);
            Assert.True(before, o.Id);
        }
        // Rien d'autre n'est pris : ni les maisons du village, ni les haies, ni les éboulements d'ailleurs, ni l'eau, ni le saule de l'île.
        foreach (string id in new[] { "maison1", "maison_pilotis", "haie_ouest", "haie_roseliere", "eboulement", "eboulement_ruine_ile", "riviere_grand_lac", "arbre_saule_ile_marais", "", "maison_pilotis_marais1" })
            Assert.Equal(LakePiece.None, LakeLooks.PieceFor(id));
        Assert.Equal(LakePiece.Cabin, LakeLooks.PieceFor("maison_pilotis_marais"));
        // Aucun kit des dessous ne les dessine.
        Assert.All(pieces, p => Assert.True(DrownedLooks.PieceFor(p.o.Id) == DrownedPiece.None && SewerLooks.PieceFor(p.o.Id) == SewerPiece.None && CryptLooks.PieceFor(p.o.Id) == CryptPiece.None));
    }

    [Fact]
    public void Chaque_cabane_tourne_son_porche_vers_le_lac_et_tient_dans_son_emprise()
    {
        foreach (SpaceObstacle o in Obstacles.Where(o => LakeLooks.PieceFor(o.Id) == LakePiece.Cabin))
        {
            var b = Box(o);
            double yaw = LakeLooks.CabinYaw(b.X0, b.Z0, b.X1, b.Z1, Obstacles);
            Assert.Equal(180, yaw);   // le lac des Aubes est au sud des trois cabanes
            // Devant le porche (5 à 30 m), on finit par trouver l'eau ; derrière, non.
            double cx = (b.X0 + b.X1) / 2, cz = (b.Z0 + b.Z1) / 2;
            Assert.Contains(Enumerable.Range(5, 26), d => InWater(cx, cz - d));
            Assert.DoesNotContain(Enumerable.Range(5, 26), d => InWater(cx, cz + d));
            // Porche au sud : la longueur du modèle (6 m) va sur la profondeur de l'emprise (5 m), sa largeur (4,71 m) sur les 6 m.
            var size = LakeLooks.SizeOf(LakeLooks.CabinModel);
            var fit = LakeLooks.Fit(size.Long, size.Short, b.Z1 - b.Z0, b.X1 - b.X0);
            Assert.InRange(size.Long * fit.Along, 4.9, b.Z1 - b.Z0 + 1e-9);
            Assert.InRange(size.Short * fit.Across, 4.5, b.X1 - b.X0 + 1e-9);
            Assert.InRange(Math.Max(fit.Along, fit.Across) / Math.Min(fit.Along, fit.Across), 1, LakeLooks.MaxStretch + 1e-9);
            Assert.InRange(size.Height * fit.Up, 5, 6.5);
        }
        // Sans eau : le sud. Une eau à l'est, au nord, à l'ouest : le porche la regarde.
        Assert.Equal(180, LakeLooks.CabinYaw(0, 0, 6, 5, Array.Empty<SpaceObstacle>()));
        Assert.Equal(90, LakeLooks.CabinYaw(0, 0, 6, 5, new[] { Water("riviere_est", 20, -10, 40, 10) }));
        Assert.Equal(0, LakeLooks.CabinYaw(0, 0, 6, 5, new[] { Water("riviere_nord", -10, 20, 10, 40) }));
        Assert.Equal(270, LakeLooks.CabinYaw(0, 0, 6, 5, new[] { Water("riviere_ouest", -40, -10, -20, 10) }));
    }

    private static SpaceObstacle Water(string id, double x0, double z0, double x1, double z1) => new SpaceObstacle(id,
        new[] { V(x0, z0), V(x1, z0), V(x1, z1), V(x0, z1) }, true);

    private static GroundVector V(double x, double z) => new GroundVector(EdS.Domain.Numerics.Fixed.FromRaw((long)Math.Round(x * 10000)), EdS.Domain.Numerics.Fixed.FromRaw((long)Math.Round(z * 10000)));

    [Fact]
    public void L_ajustement_ne_deborde_jamais_et_n_etire_pas_plus_que_permis()
    {
        var ruin = LakeLooks.SizeOf(LakeLooks.RuinModel);
        SpaceObstacle o = Obstacles.Single(x => LakeLooks.PieceFor(x.Id) == LakePiece.Ruin);
        var b = Box(o);
        var fit = LakeLooks.Fit(ruin.Long, ruin.Short, b.X1 - b.X0, b.Z1 - b.Z0);
        Assert.Equal(6.0, ruin.Long * fit.Along, 6);
        Assert.Equal(5.0, ruin.Short * fit.Across, 6);
        Assert.InRange(ruin.Height * fit.Up, 3, 4);
        for (double w = 1; w <= 12; w += 0.7)
            for (double d = 1; d <= 12; d += 0.9)
            {
                var f = LakeLooks.Fit(6, 4.71, w, d);
                Assert.True(6 * f.Along <= w + 1e-9 && 4.71 * f.Across <= d + 1e-9);
                Assert.InRange(Math.Max(f.Along, f.Across) / Math.Min(f.Along, f.Across), 1, LakeLooks.MaxStretch + 1e-9);
                Assert.InRange(f.Up, Math.Min(f.Along, f.Across), Math.Max(f.Along, f.Across));
            }
        Assert.Equal((1, 1, 1), LakeLooks.Fit(0, 1, 1, 1));
        Assert.Equal((1, 1, 1), LakeLooks.Fit(1, 1, double.NaN, 1));
    }

    [Fact]
    public void Chaque_roseliere_a_ses_touffes_le_long_de_son_obstacle_sans_hasard()
    {
        foreach (SpaceObstacle o in Obstacles.Where(o => LakeLooks.PieceFor(o.Id) == LakePiece.Reeds))
        {
            var b = Box(o);
            List<LakePlacement> tufts = LakeLooks.ReedTufts(o.Id, b.X0, b.Z0, b.X1, b.Z1);
            Assert.Equal(4, tufts.Count);   // 14 m : quatre touffes de 3,5 m
            Assert.Equal(tufts.Select(t => (t.Id, t.X, t.Z, t.Yaw, t.Scale)), LakeLooks.ReedTufts(o.Id, b.X0, b.Z0, b.X1, b.Z1).Select(t => (t.Id, t.X, t.Z, t.Yaw, t.Scale)));
            Assert.Equal(tufts.Count, tufts.Select(t => t.Id).Distinct().Count());
            Assert.All(tufts, t =>
            {
                Assert.InRange(t.X, b.X0, b.X1);
                Assert.InRange(t.Z, b.Z0, b.Z1);
                Assert.InRange(t.Scale, 0.9, 1.15);
                Assert.InRange(t.Yaw, 0, 360);
                Assert.True(Math.Min(Math.Min(t.Yaw, 360 - t.Yaw), Math.Abs(t.Yaw - 180)) <= 12.0001, "le long de l'obstacle, à 12° près");
                Assert.Equal(LakeProp.Reeds, t.Prop);
            });
            for (int i = 1; i < tufts.Count; i++) Assert.Equal(3.5, tufts[i].X - tufts[i - 1].X, 6);
        }
        // Les touffes de deux roselières ne sont pas les mêmes.
        var one = LakeLooks.ReedTufts("haie_roseliere_marais_1", 0, 0, 14, 2).Select(t => (t.Yaw, t.Scale)).ToList();
        var two = LakeLooks.ReedTufts("haie_roseliere_marais_2", 0, 0, 14, 2).Select(t => (t.Yaw, t.Scale)).ToList();
        Assert.NotEqual(one, two);
        // Une roselière en long de z, une toute petite, une vide.
        Assert.All(LakeLooks.ReedTufts("r", 0, 0, 2, 7), t => Assert.True(Math.Min(Math.Abs(t.Yaw - 90), Math.Abs(t.Yaw - 270)) <= 12.0001));
        Assert.Single(LakeLooks.ReedTufts("r", 0, 0, 1, 1));
        Assert.Empty(LakeLooks.ReedTufts("r", 0, 0, 0, 3));
    }

    // --- Pontons ---------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Les_points_d_attache_des_pontons_sont_ceux_des_donnees()
    {
        Assert.Equal(5, LakeLooks.Jetties.Count);
        Assert.Equal(LakeLooks.Jetties.Count, LakeLooks.Jetties.Select(j => j.Id).Distinct().Count());
        // Le bout du chemin des pontons.
        StyleRoad path = Roads.Value.Single(r => r.Id == "chemin_des_pontons");
        LakeJetty main = LakeLooks.Jetties[0];
        Assert.Equal((path.Points[^1].X, path.Points[^1].Z), (main.AnchorX, main.AnchorZ));
        // Le point sûr « Pontons du lac » est à 25 m au plus du pied du grand ponton (où qu'une retouche des points sûrs le déplace près de la rive).
        JsonNode safe = ZoneJson["safePoints"]!.AsArray().Single(s => s!["id"]!.GetValue<string>() == "pontons_du_lac")!;
        LakePlacement first = Placed.Value.First(p => p.Jetty == main.Id);
        Assert.InRange(Math.Sqrt(Math.Pow(first.X - safe["position"]![0]!.GetValue<double>(), 2) + Math.Pow(first.Z - safe["position"]![1]!.GetValue<double>(), 2)), 0, 25);
        // Les trois cabanes : le centre de leur obstacle.
        for (int i = 1; i <= 3; i++)
        {
            var b = Box(Obstacles.Single(o => o.Id == "maison_pilotis_marais_" + i));
            LakeJetty jetty = LakeLooks.Jetties.Single(j => j.Id == "ponton_cabane_" + i);
            Assert.Equal(((b.X0 + b.X1) / 2, (b.Z0 + b.Z1) / 2), (jetty.AnchorX, jetty.AnchorZ));
        }
        // Le poste de pêche « ponton de l'ouest » du petit lac du village.
        JsonNode spot = JsonNode.Parse(File.ReadAllText(FishingJsonReader.PathIn(DataDirectory)))!["data"]!["spots"]!.AsArray().Single(s => s!["id"]!.GetValue<string>() == "ponton_ouest")!;
        LakeJetty fishing = LakeLooks.Jetties.Single(j => j.Id == "ponton_de_peche");
        Assert.Equal((spot["position"]![0]!.GetValue<double>(), spot["position"]![1]!.GetValue<double>()), (fishing.AnchorX, fishing.AnchorZ));
        Assert.Equal(LakeLooks.PetitLac, fishing.Water);
        Assert.Contains(Obstacles, o => o.Id == LakeLooks.PetitLac);
        Assert.Equal(5, Obstacles.Count(o => o.Id.StartsWith(LakeLooks.GrandLac, StringComparison.Ordinal)) + Obstacles.Count(o => WinterLook.IceWater(o.Id)));
    }

    [Fact]
    public void Les_pontons_sont_poses_en_entier_sans_hasard()
    {
        List<LakePlacement> placed = Placed.Value;
        Assert.Equal(placed.Select(p => (p.Id, p.Prop, p.X, p.Z, p.Yaw, p.Scale)), LakeLooks.Layout(Obstacles, Roads.Value).Select(p => (p.Id, p.Prop, p.X, p.Z, p.Yaw, p.Scale)));
        Assert.Equal(placed.Count, placed.Select(p => p.Id).Distinct().Count());
        foreach (LakeJetty jetty in LakeLooks.Jetties)
        {
            var mine = placed.Where(p => p.Jetty == jetty.Id).ToList();
            Assert.Equal(jetty.Modules + jetty.Branch, mine.Count(p => p.Prop == LakeProp.Jetty));   // aucun ponton raccourci dans les vraies données
            Assert.Equal(jetty.End ? 1 : 0, mine.Count(p => p.Prop == LakeProp.JettyEnd));
            Assert.Equal(jetty.Boats, mine.Count(p => p.Prop == LakeProp.Boat));
            Assert.Equal(jetty.Ashore ? 1 : 0, mine.Count(p => p.Prop == LakeProp.BoatAshore));
            Assert.Equal(jetty.Rack ? 1 : 0, mine.Count(p => p.Prop == LakeProp.NetRack));
            Assert.Equal(jetty.Reeds, mine.Count(p => p.Prop == LakeProp.Reeds));
            Assert.All(mine, p => Assert.StartsWith(jetty.Id + "/", p.Id));
        }
        // 14 tronçons droits et 2 de branche, 2 plates-formes, 6 barques à flot, 3 au sec, 2 séchoirs, 12 touffes de roseaux.
        Assert.Equal((16, 2, 6, 3, 2, 12), (placed.Count(p => p.Prop == LakeProp.Jetty), placed.Count(p => p.Prop == LakeProp.JettyEnd), placed.Count(p => p.Prop == LakeProp.Boat),
            placed.Count(p => p.Prop == LakeProp.BoatAshore), placed.Count(p => p.Prop == LakeProp.NetRack), placed.Count(p => p.Prop == LakeProp.Reeds)));
        Assert.All(placed, p => Assert.InRange(p.Yaw, 0, 360));
        Assert.All(placed.Where(p => p.Prop != LakeProp.Reeds), p => Assert.Equal(1, p.Scale));
        Assert.All(placed.Where(p => p.Prop == LakeProp.Reeds), p => Assert.InRange(p.Scale, 0.8, 1.1));
    }

    [Fact]
    public void Chaque_ponton_part_de_la_rive_et_s_avance_droit_sur_l_eau()
    {
        foreach (LakeJetty jetty in LakeLooks.Jetties)
        {
            var straight = Placed.Value.Where(p => p.Jetty == jetty.Id && p.Prop == LakeProp.Jetty && p.Id.Contains("/troncon")).ToList();
            LakePlacement first = straight[0];
            // Le premier tronçon enjambe la rive : son centre à 1,4 m dans l'eau, son bout de terre 0,6 m en retrait.
            Assert.True(InWater(first.X, first.Z), jetty.Id);
            Assert.Equal(LakeLooks.ModuleLength / 2 - LakeLooks.Inland, ToShore(first.X, first.Z), 6);
            // Le pied du ponton est près de son lieu (le bout du chemin à 17 m, les cabanes à 20 m au plus, le poste de pêche à 5 m).
            Assert.InRange(Math.Sqrt(Math.Pow(first.X - jetty.AnchorX, 2) + Math.Pow(first.Z - jetty.AnchorZ, 2)), 0, 20);
            // Tronçons bout à bout, alignés, de plus en plus loin de la rive ; le lacet met leur longueur dans ce sens.
            for (int i = 1; i < straight.Count; i++)
            {
                double dx = straight[i].X - straight[i - 1].X, dz = straight[i].Z - straight[i - 1].Z;
                Assert.Equal(LakeLooks.ModuleLength, Math.Sqrt(dx * dx + dz * dz), 6);
                Assert.Equal(LakeLooks.YawAlong(dx, dz), straight[i].Yaw, 6);
                Assert.Equal(straight[0].Yaw, straight[i].Yaw, 9);
                Assert.True(ToShore(straight[i].X, straight[i].Z) > ToShore(straight[i - 1].X, straight[i - 1].Z));
            }
            double rad = first.Yaw * Math.PI / 180, ux = Math.Cos(rad), uz = -Math.Sin(rad);   // l'axe X du modèle tourné du lacet (Unity)
            // Tout le tablier au-delà de la rive est sur l'eau libre (jamais sur la bande de glace praticable : le chemin d'hiver reste dégagé).
            foreach (LakePlacement p in Placed.Value.Where(p => p.Jetty == jetty.Id && (p.Prop == LakeProp.Jetty || p.Prop == LakeProp.JettyEnd)))
            {
                double half = (p.Prop == LakeProp.Jetty ? LakeLooks.ModuleLength : LakeLooks.EndLength) / 2;
                double r = p.Yaw * Math.PI / 180, ax = Math.Cos(r), az = -Math.Sin(r);
                foreach (double t in new[] { -half + (p.Id == first.Id ? LakeLooks.Inland + 0.05 : 0), 0, half })
                {
                    Assert.True(InWater(p.X + ax * t, p.Z + az * t), p.Id);
                    Assert.DoesNotContain(Waters.Where(w => WinterLook.IceWater(w.Id)), w => Inside(Points(w), p.X + ax * t, p.Z + az * t) || ToEdge(Points(w), p.X + ax * t, p.Z + az * t) < 20);
                }
            }
            // Le bout de terre du premier tronçon est sur la rive, à 0,6 m de l'eau.
            Assert.False(InWater(first.X - ux * (LakeLooks.ModuleLength / 2 - 0.01), first.Z - uz * (LakeLooks.ModuleLength / 2 - 0.01)), jetty.Id);
            // La plate-forme suit le dernier tronçon, la branche part d'elle, d'équerre.
            if (jetty.End)
            {
                LakePlacement end = Placed.Value.Single(p => p.Jetty == jetty.Id && p.Prop == LakeProp.JettyEnd);
                LakePlacement last = straight[^1];
                Assert.Equal((LakeLooks.ModuleLength + LakeLooks.EndLength) / 2, Math.Sqrt(Math.Pow(end.X - last.X, 2) + Math.Pow(end.Z - last.Z, 2)), 6);
                var branch = Placed.Value.Where(p => p.Jetty == jetty.Id && p.Id.Contains("/branche")).ToList();
                for (int j = 0; j < branch.Count; j++)
                {
                    double bx = branch[j].X - end.X, bz = branch[j].Z - end.Z;
                    Assert.Equal((LakeLooks.EndLength + LakeLooks.ModuleLength) / 2 + j * LakeLooks.ModuleLength, Math.Sqrt(bx * bx + bz * bz), 6);
                    Assert.Equal(0, bx * ux + bz * uz, 6);   // d'équerre
                    Assert.Equal(90, Math.Abs(branch[j].Yaw - first.Yaw) % 180, 6);
                }
            }
        }
        // Le grand ponton : 23,2 m de la rive au bout de sa plate-forme, vers le sud-sud-est (perpendiculaire à la rive nord-ouest du lac).
        LakePlacement big = Placed.Value.Single(p => p.Id == "ponton_du_chemin/bout");
        Assert.InRange(big.Z, -900, -890);
        Assert.InRange(big.X, 0, 12);
    }

    [Fact]
    public void Les_barques_flottent_le_long_des_pontons_et_les_roseaux_ont_les_pieds_dans_l_eau()
    {
        var decks = Placed.Value.Where(p => p.Prop == LakeProp.Jetty || p.Prop == LakeProp.JettyEnd).ToList();
        var boats = Placed.Value.Where(p => p.Prop == LakeProp.Boat).ToList();
        foreach (LakePlacement boat in boats)
        {
            Assert.True(InWater(boat.X, boat.Z), boat.Id);
            Assert.True(ToShore(boat.X, boat.Z) >= 1.6, boat.Id);   // jamais échouée sur la berge
            // Amarrée : à 2,3 m de l'axe d'un tronçon de son ponton, parallèle à lui à 7° près (dans un sens ou dans l'autre).
            LakePlacement deck = decks.Where(d => d.Jetty == boat.Jetty && d.Prop == LakeProp.Jetty).OrderBy(d => Math.Pow(d.X - boat.X, 2) + Math.Pow(d.Z - boat.Z, 2)).First();
            Assert.Equal(LakeLooks.BoatAside, Math.Sqrt(Math.Pow(deck.X - boat.X, 2) + Math.Pow(deck.Z - boat.Z, 2)), 6);
            double turn = Math.Abs(boat.Yaw - deck.Yaw) % 180;
            Assert.True(Math.Min(turn, 180 - turn) <= 7.0001, boat.Id);
            // Elle ne touche aucun tablier (demi-largeur du tablier 0,97 m, de la barque 1,07 m rames comprises) ni une autre barque.
            Assert.All(decks, d => Assert.True(Math.Sqrt(Math.Pow(d.X - boat.X, 2) + Math.Pow(d.Z - boat.Z, 2)) >= 2.2, boat.Id + " / " + d.Id));
            Assert.All(boats.Where(o => o.Id != boat.Id), o => Assert.True(Math.Sqrt(Math.Pow(o.X - boat.X, 2) + Math.Pow(o.Z - boat.Z, 2)) >= 4, boat.Id));
        }
        foreach (LakePlacement reeds in Placed.Value.Where(p => p.Prop == LakeProp.Reeds))
        {
            Assert.True(InWater(reeds.X, reeds.Z), reeds.Id);
            Assert.InRange(ToShore(reeds.X, reeds.Z), 0.8, 2.3);   // tout près du bord
            Assert.All(decks.Concat(boats), d => Assert.True(Math.Sqrt(Math.Pow(d.X - reeds.X, 2) + Math.Pow(d.Z - reeds.Z, 2)) >= 2.4, reeds.Id + " / " + d.Id));
        }
        // Hauteurs : tablier 15 cm au-dessus de la rive, 45 cm au-dessus de l'eau ; pieux plantés dans le lit (1 m sous le sol).
        double water = StyleRules.WaterLevel;
        Assert.Equal(LakeLooks.DeckTop, LakeLooks.BaseHeight(LakeProp.Jetty, water, 0) + LakeLooks.JettyDeck, 9);
        Assert.Equal(LakeLooks.DeckTop, LakeLooks.BaseHeight(LakeProp.JettyEnd, water, 0) + LakeLooks.JettyEndDeck, 9);
        Assert.True(LakeLooks.BaseHeight(LakeProp.Jetty, water, 0) < -StyleRules.RiverBed && LakeLooks.BaseHeight(LakeProp.JettyEnd, water, 0) < -StyleRules.RiverBed);
        Assert.InRange(LakeLooks.DeckTop - water, 0.3, 0.6);
        // La barque flotte : son pied sous l'eau, son plat-bord au-dessus ; elle passe sous le niveau du tablier.
        Assert.Equal(water - LakeLooks.BoatDraft, LakeLooks.BaseHeight(LakeProp.Boat, water, 0), 9);
        Assert.InRange(LakeLooks.BaseHeight(LakeProp.Boat, water, 0) + LakeLooks.SizeOf(LakeLooks.BoatModel).Height, water + 0.4, LakeLooks.DeckTop + 0.4);
        Assert.True(LakeLooks.BaseHeight(LakeProp.Reeds, water, 0) < water);
        Assert.Equal(0.4, LakeLooks.BaseHeight(LakeProp.BoatAshore, water, 0.4));
        Assert.Equal(0.4, LakeLooks.BaseHeight(LakeProp.NetRack, water, 0.4));
        Assert.All(Enum.GetValues<LakeProp>(), p => Assert.Equal(p == LakeProp.Boat, LakeLooks.Afloat(p)));
    }

    [Fact]
    public void Les_pieces_de_la_rive_sont_hors_des_obstacles_des_chemins_et_des_lieux_ou_l_on_s_arrete()
    {
        var ashore = Placed.Value.Where(p => p.Prop == LakeProp.BoatAshore || p.Prop == LakeProp.NetRack).ToList();
        Assert.Equal(5, ashore.Count);
        JsonNode zone = ZoneJson;
        var stops = zone["safePoints"]!.AsArray().Select(s => (X: s!["position"]![0]!.GetValue<double>(), Z: s["position"]![1]!.GetValue<double>()))
            .Concat(zone["doors"]!.AsArray().Select(s => (X: s!["position"]![0]!.GetValue<double>(), Z: s["position"]![1]!.GetValue<double>()))).ToList();
        foreach (LakePlacement p in ashore)
        {
            Assert.False(InWater(p.X, p.Z), p.Id);
            Assert.InRange(ToShore(p.X, p.Z), LakeLooks.AshoreClearance, 4);   // au bord de l'eau, sur la terre
            Assert.True(LakeLooks.Clear(p.X, p.Z, LakeLooks.AshoreClearance, Obstacles, Roads.Value), p.Id);
            foreach (SpaceObstacle o in Obstacles)
            {
                Assert.False(Inside(Points(o), p.X, p.Z), p.Id + " dans " + o.Id);
                Assert.True(ToEdge(Points(o), p.X, p.Z) >= LakeLooks.AshoreClearance, p.Id + " contre " + o.Id);
            }
            foreach (StyleRoad road in Roads.Value)
                for (int i = 0; i + 1 < road.Points.Count; i++)
                    Assert.True(ToSegment(p.X, p.Z, road.Points[i], road.Points[i + 1]) >= road.Width / 2 + LakeLooks.AshoreClearance, p.Id + " sur " + road.Id);
            Assert.All(stops, s => Assert.True(Math.Sqrt(Math.Pow(s.X - p.X, 2) + Math.Pow(s.Z - p.Z, 2)) >= 4, p.Id));
        }
        // Les tabliers non plus ne coupent aucun chemin : le grand ponton prolonge le chemin des pontons (relecture de la PR #352 : le chemin,
        // prolongé jusqu'à la rive, mène à son pied ; son bout reste à 3,5 m au moins du premier tronçon).
        foreach (LakePlacement p in Placed.Value.Where(p => p.Prop == LakeProp.Jetty || p.Prop == LakeProp.JettyEnd))
            foreach (StyleRoad road in Roads.Value)
                for (int i = 0; i + 1 < road.Points.Count; i++)
                    Assert.True(ToSegment(p.X, p.Z, road.Points[i], road.Points[i + 1]) >= road.Width / 2 + 2, p.Id + " sur " + road.Id);
        // Une pièce de rive qui tomberait sur un obstacle ou sur un chemin n'est pas posée.
        Assert.False(LakeLooks.Clear(3.55, -873.3, LakeLooks.AshoreClearance, Obstacles, Roads.Value));   // le bout du chemin des pontons
        Assert.False(LakeLooks.Clear(-90, -884, LakeLooks.AshoreClearance, Obstacles, Roads.Value));   // la première cabane
        Assert.False(LakeLooks.Clear(0, -1000, LakeLooks.AshoreClearance, Obstacles, Roads.Value));   // le milieu du lac
        var blocked = Obstacles.Concat(new[] { Water("rocher_essai", -40, -900, 60, -855) }).ToList();
        Assert.DoesNotContain(LakeLooks.Layout(blocked, Roads.Value), p => p.Jetty == "ponton_du_chemin" && (p.Prop == LakeProp.BoatAshore || p.Prop == LakeProp.NetRack));
    }

    [Fact]
    public void Sans_eau_rien_n_est_pose_et_un_ponton_trop_long_est_raccourci()
    {
        Assert.Empty(LakeLooks.Layout(Array.Empty<SpaceObstacle>()));
        Assert.Empty(LakeLooks.Layout(null!));
        Assert.Empty(LakeLooks.Layout(Obstacles.Where(o => !o.Id.StartsWith("riviere", StringComparison.Ordinal)).ToList()));
        // Une zone qui n'a que le petit lac : seul le ponton de pêche.
        var village = LakeLooks.Layout(Obstacles.Where(o => !o.Id.StartsWith(LakeLooks.GrandLac, StringComparison.Ordinal)).ToList());
        Assert.NotEmpty(village);
        Assert.All(village, p => Assert.Equal("ponton_de_peche", p.Jetty));
        // Un lac de 11 m de large devant le bout du chemin : le grand ponton perd sa plate-forme et des tronçons, et reste dans l'eau.
        var pond = new[] { Water("riviere_grand_lac", -30, -880, 30, -869) };
        var small = LakeLooks.Layout(pond);
        var kept = small.Where(p => p.Jetty == "ponton_du_chemin").ToList();
        Assert.Equal(2, kept.Count(p => p.Prop == LakeProp.Jetty));
        Assert.DoesNotContain(kept, p => p.Prop == LakeProp.JettyEnd);
        Assert.All(kept.Where(p => p.Prop == LakeProp.Jetty), p => Assert.InRange(p.Z, -880, -869));
        // Un filet d'eau de 2 m : aucun ponton.
        Assert.DoesNotContain(LakeLooks.Layout(new[] { Water("riviere_grand_lac", -30, -871, 30, -869) }), p => p.Prop == LakeProp.Jetty);
        // La bande de glace praticable n'est jamais une rive de ponton, et une eau voisine derrière un bord n'en fait pas une rive.
        var ice = new[] { Water("riviere_glace_du_lac_marais", -5, -880, 5, -861) };
        Assert.Empty(LakeLooks.Layout(ice));
    }

    [Fact]
    public void Les_barques_se_balancent_peu_et_pas_ensemble()
    {
        for (double t = 0; t < 60; t += 0.37)
        {
            var b = LakeLooks.Bob("ponton_du_chemin/barque1", t);
            Assert.InRange(b.Height, -LakeLooks.BobHeight, LakeLooks.BobHeight);
            Assert.InRange(b.Roll, -LakeLooks.BobRoll, LakeLooks.BobRoll);
            Assert.InRange(b.Pitch, -LakeLooks.BobPitch, LakeLooks.BobPitch);
        }
        Assert.Equal(LakeLooks.Bob("a", 3.2), LakeLooks.Bob("a", 3.2));
        // Relecture de la PR #352 : la phase, calculée une fois à la pose, donne le même balancement.
        Assert.Equal(LakeLooks.Bob("ponton_du_chemin/barque1", 7.7), LakeLooks.Bob(LakeLooks.BobPhase("ponton_du_chemin/barque1"), 7.7));
        Assert.InRange(LakeLooks.BobPhase("x"), 0, 2 * Math.PI);
        Assert.NotEqual(LakeLooks.Bob("ponton_du_chemin/barque1", 3.2), LakeLooks.Bob("ponton_du_chemin/barque2", 3.2));
        Assert.True(LakeLooks.BobHeight < LakeLooks.BoatDraft / 4);   // elle ne sort jamais de l'eau
    }

    // --- Feu de camp -----------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Le_feu_de_camp_de_Gaspard_a_son_modele_ses_flammes_et_sa_lueur()
    {
        // L'atelier des données : le lieu « feu_de_camp », où l'on cuisine.
        JsonNode place = ZoneJson["places"]!.AsArray().Single(p => p!["id"]!.GetValue<string>() == LakeLooks.CampfireWorkshop)!;
        Assert.Equal("Feu de camp de Gaspard", place["name"]!.GetValue<string>());
        JsonNode crafting = JsonNode.Parse(File.ReadAllText(Path.Combine(DataDirectory, "world", "crafting.json")))!;
        Assert.Contains(LakeLooks.CampfireWorkshop, crafting.ToJsonString());
        Assert.Contains(LakeLooks.CampfireModel, LakeLooks.Models);
        // Flammes sous la marmite (0,8 m), dans le cercle de pierres (1,3 m).
        var size = LakeLooks.SizeOf(LakeLooks.CampfireModel);
        Assert.InRange(LakeLooks.CampfireEmbers + LakeLooks.CampfireFlame, 0.5, 0.8);
        Assert.InRange(LakeLooks.CampfireRadius, 0.1, 0.65 / 2);
        Assert.InRange(LakeLooks.CampfireLightHeight, LakeLooks.CampfireEmbers, size.Height);
        Assert.True(LakeLooks.CampfireColor.R > LakeLooks.CampfireColor.G && LakeLooks.CampfireColor.G > LakeLooks.CampfireColor.B);   // chaude
        // Budget mesuré : téléphone 10 flammes sans étincelles ; PC modeste moins qu'un bon PC ; jamais plus de 28 et 12.
        Assert.Equal((10, 0, 9.0), LakeLooks.CampfireBudget(true, 1));
        Assert.Equal((28, 12, 26.0), LakeLooks.CampfireBudget(false, 1));
        Assert.Equal(LakeLooks.CampfireBudget(false, 1), LakeLooks.CampfireBudget(false, 5));
        Assert.Equal(LakeLooks.CampfireBudget(false, 1), LakeLooks.CampfireBudget(false, double.NaN));   // relecture de la PR #352
        var modest = LakeLooks.CampfireBudget(false, 0.6);
        Assert.Equal((17, 7, 16.0), modest);
        Assert.Equal(LakeLooks.CampfireBudget(false, 0.4), LakeLooks.CampfireBudget(false, 0));
        Assert.True(LakeLooks.CampfireBudget(false, 0).Flames >= LakeLooks.CampfireBudget(true, 1).Flames);
        for (double t = 0; t < 30; t += 0.05) Assert.InRange(LakeLooks.CampfireFlicker(t), 0.8, 1.1);
        Assert.NotEqual(LakeLooks.CampfireFlicker(1.0), LakeLooks.CampfireFlicker(1.3));
    }

    // --- Unity -----------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Unity_pose_le_kit_dans_son_fichier_partiel_avec_repli_et_jamais_dans_l_Envers()
    {
        string lac = Unity("Assets", "EdS", "Game", "SpaceView.Lac.cs");
        string view = Unity("Assets", "EdS", "Game", "SpaceView.cs");
        // Obstacles du marais : pris avant l'habit d'avant, qui reste le repli (LakeObstacle rend faux sans modèle).
        Assert.Contains("if (LakeObstacle(obstacle, points)) return;", view);
        Assert.True(view.IndexOf("if (LakeObstacle(obstacle, points)) return;", StringComparison.Ordinal) < view.IndexOf("if (fence == StyleFence.Palisade)", StringComparison.Ordinal));
        Assert.Contains("LakeDecor();", view);
        Assert.Contains("LakeLooks.PieceFor(", lac);
        Assert.Contains("LakeLooks.Layout(", lac);
        Assert.Contains("CryptModel(LakeLooks.Folder", lac);
        Assert.Contains("if (model == null) return false;", lac);
        Assert.Contains("_envers", lac);   // rien dans l'Envers
        Assert.Contains("_cave", lac);   // ni dans un dessous
        Assert.Contains("StyleRules.WaterLevel", lac);
        Assert.Contains("LakeLooks.Bob(_phase, Time.time)", Unity("Assets", "EdS", "Game", "BoatBob.cs"));
        Assert.Contains("_phase = LakeLooks.BobPhase(id);", Unity("Assets", "EdS", "Game", "BoatBob.cs"));
        // Aucune collision ajoutée : affichage seulement.
        Assert.DoesNotContain("AddComponent<BoxCollider>", lac);
        Assert.DoesNotContain("AddComponent<MeshCollider>", lac);
        Assert.Contains("Object.Destroy(c)", lac);
        // Matières du kit posées par « Préparer l'essai de style ».
        Assert.Contains("LakePieces(notes);", Unity("Assets", "EdS", "Editor", "EdsStyle.cs"));
        Assert.Contains("LakeLooks.NameOf", Unity("Assets", "EdS", "Editor", "EdsStyle.Lac.cs"));
    }

    [Fact]
    public void Unity_remplace_le_cylindre_de_braises_par_le_feu_de_camp()
    {
        string markers = Unity("Assets", "EdS", "Game", "WorldMarkers.cs");
        string fire = Unity("Assets", "EdS", "Game", "WorldMarkers.Campfire.cs");
        Assert.Contains("if (workshop.Id == LakeLooks.CampfireWorkshop)", markers);
        Assert.Contains("Campfire(fire)", markers);
        Assert.Contains("LakeLooks.CampfireModel", fire);
        Assert.Contains("LakeLooks.CampfireBudget(Application.isMobilePlatform, DeviceQuality.Scene.Particles)", fire);
        Assert.Contains("LakeLooks.CampfireFlicker(", fire);
        Assert.Contains("LightType.Point", fire);
        Assert.Contains("LightShadows.None", fire);   // une lueur sans ombre : légère pour le téléphone
        Assert.Contains("EdS/Particule", fire);   // le shader de particules du jeu : aucun shader nouveau
        Assert.Contains("return false;", fire);   // sans modèle : le cylindre « braises » d'avant reste
    }
}
