using System.Text.RegularExpressions;
using EdS.Data.Zones;
using EdS.Domain.Space;
using EdS.Runtime;
using Xunit;

namespace EdS.Data.Tests;

/// <summary>
/// V3.28.1 : objets et ambiance des dessous (formes du code, détails, lueurs, lampes, eaux, anneaux, bruits, photos). Affichage seulement : les places, les tailles
/// utiles et les états du cœur ne changent pas.
/// </summary>
[Trait("Category", "World")]
public sealed class V3281DessousObjetsTests
{
    private static string Root(params string[] path) => Path.Combine(new[] { Lot93UnityPackageTests.Root }.Concat(path).ToArray());

    private static string Game(string file) => File.ReadAllText(Root("unity", "Assets", "EdS", "Game", file));

    private static readonly string[] Looks = { "pointes", "flechettes", "pierres", "gaz", "lames", "maree" };

    private static readonly Lazy<IReadOnlyDictionary<string, DungeonPlan>> Plans = new(() => V16TestData.Interiors.Where(z => z.Underground)
        .Select(z => (z.Id, Plan: DungeonPlan.Of(z, V16TestData.Interiors))).Where(p => p.Plan != null).ToDictionary(p => p.Id, p => p.Plan!));

    public static IEnumerable<object[]> Zones => Plans.Value.Keys.OrderBy(k => k, StringComparer.Ordinal).Select(id => new object[] { id });

    private static (double X0, double Y0, double Z0, double X1, double Y1, double Z1) Bounds(StallMesh m) =>
        (m.Points.Min(p => p.X), m.Points.Min(p => p.Y), m.Points.Min(p => p.Z), m.Points.Max(p => p.X), m.Points.Max(p => p.Y), m.Points.Max(p => p.Z));

    /// <summary>Un maillage sain : nombres finis, normales unitaires du côté où tournent les triangles, une lueur par point.</summary>
    private static void Sound(StallMesh m, string name)
    {
        Assert.False(m.Empty, name);
        Assert.Equal(m.Points.Count, m.Shines.Count);
        Assert.All(m.Points, p => Assert.True(double.IsFinite(p.X + p.Y + p.Z), name));
        Assert.All(m.Uvs, uv => Assert.True(uv.U is >= 0 and <= 1 && uv.V is >= 0 and <= 1, name));
        int wrong = 0;
        for (int i = 0; i < m.Triangles.Count; i += 3)
        {
            StallMesh.P a = m.Points[m.Triangles[i]], b = m.Points[m.Triangles[i + 1]], c = m.Points[m.Triangles[i + 2]], n = StallMesh.P.Cross(b - a, c - a);
            if (n.Length < 1e-12) continue;
            if (StallMesh.P.Dot(n, m.Normals[m.Triangles[i]] + m.Normals[m.Triangles[i + 1]] + m.Normals[m.Triangles[i + 2]]) <= 0) wrong++;
        }
        Assert.True(wrong * 20 <= m.TriangleCount, name + " : " + wrong + " triangles à l'envers sur " + m.TriangleCount);
    }

    // --- Objets dessinés par le code -------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Chaque_marque_des_donjons_a_son_objet_a_sa_place_et_a_sa_taille()
    {
        var marks = new List<(DungeonMarkKind Kind, string Look, bool Armed, bool Noticed, double Radius)>();
        foreach (bool armed in new[] { true, false })
        {
            foreach (string look in Looks)
            {
                marks.Add((DungeonMarkKind.Trap, look, armed, true, 1.6));
                marks.Add((DungeonMarkKind.Lever, look, armed, true, 0));
                marks.Add((DungeonMarkKind.Mechanism, look, armed, true, 0));
            }
            foreach (string look in new[] { "ready", "awake", "resting", "sleeping" }) marks.Add((DungeonMarkKind.Seal, look, armed, true, 1.6));
            foreach (string look in new[] { "ready", "running", "other", "sleeping" }) marks.Add((DungeonMarkKind.HeroicStone, look, armed, true, 0.6));
        }
        foreach (var (kind, look, armed, noticed, radius) in marks)
        {
            string name = kind + "/" + look + "/" + armed;
            IReadOnlyList<DungeonPiece> pieces = DungeonShapes.Mark(kind, look, armed, noticed, radius);
            Assert.NotEmpty(pieces);
            Assert.True(pieces.Sum(p => p.Mesh.TriangleCount) <= 2500, name + " : " + pieces.Sum(p => p.Mesh.TriangleCount));
            foreach (DungeonPiece p in pieces) Sound(p.Mesh, name + "/" + p.Name);
            // Au sol, centré, et pas plus large que la zone de danger ou que l'ancienne forme (un quart de marge pour les socles).
            var b = Bounds(pieces[0].Mesh);
            Assert.InRange(b.Y0, -0.01, 0.02);
            (double l, double w, double h) = DungeonLooks.Size(kind, look);
            double reach = kind == DungeonMarkKind.Trap && look is "maree" or "pierres" or "flechettes" ? 1.85 : kind == DungeonMarkKind.Lever ? 0.26 : Math.Max(l, w) * 0.72;
            Assert.True(Math.Max(Math.Max(-b.X0, b.X1), Math.Max(-b.Z0, b.Z1)) <= reach, name + " : " + b);
            if (kind == DungeonMarkKind.Lever) Assert.Equal(h, pieces.Max(p => p.Y + Bounds(p.Mesh).Y1), 2);
        }
        Assert.Empty(DungeonShapes.Mark(DungeonMarkKind.Mechanism, "pointes", true, false, 0));   // comme avant : on ne le voit qu'une fois le piège remarqué
    }

    [Fact]
    public void Un_piege_pas_remarque_reste_un_detail_discret_mais_visible()
    {
        foreach (string look in Looks)
        {
            IReadOnlyList<DungeonPiece> hint = DungeonShapes.Mark(DungeonMarkKind.Trap, look, true, false, 1.6);
            DungeonPiece only = Assert.Single(hint);
            Sound(only.Mesh, look);
            var b = Bounds(only.Mesh);
            Assert.True(b.Y1 <= 0.09, look + " : trop haut pour un détail (" + b.Y1 + ")");
            double wide = Math.Max(b.X1 - b.X0, b.Z1 - b.Z0);
            Assert.InRange(wide, 0.13, 0.85);
            Assert.False(only.Glow);
            Assert.All(only.Mesh.Shines, s => Assert.Equal(0, s));   // rien ne luit : il faut regarder
            // Remarqué, il est bien plus grand.
            Assert.True(DungeonShapes.Mark(DungeonMarkKind.Trap, look, true, true, 1.6).Sum(p => p.Mesh.TriangleCount) > only.Mesh.TriangleCount, look);
        }
    }

    [Fact]
    public void Ce_qui_doit_bouger_a_sa_piece()
    {
        DungeonMotion[] Of(DungeonMarkKind kind, string look, bool armed = true) => DungeonShapes.Mark(kind, look, armed, true, 1).Select(p => p.Motion).Where(m => m != DungeonMotion.None).ToArray();
        Assert.Equal(new[] { DungeonMotion.Lever }, Of(DungeonMarkKind.Lever, "gaz"));
        Assert.Equal(new[] { DungeonMotion.Spikes }, Of(DungeonMarkKind.Trap, "pointes"));
        Assert.Equal(new[] { DungeonMotion.Blades }, Of(DungeonMarkKind.Trap, "lames"));
        Assert.Equal(new[] { DungeonMotion.Cog }, Of(DungeonMarkKind.Mechanism, "gaz"));
        Assert.Equal(new[] { DungeonMotion.Float }, Of(DungeonMarkKind.Seal, "ready"));
        Assert.Empty(Of(DungeonMarkKind.Seal, "sleeping", false));
        // Pointes : affleurent armées, sous la dalle désarmées, dehors au coup.
        double Tip(bool armed) { DungeonPiece p = DungeonShapes.Mark(DungeonMarkKind.Trap, "pointes", armed, true, 1).Single(q => q.Motion == DungeonMotion.Spikes); return p.Y + Bounds(p.Mesh).Y1; }
        double slab = DungeonLooks.Size(DungeonMarkKind.Trap, "pointes").Height;
        Assert.InRange(Tip(true) - slab, 0.03, 0.12);
        Assert.True(Tip(false) < slab);
        string view = Game("DungeonView.cs");
        foreach (string motion in new[] { "Lever", "Spikes", "Blades", "Cog", "Float" }) Assert.Contains("case DungeonMotion." + motion, view);
        Assert.DoesNotContain("CreatePrimitive", view);
        // Revue Codex de la PR #447 : des marques n'ont aucune pièce mobile (piège pas remarqué, gaz, sceau éteint) ; Move s'arrête avant de les lire.
        Assert.DoesNotContain(DungeonShapes.Mark(DungeonMarkKind.Trap, "pointes", true, false, 1), p => p.Motion != DungeonMotion.None);
        Assert.Empty(Of(DungeonMarkKind.Trap, "gaz"));
        string move = view.Substring(view.IndexOf("private void Move(", System.StringComparison.Ordinal));
        Assert.InRange(move.IndexOf("if (s.Moving == null) return;", System.StringComparison.Ordinal), 0, move.IndexOf("s.Moving.Count", System.StringComparison.Ordinal));
        Assert.Contains("combat.Announced()", view);   // les pointes jaillissent à l'impact annoncé par le moteur, jamais à un autre moment
    }

    [Fact]
    public void Enigmes_et_tresors_gardent_leurs_tailles()
    {
        foreach (string look in new[] { "leviers", "plaques", "pierres", "cloches", "braseros", "symboles", "phrase" })
            foreach (bool on in new[] { true, false })
                for (int rune = 0; rune < DungeonShapes.RuneCount; rune++)
                {
                    IReadOnlyList<DungeonPiece> pieces = DungeonShapes.Puzzle(look, on, rune);
                    Assert.NotEmpty(pieces);
                    foreach (DungeonPiece p in pieces) Sound(p.Mesh, look);
                    (double l, _, double h) = ExplorationLooks.Size(ExplorationMarkKind.PuzzleElement, look);
                    double top = pieces.Max(p => p.Y + Bounds(p.Mesh).Y1);
                    Assert.InRange(top, h * 0.95, h + 0.26);
                    if (look == "plaques") Assert.InRange(pieces.Max(p => Bounds(p.Mesh).X1), l / 2 - 0.02, l / 2 + 0.02);
                }
        Assert.Empty(DungeonShapes.Puzzle("inconnu", true, 0));
        Assert.Equal(2, DungeonShapes.Puzzle("plaques", true, 0).Count(p => p.Motion == DungeonMotion.Sink));   // la dalle et sa rune s'enfoncent ensemble
        foreach (string look in new[] { "coffre", "reliquaire", "urne", "sac", "bourse", "cache" })
            foreach (bool open in new[] { true, false })
            {
                StallMesh m = Assert.Single(DungeonShapes.Treasure(look, open)).Mesh;
                Sound(m, look);
                (double l, _, double h) = ExplorationLooks.Size(ExplorationMarkKind.Treasure, look);
                var b = Bounds(m);
                Assert.InRange(b.X1 - b.X0, l * 0.75, l * (look == "cache" && open ? 1.7 : 1.1));
                if (!open && look != "cache") Assert.InRange(b.Y1, h * 0.9, h * 1.1);
            }
    }

    [Fact]
    public void La_matiere_d_un_point_est_celle_de_sa_case()
    {
        foreach (StallCell c in StallAtlas.All)
        {
            (double u, double v) = StallAtlas.Uv(c, 0.5, 0.5);
            Assert.Equal(PropMatter.OfCell(c.Name), PropMatter.At(u, v));
        }
        Assert.Equal((1.0, 0.0), (PropMatter.OfCell("poutre").Wood, PropMatter.OfCell("poutre").Metal));
        Assert.True(PropMatter.OfCell("fer").Metal > 0.5 && PropMatter.OfCell("verre_vert").Relief == 0);
        // Chaque réglage est celui d'un modèle livré.
        string[] kits = { "Grotte", "Mines", "Crypte", "Egouts", "Galeries", "Noyees" };
        Assert.All(PropMatter.Tuned, m => Assert.True(kits.Any(k => File.Exists(Root("unity", "Assets", "EdS", "Modeles", "Resources", k, m + ".fbx")))
            || File.Exists(Root("unity", "Assets", "EdS", "Modeles", "LotC", "08_Recoltes", m, m + ".fbx")), m));   // V3.28.2 : et les récoltes du lot C
    }

    // --- Détails ---------------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Chaque_detail_tient_dans_son_gabarit()
    {
        foreach (DungeonDetail kind in Enum.GetValues<DungeonDetail>())
            for (int variant = 0; variant < 24; variant++)
            {
                var m = new StallMesh();
                DungeonDetails.Draw(m, kind, variant);
                Sound(m, kind + " " + variant);
                (double half, double depth, double height) = DungeonDetails.Size(kind);
                var b = Bounds(m);
                Assert.True(b.Y1 <= height && b.Y0 >= -0.07, $"{kind} {variant} : hauteur {b.Y0:0.00} à {b.Y1:0.00} pour {height}");
                Assert.True(Math.Max(-b.X0, b.X1) <= half + 0.03, $"{kind} {variant} : largeur {b.X0:0.00} à {b.X1:0.00} pour ±{half}");
                Assert.True(b.Z0 >= -0.06 && b.Z1 <= depth + 0.03, $"{kind} {variant} : profondeur {b.Z0:0.00} à {b.Z1:0.00} pour {depth}");
                Assert.True(m.TriangleCount <= 2300, kind + " : " + m.TriangleCount);
                // Au-dessus de la cheville, rien ne sort de la bande où aucun centre de personnage ne va.
                if (kind != DungeonDetail.Cobweb) Assert.All(m.Points.Where(p => p.Y > DungeonDetails.Ankle), p => Assert.True(p.Z <= DungeonDetails.Band, $"{kind} {variant} : {p.Y:0.00} m de haut à {p.Z:0.00} m du mur"));
            }
    }

    [Theory]
    [MemberData(nameof(Zones))]
    public void Les_details_ne_mordent_jamais_sur_ce_qui_se_marche(string id)
    {
        DungeonPlan plan = Plans.Value[id];
        double radius = ZoneValidator.CharacterRadius.Raw / 10000.0;
        Assert.True(DungeonDetails.Band <= radius);
        var keep = plan.Places.Select(p => (p.CenterX, p.CenterZ)).ToList();
        IReadOnlyList<PlacedDetail> placed = DungeonDetails.Place(plan, keep, 1);
        Assert.InRange(placed.Count, 25, DungeonDetails.MaxDetails + 4);
        Assert.Equal(placed, DungeonDetails.Place(plan, keep, 1));   // toujours les mêmes
        Assert.True(DungeonDetails.Place(plan, keep, 0.3).Count < placed.Count);
        Assert.Empty(DungeonDetails.Place(plan, keep, 0));
        foreach (PlacedDetail d in placed)
        {
            Assert.All(plan.Doors, door => Assert.True(Far(door.X, door.Z, d.X, d.Z) >= DungeonDetails.DoorClear));
            Assert.All(keep, k => Assert.True(Far(k.CenterX, k.CenterZ, d.X, d.Z) >= DungeonDetails.OtherClear));
            if (d.Kind == DungeonDetail.Cobweb) continue;
            var m = new StallMesh();
            m.Push(d.X, 0, d.Z, d.Yaw);
            DungeonDetails.Draw(m, d.Kind, d.Variant);
            m.Pop();
            foreach (StallMesh.P p in m.Points)
            {
                double rock = plan.Rock(p.X, p.Z);   // négatif : à cette distance de la paroi la plus proche
                Assert.True(rock <= 0.1, $"{d.Kind} dans la roche de {id}");
                if (p.Y > DungeonDetails.Ankle) Assert.True(rock >= -radius, $"{id} : {d.Kind} barre le passage à {-rock:0.00} m du mur");
            }
            Assert.All(plan.Boxes.Where(b => b.Kind != DungeonSolid.Wall), b => Assert.True(b.Distance(d.X, d.Z) > 0, d.Kind + " dans " + b.Id));
        }
        // Un dessin par carré de 24 m : une dizaine au plus.
        IReadOnlyList<(int X, int Z, StallMesh Mesh)> batches = DungeonDetails.Batches(placed, 24);
        Assert.InRange(batches.Count, 2, 12);
        Assert.True(batches.Sum(b => b.Mesh.TriangleCount) < 110000);
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, DungeonShell> Shells = new();

    private static DungeonShell Shell(string id) => Shells.GetOrAdd(id, k => DungeonShell.Build(Plans.Value[k]));

    [Theory]
    [MemberData(nameof(Zones))]
    public void Avec_l_enveloppe_les_details_sont_contre_le_mur_qu_on_voit_et_sur_son_sol(string id)
    {
        DungeonPlan plan = Plans.Value[id];
        DungeonShell shell = Shell(id);
        var foot = new DungeonFoot(shell);
        var keep = plan.Places.Select(p => (p.CenterX, p.CenterZ)).ToList();
        IReadOnlyList<PlacedDetail> placed = DungeonDetails.Place(plan, keep, 1, foot);
        Assert.InRange(placed.Count, 18, DungeonDetails.MaxDetails + 4);
        Assert.Equal(placed, DungeonDetails.Place(plan, keep, 1, new DungeonFoot(shell)));   // toujours les mêmes
        double radius = ZoneValidator.CharacterRadius.Raw / 10000.0;
        int moved = 0;
        foreach (PlacedDetail d in placed)
        {
            Assert.All(plan.Doors, door => Assert.True(Far(door.X, door.Z, d.X, d.Z) >= DungeonDetails.DoorClear - DungeonDetails.MostBack));
            if (d.Kind == DungeonDetail.Cobweb) continue;
            double nx = Math.Round(Math.Sin(d.Yaw * Math.PI / 180)), nz = Math.Round(Math.Cos(d.Yaw * Math.PI / 180));
            (double half, double depth, double height) = DungeonDetails.Size(d.Kind);
            // Le mur est juste derrière : ni dedans (un centimètre de jeu), ni à distance.
            double back = foot.Behind(d.X, d.Z, nx, nz, half, 0, Math.Max(0.1, height)).Least;
            Assert.InRange(back, -0.3, 0.05);
            Assert.True(plan.Rock(d.X, d.Z) >= -0.01, $"{id} : {d.Kind} avancé dans l'aire");
            if (plan.Rock(d.X, d.Z) > 0.1) moved++;
            // Sur le sol qu'on voit, à quelques centimètres près.
            double floor = foot.Floor(d.X + nx * depth * 0.5, d.Z + nz * depth * 0.5);
            Assert.True(Math.Abs(floor - d.Y) < 0.16, $"{id} : {d.Kind} à {d.Y:0.00} m, sol à {floor:0.00} m");
            var m = new StallMesh();
            m.Push(d.X, d.Y, d.Z, d.Yaw);
            DungeonDetails.Draw(m, d.Kind, d.Variant);
            m.Pop();
            foreach (StallMesh.P p in m.Points)
                if (p.Y - d.Y > DungeonDetails.Ankle) Assert.True(plan.Rock(p.X, p.Z) >= -radius, $"{id} : {d.Kind} barre le passage");
        }
        if (plan.Theme is DungeonTheme.Mine or DungeonTheme.Cave or DungeonTheme.Drowned) Assert.True(moved > 3, id + " : rien n'a suivi le recul des murs");
    }

    private static double Far(double ax, double az, double bx, double bz) => Math.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));

    // --- Lampes et lueurs ------------------------------------------------------------------------------------------------------------------------

    [Theory]
    [MemberData(nameof(Zones))]
    public void Chaque_flamme_a_sa_lampe_et_tout_tient_dans_un_dessin(string id)
    {
        DungeonPlan plan = Plans.Value[id];
        IReadOnlyList<DungeonLamp> lamps = DungeonLamps.For(plan);
        Assert.True(lamps.Count <= DungeonGlow.MaxLamps, id + " : " + lamps.Count);
        IReadOnlyList<GlintQuad> full = DungeonGlow.Quads(plan, lamps, 1), modest = DungeonGlow.Quads(plan, lamps, 0.6);
        Assert.InRange(full.Count, 30, DungeonGlow.MaxQuads);
        Assert.True(modest.Count < full.Count);
        Assert.Equal(full, DungeonGlow.Quads(plan, lamps, 1));
        // Même au plus bas, une flamme et son halo restent ; et chaque flamme est à la place d'une lampe.
        IReadOnlyList<GlintQuad> least = DungeonGlow.Quads(plan, lamps, 0);
        Assert.Equal(full.Count(q => q.Kind == DungeonGlint.Flame), least.Count(q => q.Kind == DungeonGlint.Flame));
        foreach (DungeonLamp l in lamps.Where(l => l.Flame))
        {
            Assert.Contains(least, q => q.Kind == DungeonGlint.Flame && Far(q.X, q.Z, l.X, l.Z) < 0.6 && Math.Abs(q.Y - l.Height) < 0.45);
            Assert.Contains(least, q => q.Kind == DungeonGlint.Halo && Far(q.X, q.Z, l.X, l.Z) < 0.6);
        }
        Assert.Equal(3 * lamps.Count(l => l.Kind == DungeonLampKind.Day), least.Count(q => q.Kind == DungeonGlint.Shaft));
        Assert.All(full.Where(q => q.Kind is DungeonGlint.Mist or DungeonGlint.Drop), q => Assert.True(plan.Rock(q.X, q.Z) < 0));
        Assert.All(full.Where(q => q.Kind == DungeonGlint.Mist), q => Assert.True(q.Y <= 0.4 && Math.Max(q.Color.R, Math.Max(q.Color.G, q.Color.B)) < 0.012));   // basse et à peine visible
    }

    [Fact]
    public void Un_objet_n_est_jamais_eclaire_deux_fois_par_la_meme_lampe()
    {
        DungeonPlan plan = Plans.Value["zone.crypte_abbaye"];
        IReadOnlyList<DungeonLamp> lamps = DungeonLamps.For(plan);
        var rig = new DungeonLampRig(plan, lamps, 3);
        var random = new Random(3281);
        double x = plan.X, z = plan.Z;
        bool changed = false;
        int first = -2;
        for (int step = 0; step < 4000; step++)
        {
            x = Math.Clamp(x + (random.NextDouble() - 0.5) * 1.2, plan.X0 + 1, plan.X1 - 1);
            z = Math.Clamp(z + (random.NextDouble() - 0.5) * 1.2, plan.Z0 + 1, plan.Z1 - 1);
            if (step % 15 == 0) rig.Choose(x, z);
            rig.Step(1 / 60.0);
            int[] held = Enumerable.Range(0, rig.Slots).Select(rig.LampOf).Where(l => l >= 0).ToArray();
            Assert.Equal(held.Length, held.Distinct().Count());
            for (int i = 0; i < lamps.Count; i++)
            {
                int slot = Array.FindIndex(Enumerable.Range(0, rig.Slots).ToArray(), s => rig.LampOf(s) == i);
                double live = slot < 0 ? 0 : rig.ForceOf(slot);
                Assert.InRange(rig.ShareOf(i), 0, 1);
                Assert.True(rig.ShareOf(i) + live <= 1 + 1e-9);
            }
            if (first == -2 && held.Length > 0) first = rig.LampOf(0);
            changed |= first >= 0 && rig.LampOf(0) != first;
        }
        Assert.True(changed, "les vraies lumières ne suivent pas le héros");
        Assert.True(DungeonGlow.Lights(DeviceTier.Full) + 1 <= 8 && DungeonGlow.Lights(DeviceTier.Modest) == 3);
    }

    /// <summary>L'enveloppe a déjà la lumière de ses lampes ; les personnages, non : la lumière sans source suit l'endroit.</summary>
    [Theory]
    [MemberData(nameof(Zones))]
    public void Un_personnage_n_est_ni_bleme_loin_des_lampes_ni_gris_aupres_d_elles(string id)
    {
        DungeonPlan plan = Plans.Value[id];
        IReadOnlyList<DungeonLamp> lamps = DungeonLamps.For(plan);
        (double R, double G, double B) old = (DungeonGlow.Linear(CaveLooks.FillColor.R) * CaveLooks.FillIntensity, DungeonGlow.Linear(CaveLooks.FillColor.G) * CaveLooks.FillIntensity, DungeonGlow.Linear(CaveLooks.FillColor.B) * CaveLooks.FillIntensity);
        for (double x = plan.X0 + 1; x < plan.X1; x += 2)
            for (double z = plan.Z0 + 1; z < plan.Z1; z += 2)
            {
                (double r, double g, double b) = DungeonGlow.Ambience(plan, lamps, x, z, 1);
                // V3.28.2 : la teinte suit le thème (un remplissage bleu rendait les personnages gris dans une mine), la clarté reste.
                double Clarity(double cr, double cg, double cb) => 0.2126 * cr + 0.7152 * cg + 0.0722 * cb;
                Assert.True(Clarity(r, g, b) >= 0.9 * Clarity(old.R, old.G, old.B) * DungeonGlow.FillFar, "trop noir");
                Assert.True(Math.Max(r, Math.Max(g, b)) <= 1.25 * old.B * DungeonGlow.FillFar + DungeonGlow.FillMost + 1e-9, "brûlé");
                (double nr, double ng, double nb) = DungeonGlow.Ambience(plan, lamps, x, z, 0);
                Assert.True(nr <= r && ng <= g && nb <= b);
            }
        foreach (DungeonLamp l in lamps.Where(l => l.Mounted && l.Flame))
        {
            (double r, double g, double b) = DungeonGlow.Ambience(plan, lamps, l.X + l.Nx * 1.5, l.Z + l.Nz * 1.5, 0);
            Assert.True(r > g && r > b, id + " : près de " + l.Id + ", la lumière n'est pas chaude");
        }
        string mood = Game("DungeonMood.cs");
        Assert.Contains("light.cullingMask = ~(1 << DungeonSkin.Layer);", mood);   // les murs ont déjà cette lampe
        Assert.Contains("StyleWorld.SetCaveFill(", mood);
    }

    /// <summary>La lueur d'un passage de marée n'est pas cuite : c'est la lumière du décor, qui s'éteint avec l'eau, et elle seule.</summary>
    [Fact]
    public void Une_lueur_de_maree_n_est_jamais_une_lampe_de_l_ambiance()
    {
        int tides = 0;
        foreach (DungeonPlan plan in Plans.Value.Values)
        {
            IReadOnlyList<DungeonLamp> lamps = DungeonLamps.For(plan);
            for (int i = 0; i < lamps.Count; i++)
            {
                if (!lamps[i].Tide) continue;
                tides++;
                var rig = new DungeonLampRig(plan, lamps, 5);
                rig.Choose(lamps[i].X, lamps[i].Z);
                rig.Step(10);
                Assert.Equal(0, rig.ShareOf(i));
                Assert.DoesNotContain(i, Enumerable.Range(0, rig.Slots).Select(rig.LampOf));
            }
        }
        Assert.True(tides > 0);
        Assert.Contains("light.gameObject.SetActive(false);", Game("SpaceView.Kit.cs"));   // l'objet : un décor construit caché rallume ses lumières en se montrant
        Assert.Contains("?? GroundRing.Plain(\"danger\"", Game("DungeonView.cs"));   // la portée d'un piège se voit même sans le shader des anneaux
    }

    [Fact]
    public void Une_flamme_vacille_sans_jamais_s_eteindre()
    {
        for (double t = 0; t < 60; t += 0.05) Assert.InRange(DungeonGlow.Flicker(0.37, t), 0.62, 1.06);
        // Le même calcul que le shader, nombre pour nombre.
        string hlsl = Game("Lueurs.hlsl");
        foreach (string term in new[] { "0.90 + 0.055 * sin(t * 7.3)", "0.035 * sin(t * 13.1 + 1.7)", "0.05 * sin(t * 2.1 + graine * 9.0)", "0.10 * saturate(sin(t * 0.83) * 6.0 - 5.2)" }) Assert.Contains(term, hlsl);
        // Revue Codex de la PR #447 : le cœur blanc et le pied bleu suivent la force de la flamme ; une force nulle éteint tout.
        Assert.Contains("float vif = couleur.r / 2.34;", hlsl);
        Assert.Matches(new Regex(@"return \(couleur \* [^;]*\+ \(float3\([^;]*\) \* vif\) \* saturate\(y \* 12\.0\);"), hlsl);
        foreach (DungeonGlint kind in Enum.GetValues<DungeonGlint>())
        {
            string name = new[] { "FLAMME", "HALO", "BRAISE", "POUSSIERE", "GOUTTE", "JOUR", "ECLAT", "BRUME", "FUMEE", "RIDEAU" }[(int)kind];
            Assert.Contains("#define LUEUR_" + name + " " + (int)kind + ".0", hlsl);
        }
        Assert.Contains("#define OBJET_LAMPES " + DungeonGlow.MaxLamps, Game("Objet.hlsl"));
        Assert.Contains("_EdsLampesNombre + 0.5, " + DungeonGlow.MaxLamps + ".0", Game("EauDessous.hlsl"));
        Assert.Contains("_EdsLampesNombre + 0.5, " + DungeonGlow.MaxLamps + ".0", Game("Objet.hlsl"));
    }

    // --- Eau -------------------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void L_eau_suit_sa_margelle_et_rien_ne_depasse()
    {
        Assert.Equal(new[] { "bassin_egout", "bassin_grotte", "bassin_noyee" }, DungeonWaters.Known.OrderBy(k => k, StringComparer.Ordinal));
        foreach (string model in DungeonWaters.Known)
            foreach (bool turned in new[] { false, true })
            {
                WaterSheet w = DungeonWaters.Basin(model, -8, 15, 8, 25, 0, 1.4, turned);
                Upward(w);
                // Dans la boîte du modèle, avec une vraie margelle tout autour ; à mi-hauteur, pas au sol.
                Assert.All(w.Points, p => Assert.True(p.X > -8 && p.X < 8 && p.Z > 15 && p.Z < 25, model));
                Assert.All(w.Points, p => Assert.InRange(p.Y, 0.5, 1.0));
                Assert.Contains(w.Points, p => p.Depth == 0);
                Assert.Contains(w.Points, p => p.Depth == 1);
                double wide = w.Points.Max(p => p.X) - w.Points.Min(p => p.X);
                Assert.InRange(wide, 16 * 0.5, 16 * 0.93);
            }
        // Un quart de tour : ce qui était à +z du modèle passe à +x (Quaternion.Euler(0, 90, 0)).
        WaterSheet plain = DungeonWaters.Basin("bassin_grotte", -1, -1, 1, 1, 0, 1, false), quarter = DungeonWaters.Basin("bassin_grotte", -1, -1, 1, 1, 0, 1, true);
        Assert.Equal(plain.Points[0].Z, quarter.Points[0].X, 9);
        Assert.Equal(plain.Points[16].X, -quarter.Points[16].Z, 9);

        WaterSheet river = DungeonWaters.Strip(-30, 14, -1.5, 18, DungeonWaters.OpenLevel, 0, 1), canal = DungeonWaters.Strip(-16, 14, 16, 18, 0.5, DungeonWaters.CanalFrom, DungeonWaters.CanalTo);
        Upward(river);
        Upward(canal);
        Assert.Equal((-30.0, -1.5), (river.Points.Min(p => p.X), river.Points.Max(p => p.X)));
        Assert.True(canal.Points.Min(p => p.Z) > 14.7 && canal.Points.Max(p => p.Z) < 17.1);
        Assert.All(river.Points.Where(p => p.Z is 14 or 18), p => Assert.Equal(0, p.Depth));   // les rives s'éteignent
        WaterSheet puddle = DungeonWaters.Puddle(0, 0, 4, 3, 0.03);
        Upward(puddle);
        Assert.All(puddle.Points, p => Assert.True(p.X >= 0 && p.X <= 4 && p.Z >= 0 && p.Z <= 3));
    }

    [Theory]
    [MemberData(nameof(Zones))]
    public void L_eau_remplit_le_creux_de_l_enveloppe_et_rien_ne_depasse(string id)
    {
        DungeonPlan plan = Plans.Value[id];
        bool sewer = plan.Theme == DungeonTheme.Sewer;
        IReadOnlyList<(double X, double Z, double Radius)> shore = DungeonDetails.Shore(plan, 1);
        if (plan.Waters.Count == 0 || sewer) Assert.Empty(shore);   // aux égouts, la margelle est celle de l'enveloppe
        if (plan.Waters.Count == 0) return;
        var foot = new DungeonFoot(Shell(id));
        foreach (DungeonBox b in plan.Waters)
        {
            WaterSheet w = DungeonWaters.Bed(b.X0, b.Z0, b.X1, b.Z1, sewer);
            Upward(w);
            Assert.True(w.Triangles.Count / 3 < 700, b.Id);
            Assert.All(w.Points, p => Assert.True(p.X >= b.X0 && p.X <= b.X1 && p.Z >= b.Z0 && p.Z <= b.Z1 && p.Y == DungeonWaters.BedLevel && p.Depth is >= 0 and <= 1));
            Assert.Contains(w.Points, p => p.Depth == 1);
            // Tout autour, le sol cache le bord de la surface ; dessous, un vrai fond.
            for (double t = 0.25; t < 1; t += 0.25)
                foreach ((double x, double z, double nx, double nz) in new[]
                         {
                             (b.X0 + b.Width * t, b.Z0, 0.0, 1.0), (b.X0 + b.Width * t, b.Z1, 0.0, -1.0), (b.X0, b.Z0 + b.Depth * t, 1.0, 0.0), (b.X1, b.Z0 + b.Depth * t, -1.0, 0.0),
                         })
                {
                    double dry = foot.Floor(x - nx * 0.3, z - nz * 0.3), wet = foot.Floor(x + nx * 0.75, z + nz * 0.75);
                    if (!double.IsNaN(dry)) Assert.True(dry > DungeonWaters.BedLevel + 0.005, $"{id}, {b.Id} : la rive ({dry:0.000} m) est sous l'eau");
                    Assert.True(wet < DungeonWaters.BedLevel - 0.3, $"{id}, {b.Id} : pas de creux ({wet:0.000} m)");
                }
        }
        if (sewer) return;
        Assert.True(shore.Count >= 12, id + " : " + shore.Count + " pierres");
        Assert.All(shore, s => Assert.Contains(plan.Waters, b => b.Distance(s.X, s.Z) <= -s.Radius));   // jamais sur la rive où l'on marche
        // Et sans dessin de plus : dans les maillages des détails.
        IReadOnlyList<(int X, int Z, StallMesh Mesh)> batches = DungeonDetails.Batches(DungeonDetails.Place(plan, Array.Empty<(double, double)>(), 1), 24, shore);
        Assert.InRange(batches.Count, 2, 12);
        Assert.True(batches.Sum(b => b.Mesh.TriangleCount) < 110000);
    }

    [Fact]
    public void Le_kit_ne_pose_plus_de_margelle_sur_le_creux_de_l_enveloppe()
    {
        Assert.Contains("if (Bedded(o.Id)) continue;", Game("SpaceView.Cave.cs"));
        foreach (string file in new[] { "SpaceView.Sewer.cs", "SpaceView.Drowned.cs" }) Assert.Contains("if (Bedded(o.Id)) return true;", Game(file));
        Assert.Contains("if (!Bedded(o.Id)) Prism(o.Id + \" lit\"", Game("SpaceView.Mine.cs"));
    }

    private static void Upward(WaterSheet w)
    {
        for (int i = 0; i < w.Triangles.Count; i += 3)
        {
            var (a, b, c) = (w.Points[w.Triangles[i]], w.Points[w.Triangles[i + 1]], w.Points[w.Triangles[i + 2]]);
            Assert.True((b.Z - a.Z) * (c.X - a.X) - (b.X - a.X) * (c.Z - a.Z) > 0, "triangle vu d'en dessous");
        }
    }

    [Fact]
    public void L_eau_est_sombre_et_a_la_couleur_du_lieu()
    {
        foreach (DungeonTheme theme in Enum.GetValues<DungeonTheme>())
        {
            var look = DungeonWaters.Of(theme);
            double Clear((double R, double G, double B) c) => 0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B;
            Assert.True(Clear(look.Deep) < 0.025 && Clear(look.Edge) < 0.1 && Clear(look.Deep) < Clear(look.Edge), theme.ToString());
        }
        var sewer = DungeonWaters.Of(DungeonTheme.Sewer).Edge;
        var drowned = DungeonWaters.Of(DungeonTheme.Drowned).Edge;
        Assert.True(sewer.G > sewer.B * 2 && sewer.G >= sewer.R);          // verdâtre
        Assert.True(drowned.G > drowned.R * 2 && drowned.B > drowned.R * 2);   // turquoise
        // Plus aucune eau de rivière (reflet du ciel de jour) dans les pièces des dessous.
        foreach (string file in new[] { "SpaceView.Mine.cs", "SpaceView.Sewer.cs", "SpaceView.Drowned.cs" }) Assert.DoesNotContain("0.04f, _water", Game(file));
        Assert.Contains("_waters.Add(DungeonWater(o.Id, CaveLooks.ModelFor(piece), points, false))", Game("SpaceView.Cave.cs"));
    }

    // --- Anneaux, bruits, photos -------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Un_anneau_n_est_jamais_un_pave_de_couleur()
    {
        foreach (RingKind kind in Enum.GetValues<RingKind>())
        {
            RingShape s = RingLooks.Shape(kind);
            Assert.Equal(s.Points.Count, s.Colors.Count);
            Assert.All(s.Points, p => Assert.True(Math.Sqrt(p.X * p.X + p.Z * p.Z) <= 0.5 + 1e-9));
            var bands = s.Points.Zip(s.Colors, (p, c) => (Radius: Math.Sqrt(p.X * p.X + p.Z * p.Z), Color: c)).ToList();
            Assert.All(bands.Where(b => b.Radius < 0.36), b => Assert.True(b.Color.A <= RingLooks.MostFill, kind + " : plein"));
            Assert.All(bands.Where(b => b.Radius > 0.4999), b => Assert.Equal(0, b.Color.A));
            // Lisible partout : un filet clair, et un liseré sombre au dehors.
            Assert.Contains(bands, b => b.Color.A >= 0.75 && Math.Max(b.Color.R, Math.Max(b.Color.G, b.Color.B)) > 0.8);
            Assert.Contains(bands, b => b.Color.A is >= 0.3 and < 0.5 && b.Color.R + b.Color.G + b.Color.B == 0);
        }
        // Le bord du danger est la portée du piège, au centimètre près.
        RingShape danger = RingLooks.Shape(RingKind.Danger);
        Assert.Contains(danger.Points.Zip(danger.Colors), p => p.Second.A > 0.9 && Math.Sqrt(p.First.X * p.First.X + p.First.Z * p.First.Z) > 0.49);
        string markers = Game("WorldMarkers.cs"), arena = Game("ArenaView.cs");
        Assert.Contains("GroundRing.Dress(r, RingKind.Safe)", markers);
        Assert.Contains("GroundRing.Dress(sr, RingKind.Door)", markers);
        Assert.Contains("RingKind.Target", arena);
        Assert.Contains("RingKind.Ally", arena);
    }

    [Fact]
    public void Les_bruits_sont_faibles_espaces_et_changent_avec_le_lieu()
    {
        foreach (DungeonSound sound in Enum.GetValues<DungeonSound>())
            for (int v = 0; v < 3; v++)
            {
                float[] s = DungeonSounds.Samples(sound, 22050, v);
                Assert.InRange(s.Length, 22050 * 0.9, 22050 * DungeonSounds.Seconds(sound) + 1);
                Assert.All(s, x => Assert.True(float.IsFinite(x) && Math.Abs(x) <= 0.86f));
                Assert.True(s.Max(Math.Abs) > 0.8f, sound.ToString());
                Assert.Equal(s, DungeonSounds.Samples(sound, 22050, v));
                if (sound == DungeonSound.Fire) Assert.True(Math.Abs(s[^1] - s[0]) < 0.25, "la boucle claque");
                else Assert.True(Math.Abs(s[^1]) < 0.05, sound + " coupé net");
            }
        var themes = Enum.GetValues<DungeonTheme>().Where(t => t != DungeonTheme.None).ToList();
        Assert.Equal(themes.Count, themes.Select(t => string.Join(",", DungeonSounds.Of(t))).Distinct().Count());
        Assert.Contains(DungeonSound.Rats, DungeonSounds.Of(DungeonTheme.Sewer));
        Assert.Contains(DungeonSound.Creak, DungeonSounds.Of(DungeonTheme.Mine));
        Assert.Contains(DungeonSound.Drip, DungeonSounds.Of(DungeonTheme.Drowned));
        for (int i = 0; i < 300; i++)
        {
            var next = DungeonSounds.Next(DungeonTheme.Crypt, i, 7);
            Assert.InRange(next.Wait, 4, 12);
            Assert.InRange(next.Distance, DungeonSounds.Near, DungeonSounds.Far);
            Assert.Contains(next.Sound, DungeonSounds.Of(DungeonTheme.Crypt));
        }
        Assert.True(DungeonSounds.Volume <= 0.4 && DungeonSounds.FireVolume <= 0.25);
    }

    [Fact]
    public void La_tournee_refait_exactement_les_photos_du_29_decembre()
    {
        // Le parcours passe : chaque porte existe là où l'on est, et mène à la suivante.
        var zones = V16TestData.Interiors.ToDictionary(z => z.Id);
        ZoneDefinition vallons = WorldVallons.Value;
        ZoneDefinition here = vallons;
        var names = new HashSet<string>();
        for (int i = 0; i < DungeonTourPlan.Steps.Count; i++)
        {
            (string id, bool photo) = DungeonTourPlan.Steps[i];
            Door? door = here.DoorOf(id);
            Assert.True(door != null, "étape " + (i + 1) + " : porte " + id + " absente de " + here.Id);
            here = door!.To == vallons.Id ? vallons : zones[door.To];
            Assert.Equal(photo, photo && here.Id != vallons.Id);
            if (!photo) continue;
            names.Add(DungeonTourPlan.GameShot(i, here.Id));
            foreach (Place p in here.Places)
                for (int yaw = 0; yaw < 2; yaw++) names.Add(DungeonTourPlan.PlaceShot(i, here.Id, p.Id, yaw));
        }
        Assert.Equal(vallons.Id, here.Id);
        Assert.Equal(15, DungeonTourPlan.Steps.Count(s => s.Photo));
        // Les noms livrés le 29 décembre 2026 (outputs/dessous-avant).
        foreach (string shot in new[]
                 {
                     "01_mine_galeries_a_jeu", "01_mine_galeries_b_galerie_d_entree_0", "01_mine_galeries_b_salle_des_pilleurs_0", "02_mine_filons_a_jeu", "02_mine_filons_b_chambre_des_eboulis_0",
                     "02_mine_filons_b_galerie_des_filons_1", "03_mine_cristaux_b_coeur_de_cristal_0", "03_mine_cristaux_b_rive_de_la_riviere_souterraine_1", "07_grotte_cascade_a_jeu",
                     "07_grotte_cascade_b_salle_du_bassin_0", "07_grotte_cascade_b_salle_du_rideau_0", "09_crypte_abbaye_a_jeu", "09_crypte_abbaye_b_galerie_des_gisants_0", "09_crypte_abbaye_b_ossuaire_des_moines_0",
                     "10_crypte_tombeau_b_tombeau_de_l_abbe_0", "12_crypte_reliquaire_b_reliquaire_des_abbes_0", "15_egouts_collecteur_a_jeu", "15_egouts_collecteur_b_salle_des_contrebandiers_0",
                     "16_egouts_citerne_b_repaire_de_la_bete_0", "16_egouts_citerne_b_vieille_citerne_0", "19_galeries_seuil_b_galeries_cristallines_0", "19_galeries_seuil_b_rive_des_eclats_0",
                     "20_galeries_eclats_b_salle_des_eclats_geants_0", "23_grottes_noyees_bassins_b_bassins_des_roseaux_1", "23_grottes_noyees_bassins_b_repaire_des_pilleurs_0", "24_grottes_noyees_epaves_a_jeu",
                     "24_grottes_noyees_epaves_b_cale_de_l_epave_0", "27_chapelle_a_jeu", "28_crypte_chapelle_a_jeu", "28_crypte_chapelle_b_caveau_des_bedeaux_0", "28_crypte_chapelle_b_crypte_de_la_chapelle_0",
                 })
            Assert.Contains(shot, names);
        Assert.Contains("Essais → Dessous → Photos", File.ReadAllText(Root("docs", "UNITY.md")));
    }

    [Fact]
    public void Un_lieu_dont_le_centre_est_dans_la_roche_a_une_photo_de_plus()
    {
        var moved = new List<string>();
        foreach ((string id, DungeonPlan plan) in Plans.Value)
            foreach (MapPlace place in plan.Places)
            {
                IReadOnlyList<(double X, double Z, string Suffix)> views = DungeonTourPlan.Views(place, Shell(id));
                Assert.Equal((place.CenterX, place.CenterZ, ""), views[0]);   // celle du 29 décembre d'abord, au même nom
                Assert.Single(DungeonTourPlan.Views(place, null));
                if (views.Count == 1) continue;
                Assert.Equal(2, views.Count);
                Assert.Equal("_place", views[1].Suffix);
                Assert.True(plan.Rock(views[1].X, views[1].Z) < -1, place.Id);
                moved.Add(place.Id);
            }
        foreach (string place in new[] { "salle_des_pilleurs", "galerie_des_filons", "chambre_des_eboulis", "galerie_du_collecteur" }) Assert.Contains(place, moved);
        Assert.InRange(moved.Count, 4, 8);
        Assert.Contains("DungeonTourPlan.Views(place, shell)", Game("DungeonTour.cs"));
    }

    private static readonly Lazy<ZoneDefinition> WorldVallons = new(() =>
    {
        string data = ScenarioTestData.DataDirectory;
        var items = EdS.Data.Json.ItemJsonReader.ReadFile(EdS.Data.Json.ItemJsonReader.PathIn(data), ScenarioTestData.ShippedData).Catalog!;
        return EdS.Data.Json.ZoneJsonReader.ReadFile(EdS.Data.Json.ZoneJsonReader.PathIn(data, "zone.vallons"), Path.Combine(AppContext.BaseDirectory, "scenarios"), ScenarioTestData.ShippedData, items).Zone!;
    });

    // --- Unity : lu dans le dépôt ------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Les_shaders_gardent_peu_de_variantes_et_partent_avec_la_construction()
    {
        string prop = Game("Objet.shader"), water = Game("EauDessous.shader"), glints = Game("Lueurs.shader");
        int Variants(string s) => Regex.Matches(s, "#pragma multi_compile").Count;
        foreach (string pass in new[] { "\"Forward\"", "\"ShadowCaster\"", "\"DepthOnly\"", "\"DepthNormals\"" }) Assert.Contains("Name " + pass, prop);
        Assert.True(Variants(prop) <= 9 && Variants(water) <= 2 && Variants(glints) == 0);
        // Toutes les propriétés de matière dans un seul bloc : le regroupement des dessins (SRP Batcher) marche.
        foreach (Match m in Regex.Matches(prop, "^        (?:\\[[^\\]]*\\] ?)*(_[A-Za-z]+) \\(\"[^\"]*\", (?:Float|Range\\([^)]*\\)|Color|Vector)\\)", RegexOptions.Multiline))
            if (!Regex.IsMatch(m.Groups[1].Value, "^_(Blend|SrcBlend|DstBlend|SrcBlendAlpha|DstBlendAlpha|ZWrite)$"))
                Assert.Matches("half4? " + m.Groups[1].Value + ";", prop);
        string build = File.ReadAllText(Root("unity", "Assets", "EdS", "Editor", "EdsBuildShaders.cs")), art = Game("DungeonArt.cs");
        foreach (string name in new[] { "EdsObjet", "EdsEauDessous", "EdsLueurs" })
        {
            Assert.Contains("\"" + name + "\"", build);
            Assert.Contains("\"" + name + "\"", art);
        }
        foreach (string shader in new[] { "EdS/Objet", "EdS/EauDessous", "EdS/Lueurs" }) Assert.Contains("Shader.Find(\"" + shader + "\")", build);
        // Rien à réimporter chez Damien.
        foreach (string file in new[] { "DungeonArt.cs", "DungeonMood.cs", "DungeonView.cs", "SpaceView.Kit.cs", "DungeonTour.cs" }) Assert.DoesNotContain("AssetPostprocessor", Game(file));
    }

    [Fact]
    public void Le_remplissage_ne_blanchit_plus_le_dessus()
    {
        // Avant : une lumière à 70° et une ambiance convertie en linéaire laissaient le flanc 20 fois plus sombre que le dessus.
        double fill = CaveLooks.FillIntensity * DungeonGlow.Linear(CaveLooks.FillColor.G), steep = Math.Sin(CaveLooks.FillPitch * Math.PI / 180);
        double top = fill * steep + DungeonGlow.Linear(CaveLooks.Ambient.G), under = DungeonGlow.Linear(CaveLooks.Ambient.G * 0.45);
        Assert.True(top / under > 20);
        Match m = Regex.Match(Game("DungeonTuning.cs"), "Under \\{ get; private set; \\} = ([0-9.]+)f;[\\s\\S]*Over \\{ get; private set; \\} = ([0-9.]+)f;");
        double low = double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), high = double.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.InRange(high / low, 1.5, 4);
        Assert.Contains("lerp(_EdsObjetFond.x, _EdsObjetFond.y, haut * haut)", Game("Objet.hlsl"));
        // Et l'aperçu hors de Unity lit les formules mêmes.
        string preview = File.ReadAllText(Root("scripts", "atelier", "dessous_objets", "apercu.py"));
        foreach (string file in new[] { "Objet.hlsl", "EauDessous.hlsl", "Lueurs.hlsl" }) Assert.Contains(file, preview);
    }

    [Fact]
    public void Le_kit_et_les_lampes_sont_branches_partout()
    {
        foreach (string file in new[] { "SpaceView.Cave.cs", "SpaceView.Mine.cs", "SpaceView.Sewer.cs" }) Assert.Contains("KitLook(", Game(file));
        string space = Game("SpaceView.cs"), mood = Game("DungeonMood.cs"), world = Game("StyleWorld.cs");
        Assert.Contains("DungeonDress(space);", space);
        Assert.Contains("DungeonLamps.For(plan)", mood);
        Assert.Contains("StyleWorld.CaveHero", mood);
        Assert.Contains("CaveHero = on ? hero.position", world);
        Assert.Contains("LightShadows.None", mood);
        Assert.Contains("DeviceQuality.Scene.Particles", mood);
        Assert.DoesNotContain("CreatePrimitive", mood);
        // Hors d'un dessous, la matière ordinaire : le shader n'est réglé que pour la pénombre.
        Assert.Contains("StyleWorld.Cave ? Under()", Game("DungeonArt.cs"));
    }
}
