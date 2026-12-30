using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using EdS.Data.Zones;
using EdS.Runtime;
using Xunit.Abstractions;

namespace EdS.Data.Tests;

/// <summary>
/// V3.29.2 (mission « collines » du 30 décembre 2026 : « les collines sont vides et les arbres ont l'air faux ») : la rase campagne, calculée et fixée au monde, à
/// l'écart de tout ce que le joueur cherche ; ses maillages, ses images, ce qu'elle coûte ; la couleur des feuillages de près et de loin. L'aspect à l'écran se juge dans Unity.
/// </summary>
[Trait("Category", "Runtime")]
public class V3292CollinesTests
{
    private readonly ITestOutputHelper _output;

    public V3292CollinesTests(ITestOutputHelper output) => _output = output;

    private static string Script(string name, string folder = "Game") => File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", folder, name));

    private static readonly Lazy<(AdventureMap Map, GroundRelief Relief, Countryside Country, List<CountryItem>[] Cells)> Vallons = new(() =>
    {
        string root = Lot93UnityPackageTests.Root;
        string save = Path.Combine(Path.GetTempPath(), "eds_collines_" + Guid.NewGuid().ToString("N"), "sauvegarde.json");
        AdventureMap map = AdventureSession.Load(Path.Combine(root, "data", "v0"), Path.Combine(root, "scenarios"), save).Map.Whole;
        GroundRelief relief = GroundRelief.For(map);
        Countryside country = Countryside.For(map, relief)!;
        var cells = new List<CountryItem>[country.Columns * country.Rows];
        for (int i = 0; i < cells.Length; i++) cells[i] = country.Cell(i % country.Columns, i / country.Columns);
        return (map, relief, country, cells);
    });

    private static IEnumerable<CountryItem> Items => Vallons.Value.Cells.SelectMany(c => c);

    private static bool Tall(CountryItem i) => i.Kind is CountryKind.Tree or CountryKind.Hedge or CountryKind.Wall or CountryKind.Hay or CountryKind.Bush;

    // --- Places -------------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void La_campagne_est_peuplee_et_toujours_la_meme()
    {
        var (map, relief, country, cells) = Vallons.Value;
        var count = Items.GroupBy(i => i.Kind).ToDictionary(g => g.Key, g => g.Count());
        _output.WriteLine(string.Join(", ", count.Select(p => p.Key + " " + p.Value)));
        Assert.True(count[CountryKind.Tree] > 9000 && count[CountryKind.Hedge] > 20000 && count[CountryKind.Wall] > 4000 && count[CountryKind.Hay] > 300 && count[CountryKind.Rock] > 5000);
        // Une autre construction, un autre ordre : les mêmes choses, chacune dans son carreau.
        Countryside again = Countryside.For(map, relief)!;
        foreach (int i in new[] { 700, 401, 12, 300 }) Assert.Equal(cells[i], again.Cell(i % country.Columns, i / country.Columns));
        for (int i = 0; i < cells.Length; i++)
            foreach (CountryItem item in cells[i])
            {
                Assert.Equal(i % country.Columns, (int)Math.Floor((item.X - country.OriginX) / Countryside.CellMeters));
                Assert.Equal(i / country.Columns, (int)Math.Floor((item.Z - country.OriginZ) / Countryside.CellMeters));
            }
        // Les collines des photos vides (la mine) ont maintenant des haies, des murets et des arbres à moins de 200 m.
        int Near(CountryKind kind, double x, double z) => Items.Count(i => i.Kind == kind && Math.Abs(i.X - x) < 200 && Math.Abs(i.Z - z) < 200);
        Assert.True(Near(CountryKind.Tree, 1016, 190) > 40 && Near(CountryKind.Hedge, 1016, 190) + Near(CountryKind.Wall, 1016, 190) > 60);
    }

    [Fact]
    public void Rien_ne_pousse_sur_un_chemin_un_obstacle_l_eau_ni_un_lieu_bati()
    {
        var (map, relief, country, _) = Vallons.Value;
        var polygons = map.Obstacles.Select(o => o.Points.Select(p => (X: p.X.Raw / 10000.0, Z: p.Z.Raw / 10000.0)).ToList()).Select(p => (Points: p, X0: p.Min(q => q.X), Z0: p.Min(q => q.Z), X1: p.Max(q => q.X), Z1: p.Max(q => q.Z))).ToList();
        foreach (CountryItem i in Items)
        {
            // La haie et le muret : leurs deux bouts aussi (aucun ne ferme une route).
            double half = i.Kind == CountryKind.Wall ? 2.05 : i.Kind == CountryKind.Hedge ? 1.25 : 0;
            foreach (double t in half > 0 ? new[] { -half, 0, half } : new[] { 0.0 })
            {
                double x = i.X + Math.Cos(i.Yaw) * t, z = i.Z + Math.Sin(i.Yaw) * t;
                double road = TownRules.RoadAt(x, z, map.Roads).Edge;
                Assert.True(road >= (Tall(i) ? 1.2 : 1.0), $"{i.Kind} à {road:0.0} m d'une route en {x:0},{z:0}");
            }
            foreach (var o in polygons)
            {
                if (i.X < o.X0 - 3 || i.X > o.X1 + 3 || i.Z < o.Z0 - 3 || i.Z > o.Z1 + 3) continue;
                Assert.True(GroundRelief.PolygonDistance(o.Points, i.X, i.Z) >= (Tall(i) ? 3 : 1.2), $"{i.Kind} contre un obstacle en {i.X:0},{i.Z:0}");
            }
            Assert.True(relief.Water(i.X, i.Z) >= 2.5);
            Assert.False(country.InBuilt(i.X, i.Z));
        }
    }

    [Fact]
    public void Tout_ce_que_le_joueur_cherche_reste_degage()
    {
        var (map, _, _, _) = Vallons.Value;
        Assert.True(map.KeepClear.Count > 400);
        var tall = Items.Where(Tall).ToLookup(i => ((int)Math.Floor(i.X / 32), (int)Math.Floor(i.Z / 32)));
        void Clear(double x, double z, double radius, string what)
        {
            int c = (int)Math.Floor(x / 32), r = (int)Math.Floor(z / 32);
            for (int dc = -2; dc <= 2; dc++)
                for (int dr = -2; dr <= 2; dr++)
                    foreach (CountryItem i in tall[(c + dc, r + dr)])
                        Assert.True((i.X - x) * (i.X - x) + (i.Z - z) * (i.Z - z) >= radius * radius, $"{i.Kind} en {i.X:0},{i.Z:0}, à moins de {radius:0.0} m de {what} ({x:0},{z:0})");
        }
        foreach ((double x, double z, double radius) in map.KeepClear) Clear(x, z, radius, "une place dégagée");
        // Ni sur un arbre de décor déjà posé (berges, vergers).
        foreach (TreeSpot t in Countryside.Planted(map)) Clear(t.X, t.Z, 4.5, "un arbre des berges ou des vergers");
        // Contre-épreuve, sans passer par les catalogues : toute place écrite dans les données du monde pour les Vallons.
        string world = Path.Combine(Lot93UnityPackageTests.Root, "data", "v0", "world");
        int places = 0;
        foreach (string file in new[] { "exploration", "worldbosses", "corruption", "fishing", "caravans", "moon", "seasons", "chronicle", "stalls", "dungeons", Path.Combine("zones", "vallons") })
            places += Walk(JsonDocument.Parse(File.ReadAllText(Path.Combine(world, file + ".json"))).RootElement, file, null, 7, (x, z, what) => Clear(x, z, 6.5, what));
        places += Walk(JsonDocument.Parse(File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "scenarios", "zones", "vallons.json"))).RootElement, "créatures", null, 13, (x, z, what) => Clear(x, z, 13, what));
        Assert.True(places > 420, places.ToString(CultureInfo.InvariantCulture));
        _output.WriteLine($"{map.KeepClear.Count} places dégagées, {places} places lues dans les données");
    }

    /// <summary>Toutes les places [x, z] d'un fichier, sauf celles d'une autre zone ; rend leur nombre.</summary>
    private static int Walk(JsonElement e, string path, string? zone, double radius, Action<double, double, string> place)
    {
        int found = 0;
        if (e.ValueKind == JsonValueKind.Object)
        {
            foreach (string name in new[] { "zone", "sealZone", "chiefZone" })
                if (e.TryGetProperty(name, out JsonElement z) && z.ValueKind == JsonValueKind.String) zone = z.GetString();
            // Un sceau de donjon est dans la zone de son donjon, un piège aussi.
            if (zone != null && zone != "zone.vallons" || path.Contains("roads") || path.Contains(".places") || path.Contains("region") || path.Contains("obstacles") || path.Contains(".traps") || path.Contains(".heroic")) return 0;
            foreach (JsonProperty p in e.EnumerateObject())
            {
                if (p.Name is "position" or "at" or "altar" or "anchor" or "stag" or "judge" or "fallback" && p.Value.ValueKind == JsonValueKind.Array && p.Value.GetArrayLength() == 2)
                {
                    place(p.Value[0].GetDouble(), p.Value[1].GetDouble(), path + "." + p.Name);
                    found++;
                }
                else found += Walk(p.Value, path + "." + p.Name, zone, radius, place);
            }
        }
        else if (e.ValueKind == JsonValueKind.Array)
            foreach (JsonElement child in e.EnumerateArray()) found += Walk(child, path, zone, radius, place);
        return found;
    }

    [Fact]
    public void Aucun_mur_infranchissable()
    {
        var (_, _, _, _) = Vallons.Value;
        Assert.All(Items, i =>
        {
            if (i.Kind == CountryKind.Wall) Assert.InRange(i.Height, 0.15, Countryside.WallMost);
            if (i.Kind == CountryKind.Hedge) Assert.InRange(i.Height, 0.6, Countryside.HedgeMost);
            if (i.Kind is CountryKind.Rock or CountryKind.Scree) Assert.InRange(i.Height, 0.05, Countryside.RockMost);
        });
        // Des trouées : en suivant une haie ou un muret, on trouve un passage au plus tard au bout d'un bord de parcelle.
        var pieces = Items.Where(i => i.Kind is CountryKind.Hedge or CountryKind.Wall).ToList();
        var grid = pieces.ToLookup(i => ((int)Math.Floor(i.X / 8), (int)Math.Floor(i.Z / 8)));
        double longest = 0;
        foreach (CountryItem start in pieces.Where((_, k) => k % 7 == 0))
        {
            double length = 0;
            CountryItem at = start;
            for (int step = 0; step < 200; step++)
            {
                double piece = at.Kind == CountryKind.Wall ? Countryside.WallPiece : Countryside.HedgePiece, ex = at.X + Math.Cos(at.Yaw) * piece, ez = at.Z + Math.Sin(at.Yaw) * piece;
                CountryItem? next = null;
                for (int dc = -1; dc <= 1; dc++)
                    for (int dr = -1; dr <= 1; dr++)
                        foreach (CountryItem o in grid[((int)Math.Floor(ex / 8) + dc, (int)Math.Floor(ez / 8) + dr)])
                            if (o.Kind == at.Kind && Math.Cos(o.Yaw - at.Yaw) > 0.9 && (o.X - ex) * (o.X - ex) + (o.Z - ez) * (o.Z - ez) < piece * piece * 0.3) next = o;
                if (next is not CountryItem n) break;
                length += piece;
                at = n;
            }
            longest = Math.Max(longest, length);
        }
        _output.WriteLine($"plus long bout sans trouée : {longest:0} m");
        Assert.InRange(longest, 10, 80);
    }

    [Fact]
    public void Chaque_pays_garde_son_caractere()
    {
        var (map, _, country, _) = Vallons.Value;
        MapPlace Place(string id) => map.Places.First(p => p.Id == id);
        double Share(string id, Func<CountryItem, bool> what)
        {
            MapPlace p = Place(id);
            double area = (p.MaxX - p.MinX) * (p.MaxZ - p.MinZ) / 10000;
            return Items.Count(i => what(i) && i.X > p.MinX && i.X < p.MaxX && i.Z > p.MinZ && i.Z < p.MaxZ) / area;   // par hectare
        }
        bool Hedge(CountryItem i) => i.Kind == CountryKind.Hedge;
        bool Heath(CountryItem i) => i.Kind == CountryKind.Heath && i.Species == CountrySpecies.Heather || i.Species == CountrySpecies.Broom;
        Assert.True(Share("plaine_de_l_ouest", Hedge) > 1.3 * Share("plaine_de_l_est", Hedge));       // le bocage, puis les grands champs
        Assert.True(Share("hautes_collines", Hedge) < 0.35 * Share("plaine_de_l_ouest", Hedge));
        Assert.True(Share("hautes_collines", Heath) > 5 * Share("plaine_de_l_ouest", Heath) + 1);     // la lande sur les hauteurs
        Assert.True(Share("hautes_collines", i => i.Kind == CountryKind.Wall) > Share("plaine_de_l_ouest", i => i.Kind == CountryKind.Wall));
        double living = Share("terres_corrompues", i => i.Kind == CountryKind.Tree && i.Species != CountrySpecies.Dead), dead = Share("terres_corrompues", i => i.Species == CountrySpecies.Dead && i.Kind == CountryKind.Tree);
        Assert.True(living < 0.12 * Share("plaine_de_l_ouest", i => i.Kind == CountryKind.Tree) && dead > living, $"{living:0.00} vivants, {dead:0.00} morts par hectare");
        Assert.Contains(Items, i => i.Species == CountrySpecies.Dead && i.Kind == CountryKind.Tree);
        Assert.True(Share("route_du_fort", i => i.Species is CountrySpecies.Pine or CountrySpecies.Spruce) > 0.3);
        // Des cultures près des villages, plus sauvage loin d'eux.
        Assert.True(country.FarmAt(-20, -60) > 0.8 && country.FarmAt(1900, 900) < 0.2);
        // Une parcelle ne s'emboîte qu'une fois : le point est dans la parcelle qu'il désigne, et son milieu aussi.
        for (int k = 0; k < 400; k++)
        {
            (long i, long j, double edge) = Countryside.ParcelAt(-1800 + k * 9.7, 1300 - k * 6.1);
            Assert.True(edge >= 0);
            (double cx, double cz) = Countryside.ParcelCenter(i, j);
            Assert.Equal((i, j), (Countryside.ParcelAt(cx, cz).I, Countryside.ParcelAt(cx, cz).J));
        }
    }

    [Fact]
    public void Pas_de_campagne_sans_region_ni_dans_l_Envers()
    {
        var (map, relief, _, _) = Vallons.Value;
        Assert.Null(Countryside.For(new AdventureMap(map.Space, map.Places), GroundRelief.Flat));
        Assert.Null(Countryside.For(new AdventureMap(map.Space, map.Places, map.Roads, region: map.Region, envers: true), relief));
        Assert.Null(CountryProfile.For(DeviceTier.Phone));
        // Une porte qui s'ouvre (son obstacle disparaît) ne refait pas la campagne.
        var open = new EdS.Domain.Space.CombatSpace(map.Space.Min, map.Space.Max, map.Obstacles.Where(o => o.Id != "porte_moulin").ToList());
        Assert.Equal(Countryside.KeyOf(map), Countryside.KeyOf(new AdventureMap(open, map.Places, map.Roads, region: map.Region)));
        Assert.NotEqual(Countryside.KeyOf(map), Countryside.KeyOf(new AdventureMap(map.Space, map.Places.Skip(1), map.Roads, region: map.Region)));
    }

    // --- Forêts des cases ------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Les_forets_des_cases_gardent_leurs_places()
    {
        var (map, _, country, _) = Vallons.Value;
        MapPlace deep = map.Places.First(p => p.Id == "foret_des_loups_profonde");
        int c = (int)((deep.CenterX - country.OriginX) / 128), r = (int)((deep.CenterZ - country.OriginZ) / 128);
        CellDecorSet cell = CellDecor.For(map, map.Region!, new RegionCell(c, r));
        List<CountryItem> trees = country.Forest(c, r);
        Assert.Equal(cell.Trees.Select(t => (t.X, t.Z)), trees.Select(t => (t.X, t.Z)));
        Assert.All(trees, t => Assert.True(t.Forest && t.Kind == CountryKind.Tree));
        // Ce que la vue de la zone dessine elle-même n'est pas doublé.
        var hole = (deep.CenterX - 200, deep.CenterZ - 200, deep.CenterX + 200, deep.CenterZ + 200);
        Assert.Empty(country.Forest(c, r, hole, double.PositiveInfinity));
        // Rien ne manque : tout carreau dont les cases ont des arbres est une forêt pour la campagne.
        for (int i = 0; i < country.Columns * country.Rows; i += 5)
            if (!country.HasForest(i % country.Columns, i / country.Columns)) Assert.Empty(CellDecor.For(map, map.Region!, new RegionCell(i % country.Columns, i / country.Columns)).Trees);
        Assert.Contains("if (CountryView.Draws(_envers)) break;", Script("CellStreamView.cs"), StringComparison.Ordinal);
    }

    // --- Maillages, images, couleurs ----------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Un_carreau_est_un_seul_maillage_sain()
    {
        var (_, relief, country, cells) = Vallons.Value;
        Assert.Equal(CountryVertex.Bytes, Unsafe.SizeOf<CountryVertex>());
        for (double v = -3.7; v < 70; v += 0.0371) Assert.Equal(BitConverter.HalfToUInt16Bits((Half)v), CountryMesh.Half(v));
        Assert.Equal((ushort)0, CountryMesh.Half(0));
        Assert.Equal((Half)529, BitConverter.UInt16BitsToHalf(CountryMesh.Half(529)));   // les genres sont exacts
        var mesh = new CountryMesh();
        int k = Enumerable.Range(0, cells.Length).OrderByDescending(i => cells[i].Count).First();
        foreach (bool far in new[] { false, true })
        {
            mesh.Clear(country.OriginX + k % country.Columns * 128.0, country.OriginZ + k / country.Columns * 128.0);
            mesh.Add(cells[k], relief, far);
            Assert.True(mesh.VertexCount > 100 && mesh.IndexCount % 3 == 0);
            Assert.All(mesh.Indices.Take(mesh.IndexCount), i => Assert.InRange(i, 0, mesh.VertexCount - 1));
            foreach (CountryVertex v in mesh.Vertices.Take(mesh.VertexCount))
            {
                Assert.True(float.IsFinite(v.X + v.Y + v.Z) && v.X > -14 && v.X < 142 && v.Z > -14 && v.Z < 142);
                int kind = (int)(float)BitConverter.UInt16BitsToHalf(v.Kind);
                Assert.True(kind >= CountryMesh.Solid ? kind <= CountryMesh.Solid + 3 : kind % 16 < CountryPalette.Species && kind / 16 < 16);
                Assert.InRange((float)BitConverter.UInt16BitsToHalf(v.Draw), 0f, 1f);
            }
        }
        Assert.Equal(16 * CountryImages.Broad + (int)CountrySpecies.Oak, CountryMesh.KindOf(CountrySpecies.Oak, CountryImages.Broad));
    }

    [Fact]
    public void L_image_des_feuillages_garde_sa_couverture_au_loin()
    {
        byte[][] levels = CountryImages.Leaves();
        Assert.Equal(levels[0], CountryImages.Leaves()[0]);   // la même à chaque lancement
        for (int t = 0; t < 16; t++)
        {
            double first = 0;
            for (int l = 0; l < CountryImages.Levels; l++)
            {
                int side = CountryImages.Side >> l, n = side / CountryImages.Tiles, on = 0;
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                        if (levels[l][((t / 4 * n + y) * side + t % 4 * n + x) * 4 + 3] >= 128) on++;
                double share = on / (double)(n * n);
                if (l == 0) first = share;
                Assert.True(first > 0.02 && share > first * 0.75 && share < first * 1.3 + 0.02, $"rameau {t}, réduction {l} : {share:0.000} pour {first:0.000}");
            }
        }
    }

    [Fact]
    public void Une_seule_couleur_par_essence_de_pres_comme_de_loin()
    {
        var colors = new float[CountryPalette.Species * 4];
        CountryPalette.Fill(colors, 1, 1);
        for (int i = 0; i < CountryPalette.Species; i++)
        {
            var (r, g, b, bare) = CountryPalette.Of((CountrySpecies)i, 1);
            Assert.Equal((float)g, colors[4 * i + 1]);
            Assert.Equal(0, bare);
            if ((CountrySpecies)i is CountrySpecies.Heather or CountrySpecies.Dead or CountrySpecies.Straw) continue;
            // Des verts d'été : le vert domine, le bleu reste loin derrière (les feuilles étaient turquoise), jamais noir ni blanc.
            Assert.True(g > 1.15 * r && g > 1.8 * b && g is > 0.04 and < 0.2, ((CountrySpecies)i).ToString());
        }
        // L'hiver, les feuillus sont nus, les résineux non ; à mi-transition, la moitié des cartes.
        Assert.Equal((1.0, 0.0), (CountryPalette.Of(CountrySpecies.Oak, 3).Bare, CountryPalette.Of(CountrySpecies.Spruce, 3).Bare));
        CountryPalette.Fill(colors, 3, 0.5);
        Assert.Equal(0.5f, colors[4 * (int)CountrySpecies.Beech + 3], 3);
        // Le shader : autant de couleurs, les mêmes genres, les mêmes rameaux nus.
        string calcul = Script("Campagne.hlsl");
        Assert.Contains($"float4 _EdsCampagneEssences[{CountryPalette.Species}];", calcul, StringComparison.Ordinal);
        Assert.Contains($"#define CAMPAGNE_PLEIN {CountryMesh.Solid}.0", calcul, StringComparison.Ordinal);
        Assert.Contains($"rameau > 7.5 ? {CountryImages.FarTwigs}.0 : rameau > 2.5 ? {CountryImages.BareStrands}.0 : rameau > 1.5 ? {CountryImages.Thicket}.0 : {CountryImages.Twigs}.0", calcul, StringComparison.Ordinal);
        Assert.Contains($"essence == {(int)CountrySpecies.Broom} || essence == {(int)CountrySpecies.Heather}", Script("Campagne.shader"), StringComparison.Ordinal);
    }

    [Fact]
    public void Les_arbres_de_l_atelier_ne_sont_plus_bleus_et_leurs_imposteurs_les_suivent()
    {
        foreach (TreeEssence essence in AtelierTrees.Essences)
            for (int season = 0; season < 4; season++)
            {
                var g = AtelierLeaves.ImpostorGain(essence, season);
                Assert.InRange(Math.Min(g.R, Math.Min(g.G, g.B)), 0.4, 4);
                Assert.InRange(Math.Max(g.R, Math.Max(g.G, g.B)), 0.4, 4);
                StyleTint tint = AtelierLeaves.LeafTint(essence, season);
                Assert.True(tint.G >= tint.B && tint.R is > 0.4 and <= 1 && tint.G <= 1);
            }
        Assert.Equal((1.0, 2.0, 2.0), (AtelierLeaves.ImpostorGain(TreeEssence.Chene, 1).Reach, AtelierLeaves.ImpostorGain(TreeEssence.Chene, 2).Reach, AtelierLeaves.ImpostorGain(TreeEssence.Mort, 1).Reach));
        Assert.True(AtelierLeaves.LeafTint(TreeEssence.Saule, 1).R < 0.6);   // les saules presque gris
        string shader = Script("Feuillage.shader"), trees = Script("SpaceView.Trees.cs");
        // La cause : la normale du houppier retournée vers le cœur de l'arbre ; et le reflet du ciel en plein.
        Assert.Contains("normalWS = feuille > 0.5h || IS_FRONT_VFACE(facing, true, false) ? normalWS : -normalWS;", shader, StringComparison.Ordinal);
        Assert.Contains("#define _SPECULAR_SETUP 1", shader, StringComparison.Ordinal);
        Assert.Contains("surface.smoothness = _Smoothness * (1.0h - feuille);", shader, StringComparison.Ordinal);
        Assert.Contains("_Imposteur (\"Imposteur\", Vector) = (1, 1, 1, 0)", shader, StringComparison.Ordinal);   // par défaut, une matière d'avant est un arbre
        Assert.Contains("AtelierLeaves.ImpostorGain(b.Essence, season)", trees, StringComparison.Ordinal);
        Assert.Contains("AtelierLeaves.LeafTint(known, season)", trees, StringComparison.Ordinal);
        foreach (string both in new[] { shader, Script("Campagne.hlsl") }) Assert.Contains("#include \"FeuilleLumiere.hlsl\"", both, StringComparison.Ordinal);
    }

    [Fact]
    public void Le_sol_et_l_herbe_prennent_la_teinte_des_parcelles()
    {
        var (_, _, country, _) = Vallons.Value;
        double low = 9, high = 0;
        for (int k = 0; k < 3000; k++)
        {
            var t = country.TintAt(-1850 + k * 1.31, 1400 - k * 0.97);
            Assert.True(t.R is > 0.3 and < 4 && t.G is > 0.3 and < 4 && t.B is > 0.3 and < 4 && t.Spots is >= 0 and <= 1);
            low = Math.Min(low, t.R / t.G);
            high = Math.Max(high, t.R / t.G);
        }
        Assert.True(low < 0.95 && high > 1.45, $"{low:0.00} à {high:0.00}");   // du trèfle au chaume
        // L'ombre des arbres assombrit l'image, sans en sortir.
        byte[] pixels = Enumerable.Repeat((byte)128, Countryside.TintWidth * Countryside.TintHeight * 4).ToArray();
        country.Shade(pixels, Items.Where(i => i.Kind == CountryKind.Tree).ToList());
        Assert.True(pixels.Min() < 110 && pixels.Max() == 128 && pixels.Where((_, i) => i % 4 == 3).All(b => b == 128));
        // Sans campagne, les facteurs valent 1 : le sol de la V3.26.5 ne change pas.
        string tint = Script("CampagneSol.hlsl");
        Assert.Contains("step(0.0000001, _EdsCampagnePlace.z)", tint, StringComparison.Ordinal);
        Assert.Contains("lerp(half4(1.0h, 1.0h, 1.0h, 1.0h), t, dedans)", tint, StringComparison.Ordinal);
        Assert.Contains("campagne.rgb", Script("Sol.hlsl"), StringComparison.Ordinal);
        Assert.Contains("CampagneSol(pivot.xz).rgb", Script("Herbe.shader"), StringComparison.Ordinal);
        // Le calcul se lit aussi hors de Unity : ni conversion à la C, ni fichier d'URP, ni nombre sans point.
        foreach (string file in new[] { "Campagne.hlsl", "CampagneSol.hlsl", "FeuilleLumiere.hlsl" })
        {
            Assert.DoesNotMatch(@"\((half|float)[234]?\)", Script(file));
            Assert.DoesNotContain("Packages/", Script(file), StringComparison.Ordinal);
        }
    }

    // --- Ce que cela coûte --------------------------------------------------------------------------------------------------------------------------

    /// <summary>Les photos de contrôle du 30 décembre 2026 : œil (x, z, hauteur), cible (x, z, hauteur).</summary>
    private static readonly (string Name, double X, double Z, double Y, double Tx, double Tz, double Ty)[] Views =
    {
        ("car_est", 78, -36, 2.4, 140, -30, 4), ("car_sud", 78, -40, 2.4, 80, -110, 4), ("car_nord", 76, -20, 2.4, 70, 60, 4), ("car_haut", 60, -60, 26, 110, 10, 0),
        ("vil_pont", 14, 6, 3, 2, -14, 0), ("vil_ouest", -30, -8, 2.6, -110, 0, 4), ("vil_haut", 60, 40, 34, 0, -20, 0), ("fer_ouest", -76, -44, 2.6, -160, -70, 4), ("fer_haut", -110, -20, 28, -40, -90, 0),
        ("val_aval", 344, 642, 3, 300, 560, 0), ("val_amont", 328, 654, 3, 390, 740, 1), ("val_haut", 370, 610, 26, 300, 560, 0), ("val_cote", 340, 660, 2.4, 260, 700, 6),
        ("lac_rive", 6, -846, 2.6, -60, -930, 0), ("lac_haut", 0, -810, 24, 40, -930, 0), ("lac_nord", 0, -850, 2.4, 0, -760, 4), ("min_nord", 1016, 150, 2.4, 1000, 230, 6), ("min_ouest", 1010, 134, 2.4, 920, 140, 5),
        ("min_haut", 1040, 110, 30, 980, 220, 4), ("ber_est", -124, 1078, 2.4, -40, 1100, 4), ("ber_nord", -130, 1084, 2.4, -120, 1180, 6), ("ber_haut", -90, 1040, 26, -160, 1140, 4),
        ("foret", -400, 520, 3, -520, 640, 3), ("bocage", -420, 0, 30, -520, 60, 0),
    };

    [Fact]
    public void Au_plus_une_cinquantaine_de_dessins_sur_un_PC_modeste()
    {
        var (_, relief, country, cells) = Vallons.Value;
        CountryProfile profile = CountryProfile.For(DeviceTier.Modest)!;
        var mesh = new CountryMesh();
        var sizes = new Dictionary<CountryStream.Piece, (float Low, float High, int Triangles, int Vertices)>();
        (float Low, float High, int Triangles, int Vertices) Size(CountryStream.Piece p)
        {
            if (sizes.TryGetValue(p, out var s)) return s;
            double side = CountryStream.Side(p.Far);
            mesh.Clear(country.OriginX + p.Column * side, country.OriginZ + p.Row * side);
            int n = p.Far ? CountryProfile.FarCells : 1;
            for (int r = p.Row * n; r < Math.Min(country.Rows, (p.Row + 1) * n); r++)
                for (int c = p.Column * n; c < Math.Min(country.Columns, (p.Column + 1) * n); c++)
                {
                    mesh.Add(cells[r * country.Columns + c], relief, p.Far, profile.Detail);
                    mesh.Add(country.Forest(c, r), relief, p.Far, profile.Detail);
                }
            return sizes[p] = (mesh.Low, mesh.High, mesh.Triangles, mesh.VertexCount);
        }
        int most = 0;
        long mostTriangles = 0;
        foreach (var v in Views)
        {
            var stream = new CountryStream(country.OriginX, country.OriginZ, country.Columns, country.Rows, profile);
            double least = stream.RelayAt(v.X, v.Z);
            Assert.Equal(0, least);   // rien de près encore : tout est montré de loin
            for (int k = 0; k < 500 && stream.Next(v.X, v.Z) is CountryStream.Piece p; k++) stream.Complete(p);
            Assert.Null(stream.Next(v.X, v.Z));
            Assert.Equal(profile.Relay, stream.RelayAt(v.X, v.Z));
            Assert.Null(stream.Left(v.X, v.Z));
            double ey = relief.Height(v.X, v.Z) + v.Y, ty = relief.Height(v.Tx, v.Tz) + v.Ty;
            int near = 0, far = 0, shadows = 0;
            long triangles = 0, vertices = 0;
            foreach (CountryStream.Piece p in stream.Built)
            {
                var s = Size(p);
                if (s.Triangles == 0) continue;
                double side = CountryStream.Side(p.Far), x0 = country.OriginX + p.Column * side - 8, z0 = country.OriginZ + p.Row * side - 8;
                bool seen = Seen((v.X, ey, v.Z), (v.Tx, ty, v.Tz), x0, s.Low - 1, z0, x0 + side + 16, s.High + 1, z0 + side + 16);
                // Les ombres : deux cascades au plus, même pour un carreau derrière la caméra.
                if (!p.Far && stream.Distance(p, v.X, v.Z) < profile.Shadows) shadows += 2;
                if (!seen) continue;
                if (p.Far) far++;
                else near++;
                triangles += s.Triangles;
                vertices += s.Vertices;
            }
            _output.WriteLine($"{v.Name,-10} {near} de près, {far} de loin, {shadows} d'ombre : {near + far + shadows} dessins, {triangles / 1000} k triangles, {vertices / 1000} k sommets");
            most = Math.Max(most, near + far + shadows);
            mostTriangles = Math.Max(mostTriangles, triangles);
        }
        Assert.InRange(most, 10, 50);
        Assert.True(mostTriangles < 330_000, mostTriangles.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>Le cube est-il dans le champ (60 degrés de haut, 1 138 × 739) ? Écarté seulement s'il est tout entier derrière un des plans, comme Unity.</summary>
    private static bool Seen((double X, double Y, double Z) eye, (double X, double Y, double Z) at, double x0, double y0, double z0, double x1, double y1, double z1)
    {
        double fx = at.X - eye.X, fy = at.Y - eye.Y, fz = at.Z - eye.Z, l = Math.Sqrt(fx * fx + fy * fy + fz * fz);
        (fx, fy, fz) = (fx / l, fy / l, fz / l);
        double h = Math.Sqrt(fx * fx + fz * fz);
        (double X, double Y, double Z) right = (fz / h, 0, -fx / h), up = (-fx * fy / h, h, -fz * fy / h);
        double ty = Math.Tan(Math.PI / 6), tx = ty * 1138 / 739;
        int[] outside = new int[5];
        for (int k = 0; k < 8; k++)
        {
            double dx = ((k & 1) == 0 ? x0 : x1) - eye.X, dy = ((k & 2) == 0 ? y0 : y1) - eye.Y, dz = ((k & 4) == 0 ? z0 : z1) - eye.Z;
            double d = dx * fx + dy * fy + dz * fz, r = dx * right.X + dz * right.Z, u = dx * up.X + dy * up.Y + dz * up.Z;
            if (d < 0) outside[0]++;
            if (r > d * tx) outside[1]++;
            if (-r > d * tx) outside[2]++;
            if (u > d * ty) outside[3]++;
            if (-u > d * ty) outside[4]++;
        }
        return outside.All(n => n < 8);
    }

    [Fact]
    public void En_marchant_rien_ne_disparait_avant_son_remplacant()
    {
        var (_, _, country, _) = Vallons.Value;
        CountryProfile profile = CountryProfile.For(DeviceTier.Modest)!;
        var stream = new CountryStream(country.OriginX, country.OriginZ, country.Columns, country.Rows, profile);
        for (int step = 0; step < 900; step++)
        {
            double x = -300 + step * 2.0, z = 40 + 60 * Math.Sin(step / 60.0);
            if (step % 2 == 0 && stream.Next(x, z) is CountryStream.Piece p) stream.Complete(p);
            if (stream.Left(x, z) is CountryStream.Piece left) stream.Forget(left);
            double relay = stream.RelayAt(x, z);
            Assert.InRange(relay, 0, profile.Relay);
            // Dans le cercle du relais, tous les carreaux proches sont là.
            for (int c = 0; c < country.Columns; c++)
                for (int r = 0; r < country.Rows; r++)
                {
                    var near = new CountryStream.Piece(false, c, r);
                    if (stream.Distance(near, x, z) < relay - 1e-9) Assert.Contains(near, stream.Built);
                }
            if (step > 200) Assert.True(stream.Built.Count < 75, stream.Built.Count.ToString(CultureInfo.InvariantCulture));
        }
    }

    // --- Unity ----------------------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Le_jeu_montre_la_campagne_et_l_emporte_construit()
    {
        string view = Script("CountryView.cs"), cells = Script("CellStreamView.cs");
        Assert.Contains("CountryView.Frame(camera, _player.transform.position);", Script("ArenaView.cs"), StringComparison.Ordinal);
        Assert.Contains("CountryView.Use(_current._whole, _current._relief, _current._hole, zoneForest);", cells, StringComparison.Ordinal);
        Assert.Contains("CountryView.Hide();", cells, StringComparison.Ordinal);
        Assert.Contains("(CampagneName, campagne)", Script("EdsBuildShaders.cs", "Editor"), StringComparison.Ordinal);
        Assert.Contains("Shader \"" + CountryProfile.ShaderName + "\"", Script("Campagne.shader"), StringComparison.Ordinal);
        Assert.Contains(CountryProfile.ShaderName, EssaiManifest.GameShaders);
        Assert.Contains(CountryProfile.ShaderName, WinterLook.SkippedShaders);   // elle porte sa neige elle-même
        Assert.DoesNotContain("Collider", view, StringComparison.Ordinal);       // un décor que l'on traverse
        // Le calcul est sur un fil à part, lancé hors de ce qui tourne à chaque image : rien ne s'y alloue tant qu'aucun morceau ne manque.
        string start = view[view.IndexOf("private static void Start(", StringComparison.Ordinal)..view.IndexOf("private static void Launch(", StringComparison.Ordinal)];
        Assert.DoesNotContain("=>", start, StringComparison.Ordinal);
        Assert.DoesNotContain("new ", start, StringComparison.Ordinal);
        Assert.Contains("_building = Task.Run(", view, StringComparison.Ordinal);
        // La même disposition des sommets des deux côtés, dans l'ordre du CountryVertex.
        Assert.Matches(new Regex(@"Position, VertexAttributeFormat\.Float32, 3.*Normal, VertexAttributeFormat\.SNorm8, 4.*Color, VertexAttributeFormat\.UNorm8, 4.*TexCoord0, VertexAttributeFormat\.Float16, 4.*TexCoord1, VertexAttributeFormat\.Float16, 4", RegexOptions.Singleline), view);
        string shader = Script("Campagne.shader");
        foreach (string light in new[] { "UniversalForward", "ShadowCaster", "DepthOnly", "DepthNormals" }) Assert.Contains("\"LightMode\" = \"" + light + "\"", shader, StringComparison.Ordinal);
        Assert.Contains("#include \"NeigeRouge.hlsl\"", shader, StringComparison.Ordinal);
    }

    /// <summary>Relecture indépendante de la PR #449.</summary>
    [Fact]
    public void Rien_a_l_abri_ni_apres_coup_et_les_teintes_se_fondent()
    {
        string view = Script("CountryView.cs"), cells = Script("CellStreamView.cs"), leaves = Script("Feuillage.shader"), spaces = Script("SpaceView.cs");
        string Part(string from, string to) => view[view.IndexOf(from, StringComparison.Ordinal)..view.IndexOf(to, StringComparison.Ordinal)];
        // Une porte passée avant la fin du calcul : la racine n'existe pas encore, l'abri est retenu quand même.
        Assert.Contains("_hidden = true;", Part("internal static void Hide()", "private static void Drop()"), StringComparison.Ordinal);
        Assert.Contains("if (_hidden) return;", Part("internal static void Frame(", "private static bool Begun()"), StringComparison.Ordinal);
        Assert.Contains("_hidden) return false;", Part("internal static bool Settle(", "private static void Recount()"), StringComparison.Ordinal);
        // Un morceau vide d'après une fenêtre quittée n'est pas tenu pour fini.
        string built = Part("private static void Built()", "private static Shown Make()");
        Assert.InRange(built.IndexOf("if (!full && _pieceForest != null && _pieceForest != _window) return;", StringComparison.Ordinal), 0, built.IndexOf("_stream.Complete(_piece);", StringComparison.Ordinal));
        // Le calcul part avant les cases ; les collines se posent derrière l'écran titre ; un échec rend leurs arbres simples aux cases.
        Assert.InRange(cells.IndexOf("CountryView.Prepare(map.Whole, relief);", StringComparison.Ordinal), 0, cells.IndexOf("CountryView.Use(", StringComparison.Ordinal));
        Assert.Contains("pending |= CountryView.Settle(eye,", Script("EdsGame.Arrival.cs"), StringComparison.Ordinal);
        Assert.Contains("_ready = false;", Part("private static bool Begun()", "// --- Morceaux -"), StringComparison.Ordinal);
        // Chaque saison garde sa teinte pendant le fondu, sur la copie transparente aussi.
        Assert.Contains("SAMPLE_TEXTURE2D(_PrevMap, sampler_BaseMap, uv) * _PrevColor;", leaves, StringComparison.Ordinal);
        Assert.DoesNotContain("Leaf(input.uv) * _BaseColor", leaves, StringComparison.Ordinal);
        Assert.Contains("copy.SetColor(PrevColorId, solid.GetColor(PrevColorId));", spaces, StringComparison.Ordinal);
    }
}
