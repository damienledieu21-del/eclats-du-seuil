using System.Text.Json;
using EdS.Data.Saves;
using EdS.Data.Stalls;
using EdS.Runtime;
using EdS.Tools.Stalls;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.24.6e (essai du 22 décembre 2026 : « leurs étals sont nus ») : ce que montrent les étals d'artisan. Chaque pièce vendable des sept échoppes a
/// son dessin ; la table montre les vraies quantités et se vide ; tout tient à sa place ; aucune face à l'envers ; budgets par machine.
/// </summary>
[Trait("Category", "World")]
public class V3246eEtalsTests
{
    private static readonly StallBudget Full = StallBudget.For(DeviceTier.Full), Modest = StallBudget.For(DeviceTier.Modest), Phone = StallBudget.For(DeviceTier.Phone);

    private static IReadOnlyList<StallSheet.Shop> Shops => StallSheet.Shops(DataDirectory);

    private static string Root => Lot93UnityPackageTests.Root;

    private static SavedStallSlot Slot(string item, int count, ItemQuality quality = ItemQuality.Normal, bool signed = false, long fresh = -1) =>
        new(item, quality, signed, count, fresh);

    [Fact]
    public void Chaque_objet_vendable_des_sept_echoppes_a_son_dessin()
    {
        Assert.Equal(7, Shops.Count);
        var sold = Shops.SelectMany(s => s.Goods).ToList();
        Assert.Equal(66, sold.Count);
        foreach (string item in sold) Assert.True(StallLooks.Has(item), item + " : aucun dessin sur l'étal (StallLooks.Goods)");
        // Rien d'inutile dans la table, et chaque sorte d'objet se reconnaît : pas deux fois la même forme.
        Assert.Equal(sold.OrderBy(i => i, StringComparer.Ordinal), StallLooks.Goods.Select(g => g.Item).OrderBy(i => i, StringComparer.Ordinal));
        Assert.Equal(StallLooks.Goods.Count, StallLooks.Goods.Select(g => g.Shape).Distinct().Count());
        Assert.DoesNotContain(StallLooks.Goods, g => g.Shape == StallShape.Parcel);
        // Un objet ajouté un jour sans dessin reste visible : un paquet ficelé.
        Assert.False(StallLooks.Has("item.inconnu"));
        Assert.Equal(StallShape.Parcel, StallLooks.Of("item.inconnu").Shape);
        Assert.Equal(StallShape.Parcel, Assert.Single(StallLooks.Pieces(new[] { Slot("item.inconnu", 1) }, Full, 99)).Shape);
    }

    [Fact]
    public void Les_modeles_montres_existent_et_sont_au_catalogue()
    {
        var codes = StallLooks.Goods.Where(g => g.Model != null).Select(g => g.Model!)
            .Concat(Shops.SelectMany(s => StallLooks.Props(s.Profession, true)).Where(p => p.Model != null).Select(p => p.Model!)).ToHashSet();
        foreach (ItemQuality q in Enum.GetValues<ItemQuality>())
            foreach (string item in Shops[0].Goods)
                if (StallLooks.ModelOf(Slot(item, 1, q, true)) is string code) codes.Add(code);
        foreach (string code in codes)
        {
            LotCModel model = Assert.IsType<LotCModel>(LotCModels.Find(code));
            Assert.True(model.Linked, code + " : en attente, donc absent du catalogue de Unity");
            Assert.True(File.Exists(Path.Combine(Root, "unity", "Assets", "EdS", "Modeles", "LotC", model.Category, code, code + ".fbx")), code);
        }
        // Une pâtisserie de concours suit sa réussite, comme partout dans le jeu.
        Assert.Equal("FIR01_N1", StallLooks.ModelOf(Slot("item.couronne_des_moissons", 1, ItemQuality.Normal, true)));
        Assert.Equal("FIR01_N3", StallLooks.ModelOf(Slot("item.couronne_des_moissons", 1, ItemQuality.Masterwork, true)));
        Assert.Null(StallLooks.ModelOf(Slot("item.gardon", 1)));
    }

    [Fact]
    public void L_image_des_etals_et_sa_table_disent_la_meme_chose()
    {
        JsonElement json = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "scripts", "atelier", "etals", "cases.json"))).RootElement;
        Assert.Equal(StallAtlas.Size, json.GetProperty("taille").GetInt32());
        var cells = json.GetProperty("cases").EnumerateObject().ToDictionary(c => c.Name, c => c.Value.EnumerateArray().Select(v => v.GetDouble()).ToArray());
        Assert.Equal(cells.Keys.OrderBy(k => k, StringComparer.Ordinal), StallAtlas.All.Select(c => c.Name).OrderBy(k => k, StringComparer.Ordinal));
        foreach (StallCell c in StallAtlas.All)
        {
            Assert.Equal(cells[c.Name], new[] { c.X, c.Y, c.W, c.H, c.MetersU, c.MetersV });
            Assert.True(c.X >= 0 && c.Y >= 0 && c.X + c.W <= StallAtlas.Size && c.Y + c.H <= StallAtlas.Size, c.Name);
            foreach (StallCell o in StallAtlas.All)
                Assert.True(o.Name == c.Name || o.X >= c.X + c.W || c.X >= o.X + o.W || o.Y >= c.Y + c.H || c.Y >= o.Y + o.H, c.Name + " recouvre " + o.Name);
        }
        byte[] image = File.ReadAllBytes(Path.Combine(Root, "unity", "Assets", "EdS", "Interface", "Resources", StallAtlas.Resource.Replace('/', Path.DirectorySeparatorChar) + ".jpg"));
        Assert.InRange(image.Length, 100_000, 3_000_000);
        // Une pancarte, une bâche et une nappe par métier ; l'état à louer et l'ardoise de l'étal vide.
        foreach (StallSheet.Shop s in Shops)
            foreach (string cell in new[] { "enseigne_", "toile_", "nappe_" }) Assert.True(StallAtlas.Has(cell + s.Profession), cell + s.Profession);
        foreach (string cell in new[] { "enseigne_a_louer", "toile_nue", "ardoise", "ruban" }) Assert.True(StallAtlas.Has(cell), cell);
        Assert.Throws<ArgumentException>(() => StallAtlas.Cell("inconnue"));
    }

    /// <summary>Chaque triangle regarde du côté de ses normales (ni face noire ni trou ; 2 % de tolérance : les pointes très fines), coordonnées valides.</summary>
    private static void Sound(StallMesh m, string what)
    {
        Assert.False(m.Empty, what + " : vide");
        Assert.Equal(m.Points.Count, m.Normals.Count);
        Assert.Equal(m.Points.Count, m.Uvs.Count);
        foreach (StallMesh.P p in m.Points) Assert.True(double.IsFinite(p.X + p.Y + p.Z), what);
        foreach (StallMesh.P n in m.Normals) Assert.InRange(n.Length, 0.999, 1.001);
        foreach ((double u, double v) in m.Uvs) Assert.True(u >= 0 && u <= 1 && v >= 0 && v <= 1, what);
        int against = 0;
        for (int i = 0; i < m.Triangles.Count; i += 3)
        {
            int a = m.Triangles[i], b = m.Triangles[i + 1], c = m.Triangles[i + 2];
            StallMesh.P n = StallMesh.P.Cross(m.Points[b] - m.Points[a], m.Points[c] - m.Points[a]);
            if (StallMesh.P.Dot(n, m.Normals[a] + m.Normals[b] + m.Normals[c]) <= 0) against++;
        }
        Assert.True(against <= m.TriangleCount / 50, $"{what} : {against} faces à l'envers sur {m.TriangleCount}");
    }

    public static IEnumerable<object[]> AllShapes => Enum.GetValues<StallShape>().Select(s => new object[] { s });

    [Theory]
    [MemberData(nameof(AllShapes))]
    public void Chaque_forme_est_saine_posee_et_legere(StallShape shape)
    {
        var m = new StallMesh();
        StallShapes.Draw(m, shape, 3);
        Sound(m, shape.ToString());
        Assert.InRange(m.TriangleCount, 12, 3200);
        double minY = m.Points.Min(p => p.Y), side = Math.Max(m.Points.Max(p => p.X) - m.Points.Min(p => p.X), m.Points.Max(p => p.Z) - m.Points.Min(p => p.Z));
        Assert.InRange(minY, -0.08, shape == StallShape.HerbBunch ? 0.5 : 0.08);
        Assert.InRange(side, 0.35, 1.35);
        // Toujours la même.
        var again = new StallMesh();
        StallShapes.Draw(again, shape, 3);
        Assert.Equal(m.Triangles, again.Triangles);
        Assert.Equal(m.Uvs, again.Uvs);
    }

    [Fact]
    public void Une_boule_regarde_dehors()
    {
        // Le contrôle ci-dessus compare faces et normales ; celui-ci fixe leur sens commun : vers l'extérieur.
        var m = new StallMesh();
        m.Ball("croute", 0, 0, 0, 1, 1, 1);
        m.Lathe("croute", 8, true, (0, -1), (1, -1), (1, 1), (0, 1));
        m.Box("poutre", 0, 0, 0, 1, 1, 1);
        m.Rod("fer", 4, 6, t => new StallMesh.P(t - 0.5, 0, 0), _ => (0.2, 0.2), new StallMesh.P(0, 1, 0));
        m.Ring("fer", 0, 0, 0, 0.001, 0.0005);
        for (int i = 0; i < m.Points.Count; i++)
            if (m.Points[i].Length > 0.05) Assert.True(StallMesh.P.Dot(m.Points[i], m.Normals[i]) > -1e-6, "point " + i);
    }

    [Fact]
    public void La_table_montre_ce_qui_est_en_vente_et_se_vide()
    {
        foreach (StallSheet.Shop s in Shops)
            foreach (string item in s.Goods)
            {
                int before = int.MaxValue;
                for (int count = 12; count >= 1; count--)
                {
                    int shown = StallLooks.Pieces(new[] { Slot(item, count) }, Full, 0).Count(p => p.Item == item);
                    Assert.InRange(shown, 1, Math.Min(count, 5));   // jamais plus de pièces qu'en vente, jamais zéro tant qu'il en reste
                    Assert.True(shown <= before);
                    before = shown;
                }
                Assert.Equal(0, StallLooks.Shown(item, 0, Full));
                Assert.Equal(1, StallLooks.Shown(item, 999, new StallBudget(1, 0, 1, 0)));
            }
        // Un client achète : une pièce de moins ; la case vendue disparaît de la table.
        SavedStallSlot croissants = Slot("item.croissant_au_beurre", 3), bread = Slot("item.pain_de_campagne", 1);
        Assert.Equal(4, StallLooks.Pieces(new[] { croissants, bread }, Full, 99).Count);
        Assert.Equal(3, StallLooks.Pieces(new[] { croissants.WithCount(2), bread }, Full, 99).Count);
        Assert.Equal(2, StallLooks.Pieces(new[] { croissants.WithCount(2) }, Full, 99).Count);
        Assert.Empty(StallLooks.Pieces(Array.Empty<SavedStallSlot>(), Full, 99));
    }

    [Fact]
    public void Chaque_piece_tient_dans_sa_case_sur_la_table()
    {
        // Le plus haut palier du catalogue tient sur la table.
        JsonElement stalls = JsonDocument.Parse(File.ReadAllText(Path.Combine(DataDirectory, "world", "stalls.json"))).RootElement.GetProperty("data").GetProperty("stalls");
        foreach (JsonElement s in stalls.EnumerateArray())
            foreach (JsonElement t in s.GetProperty("tiers").EnumerateArray())
                if (t.TryGetProperty("slots", out JsonElement slots)) Assert.InRange(slots.GetInt32(), 1, StallLooks.Columns * StallLooks.Rows);
        for (int i = 0; i < 12; i++)
            for (int j = 0; j < i; j++)
            {
                (double ax, _, double az) = StallLooks.SlotAt(i);
                (double bx, _, double bz) = StallLooks.SlotAt(j);
                Assert.True(Math.Abs(ax - bx) >= StallLooks.SlotWidth - 1e-9 || Math.Abs(az - bz) >= StallLooks.SlotDepth - 1e-9);
            }
        foreach (StallGoodLook g in StallLooks.Goods)
            for (int slot = 0; slot < 12; slot++)
            {
                var full = Enumerable.Range(0, slot + 1).Select(_ => Slot(g.Item, 99)).ToList();
                (double x, double y, double z) = StallLooks.SlotAt(slot);
                foreach (StallPiece p in StallLooks.Pieces(full, Full, 0).Where(p => p.Slot == slot))
                {
                    Assert.True(Math.Abs(p.X - x) + g.Width / 2 <= StallLooks.SlotWidth / 2 + 0.005, $"{g.Item} déborde de sa case en largeur");
                    Assert.True(Math.Abs(p.Z - z) + g.Depth / 2 <= StallLooks.SlotDepth / 2 + 0.03, $"{g.Item} déborde de sa case en profondeur");
                    Assert.InRange(p.Y, y - 1e-9, y + 0.62);   // sous la pancarte (1,79 m)
                    Assert.InRange(Math.Abs(p.X), 0, 1.31);
                    Assert.InRange(p.Z, -0.56, 0.56);
                }
            }
        Assert.Throws<ArgumentOutOfRangeException>(() => StallLooks.SlotAt(12));
        // Au-delà des douze cases (jamais aujourd'hui) : rien ne sort de la table.
        Assert.All(StallLooks.Pieces(Enumerable.Range(0, 16).Select(_ => Slot("item.gardon", 1)).ToList(), Full, 0), p => Assert.InRange(p.Slot, 0, 11));
    }

    [Fact]
    public void Poisson_du_jour_et_piece_de_qualite_se_voient()
    {
        Assert.Contains(StallLooks.Pieces(new[] { Slot("item.gardon", 2, fresh: 14) }, Full, 0), p => p.Shape == StallShape.Sprig);
        Assert.DoesNotContain(StallLooks.Pieces(new[] { Slot("item.gardon", 2) }, Full, 0), p => p.Shape == StallShape.Sprig);
        Assert.Contains(StallLooks.Pieces(new[] { Slot("item.serpe", 1, ItemQuality.Superior) }, Full, 0), p => p.Shape == StallShape.FineTag);
        Assert.DoesNotContain(StallLooks.Pieces(new[] { Slot("item.serpe", 1) }, Full, 0), p => p.Shape == StallShape.FineTag);
    }

    [Fact]
    public void Chaque_metier_a_ses_outils_et_l_etal_vide_se_voit()
    {
        var looks = new HashSet<string>();
        foreach (StallSheet.Shop s in Shops)
        {
            IReadOnlyList<StallPiece> tools = StallLooks.Props(s.Profession, false), empty = StallLooks.Props(s.Profession, true);
            Assert.InRange(tools.Count, 2, 4);   // sobre
            Assert.True(looks.Add(string.Join(",", tools.Select(t => t.Shape))), s.Id + " : même décor qu'un autre métier");
            Assert.DoesNotContain(tools, t => t.Shape is StallShape.Slate or StallShape.EmptyCrate);
            Assert.Single(empty, t => t.Shape == StallShape.Slate);
            Assert.Equal(2, empty.Count(t => t.Shape == StallShape.EmptyCrate));
            // Les outils de la table restent dans leur coin ; le décor posé au sol, tout contre l'étal, jamais devant (les clients).
            foreach (StallPiece t in tools)
            {
                if (t.Y > 0.5) Assert.InRange(t.Z, -0.6, 0.65);
                else Assert.InRange(Math.Abs(t.X), 1.4, 2.1);
                Assert.True(t.Z + t.Width / 2 < 1.2, s.Id);
            }
        }
    }

    [Fact]
    public void Le_decor_ne_touche_ni_personnage_ni_batiment()
    {
        foreach (ArtisanStall s in EchoppesTestData.Book.Value.Stalls)
        {
            double fx = s.Facing.X.Raw / 10000.0, fz = s.Facing.Z.Raw / 10000.0;
            foreach (StallPiece t in StallLooks.Props(s.Profession, true).Where(p => p.Y < 0.5))
            {
                // Du repère de l'étal au monde : z vers les clients, x à droite du marchand.
                (double X, double Z) at = (s.At.X.Raw / 10000.0 + t.X * fz + t.Z * fx, s.At.Z.Raw / 10000.0 - t.X * fx + t.Z * fz);
                Assert.All(EchoppesTestData.NpcPlaces(), n => Assert.True(EchoppesTestData.Distance(at, (n.X, n.Z)) > 0.35 + t.Width / 2, s.Id + " : " + n.Npc + " dans le décor"));
                Assert.True(EchoppesTestData.ObstacleDistance(at) > t.Width / 2, s.Id + " : décor dans un obstacle");
            }
        }
    }

    [Fact]
    public void Charpente_bache_et_pancarte_de_chaque_etat()
    {
        static bool Uses(StallMesh m, string cell)
        {
            StallCell c = StallAtlas.Cell(cell);
            return m.Uvs.Any(t => t.U * StallAtlas.Size > c.X && t.U * StallAtlas.Size < c.X + c.W && (1 - t.V) * StallAtlas.Size > c.Y && (1 - t.V) * StallAtlas.Size < c.Y + c.H);
        }
        foreach (string trade in Shops.Select(s => s.Profession).Append("metier_inconnu"))
        {
            string known = trade == "metier_inconnu" ? "cuisine" : trade;
            StallMesh free = StallBuild.Frame(trade, false, false), rented = StallBuild.Frame(trade, true, false), master = StallBuild.Frame(trade, true, true);
            foreach ((StallMesh m, string what) in new[] { (free, "à louer"), (rented, "louée"), (master, "maître"), (StallBuild.Roof(trade, true), "bâche"), (StallBuild.Roof(trade, false), "toile nue"), (StallBuild.Glass(), "vitres") })
            {
                Sound(m, trade + " : " + what);
                Assert.InRange(m.TriangleCount, 12, 6000);
                Assert.True(m.Points.All(p => Math.Abs(p.X) < 1.6 && Math.Abs(p.Z) < 1.1 && p.Y > -0.01 && p.Y < 2.9), trade + " : " + what + " sort de sa place");
            }
            Assert.True(Uses(free, "enseigne_a_louer") && Uses(free, "enseigne_" + known) && !Uses(free, "nappe_" + known), "à louer : " + trade);
            Assert.True(!Uses(rented, "enseigne_a_louer") && Uses(rented, "enseigne_" + known) && Uses(rented, "nappe_" + known), "louée : " + trade);
            Assert.True(Uses(master, "ruban") && Uses(master, "or") && !Uses(rented, "ruban") && !Uses(rented, "or"), "maître : " + trade);
        }
        // Un étal à louer ne se dore pas.
        Assert.Equal(StallBuild.Frame("forge", false, false).TriangleCount, StallBuild.Frame("forge", false, true).TriangleCount);
    }

    [Fact]
    public void Budgets_par_machine()
    {
        Assert.True(Phone.Pieces <= Modest.Pieces && Modest.Pieces <= Full.Pieces);
        Assert.True(Phone.Models <= Modest.Models && Modest.Models <= Full.Models);
        Assert.Equal((0, 0), (Phone.Models, Phone.Lights));
        foreach (StallBudget budget in new[] { Full, Modest, Phone })
            foreach (StallSheet.Shop s in Shops)
            {
                IReadOnlyList<StallPiece> tools = StallLooks.Afford(StallLooks.Props(s.Profession, false), budget.Models, out int left);
                Assert.Equal(StallLooks.Props(s.Profession, false).Count, tools.Count);
                IReadOnlyList<StallPiece> pieces = StallLooks.Pieces(StallSheet.Stock(s, 12), budget, left);
                Assert.True(tools.Concat(pieces).Count(p => p.Model != null) <= budget.Models, s.Id);
                // La quantité montrée ne dépend pas des modèles ; une case ne mêle pas modèle et forme.
                Assert.Equal(StallLooks.Pieces(StallSheet.Stock(s, 12), budget, 0).Count, pieces.Count);
                Assert.All(pieces.GroupBy(p => p.Slot), g => Assert.Single(g.Select(p => p.Model).Distinct()));
                // Au pire (aucun modèle, étal plein) : les formes restent légères, et plus encore sur téléphone.
                int triangles = StallBuild.Shapes(tools.Concat(StallLooks.Pieces(StallSheet.Stock(s, 12), budget, 0))).TriangleCount;
                Assert.InRange(triangles, 500, budget.Pieces == Phone.Pieces ? 16_000 : 32_000);
            }
    }

    [Fact]
    public void Dorure_du_maitre_comme_le_titre()
    {
        StallsBook book = EchoppesTestData.Book.Value;
        SavedStalls State(int late) => new(Array.Empty<SavedMade>(), book.Stalls.Select((s, i) =>
            new SavedStall(s.Id, s.Tiers[^1].Floor - (i == late ? 1 : 0), Array.Empty<SavedStallSlot>(), 0, 0, 0, 0, 0, false)));
        Assert.True(StallLooks.Master(book, State(-1)));
        for (int i = 0; i < 7; i++) Assert.False(StallLooks.Master(book, State(i)));
        Assert.False(StallLooks.Master(book, SavedStalls.Empty));
        Assert.False(StallLooks.Master(null, null));
    }

    [Fact]
    public void Unity_montre_les_etals_sans_rien_refaire_pour_rien()
    {
        string game = File.ReadAllText(Path.Combine(Root, "unity", "Assets", "EdS", "Game", "EdsGame.cs")), view = File.ReadAllText(Path.Combine(Root, "unity", "Assets", "EdS", "Game", "StallView.Etals.cs"));
        Assert.Contains("CellStreamView.CurrentRoot, _stall?.SnowRoot);", game, StringComparison.Ordinal);   // la neige sur les bâches
        Assert.Contains("ReferenceEquals(_keyState, a.World.StallsState)", view, StringComparison.Ordinal);
        Assert.Contains("if (Refresh(s)) break;", view, StringComparison.Ordinal);
        Assert.Contains("StallLooks.Master(a.StallsBook, a.World.StallsState)", view, StringComparison.Ordinal);
        Assert.DoesNotContain("CreatePrimitive", view, StringComparison.Ordinal);
    }

    [Fact]
    public void Outil_de_la_planche()
    {
        string path = Path.Combine(Path.GetTempPath(), "etals_" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            Assert.Equal(0, StallSheet.Run(new[] { path, "--data", DataDirectory, "--classe", "telephone" }, TextWriter.Null, TextWriter.Null));
            JsonElement scenes = JsonDocument.Parse(File.ReadAllText(path)).RootElement.GetProperty("scenes");
            Assert.Equal(7 + 4 + 66, scenes.GetArrayLength());
        }
        finally { File.Delete(path); }
        Assert.Equal(1, StallSheet.Run(Array.Empty<string>(), TextWriter.Null, TextWriter.Null));
        Assert.Equal(1, StallSheet.Run(new[] { "x.json", "--classe", "autre" }, TextWriter.Null, TextWriter.Null));
    }
}
