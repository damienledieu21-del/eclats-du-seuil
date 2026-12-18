using EdS.Data.Saves;
using EdS.Domain.Numerics;
using EdS.Domain.Time;
using EdS.World;
using EdS.Runtime;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23.15 (essai en jeu du 17 décembre 2026 vers 23 h 30, sauvegarde « cascade », build de main f515c10 : « la chute d'eau coule
/// normalement, rien n'est gelé ») : le cœur dit bien « hiver, glace prise » à cette date (heure de Paris) ; la chute gelée se voit à sa
/// forme (rideau, colonnes et dôme de glace : <see cref="FrozenFallLooks"/>, règles pures) ; le rideau d'eau de la grotte, vu de dedans, gèle
/// avec elle (<see cref="AdventureSession.OutsideIce"/>, même à l'abri) ; branchements Unity.
/// </summary>
[Trait("Category", "World")]
public sealed class V32315HiverTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v32315_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    /// <summary>Le 17 décembre 2026 à 23 h 30, heure de Paris (heure d'hiver : UTC + 1), soit 22 h 30 UTC.</summary>
    private static readonly long Essai = new DateTimeOffset(2026, 12, 17, 23, 30, 0, TimeSpan.FromHours(1)).ToUnixTimeSeconds();

    private static string Root(params string[] path) => Path.Combine(new[] { Lot93UnityPackageTests.Root }.Concat(path).ToArray());

    private AdventureSession Session(string? zone = null)
    {
        string save = Path.Combine(_folder, Guid.NewGuid().ToString("N"), "sauvegarde.json");
        Directory.CreateDirectory(Path.GetDirectoryName(save)!);
        if (zone != null) SaveStore.Write(save, new WorldSave(zone, 0, 0, Array.Empty<string>(), V11TestData.Hero()));
        AdventureSession a = AdventureSession.Load(DataDirectory, Path.Combine(AppContext.BaseDirectory, "scenarios"), save);
        a.Advance(0.05);
        return a;
    }

    [Fact]
    public void Le_17_decembre_a_23_h_30_heure_de_Paris_c_est_l_hiver_glace_prise()
    {
        Assert.Equal(new CivilMoment(new CivilDate(2026, 12, 17), 23 * 60 + 30), ParisTime.ToLocal(Essai));
        SeasonState s = SeasonCalendar.AtUtc(Essai);
        Assert.Equal(Season.Winter, s.Season);
        Assert.Equal(IcePhase.Walkable, s.Ice);
        Assert.Equal(Fixed.One, s.IceFormation);
        Assert.False(s.InTransition);   // l'hiver a commencé le 1er décembre : transition finie le 8
        // La bascule à minuit, heure de Paris : le 30 novembre à 23 h 30 UTC, il est déjà 0 h 30 le 1er décembre à Paris.
        Assert.Equal(Season.Winter, SeasonCalendar.AtUtc(new DateTimeOffset(2026, 11, 30, 23, 30, 0, TimeSpan.Zero).ToUnixTimeSeconds()).Season);
        Assert.Equal(Season.Autumn, SeasonCalendar.AtUtc(new DateTimeOffset(2026, 11, 30, 22, 30, 0, TimeSpan.Zero).ToUnixTimeSeconds()).Season);
    }

    [Fact]
    public void Aux_Vallons_la_saison_montree_est_l_hiver_et_la_chute_gelee()
    {
        AdventureSession a = Session();
        Assert.True(a.World.InStoryZone);
        Assert.Equal(0f, a.OutsideIce);   // sans date : rien de saisonnier
        a.SetCivilTime(Essai);
        Assert.Equal(Season.Winter, a.CivilSeason!.Value.Season);
        SeasonLook look = a.SeasonShown;
        Assert.Equal(3, look.Season);   // hiver
        Assert.Equal(1f, look.Ice);
        Assert.Equal(1f, a.OutsideIce);
        // Neige de plaine du 15 décembre : le 17, troisième jour de sa venue sur sept.
        Assert.Equal(SeasonLook.WinterSnow * 3 / SeasonLook.SnowRampDays, look.Snow, 5);
        Assert.True(a.World.PassageOpen("glace_du_lac"));
        // La chute : gel plein, nappe d'eau cachée, rideau de glace.
        Assert.Equal(1.0, WaterfallLooks.Freeze(look.Ice));
        Assert.False(FrozenFallLooks.WaterShown(look.Ice));
        Assert.True(FrozenFallLooks.CurtainShown(look.Ice));
        // Un 15 août : rien de gelé.
        a.SetCivilTime(new DateTimeOffset(2026, 8, 15, 12, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds());
        Assert.Equal(0f, a.SeasonShown.Ice);
        Assert.True(FrozenFallLooks.WaterShown(a.SeasonShown.Ice));
    }

    [Fact]
    public void Dans_la_grotte_de_la_cascade_le_rideau_gele_avec_la_chute()
    {
        AdventureSession a = Session("zone.grotte_cascade");
        Assert.Equal("zone.grotte_cascade", a.World.Zone.Id);
        Assert.True(a.Sheltered);
        a.SetCivilTime(Essai);
        Assert.Equal(0f, a.SeasonShown.Ice);   // ni neige ni glace dans un dessous (règle gardée)
        Assert.Equal(0f, a.SeasonShown.Snow);
        Assert.Equal(1f, a.OutsideIce);        // mais la chute du dehors, elle, est gelée
        Assert.True(FrozenFallLooks.CurtainShown(a.OutsideIce));
        // L'Envers n'a pas de saisons.
        AdventureSession envers = Session("zone.envers_vallons");
        envers.SetCivilTime(Essai);
        Assert.Equal(0f, envers.OutsideIce);
    }

    private static Waterfall Fall => new Waterfall("falaise_x", "riviere_x", 100, 50, 0, -1, 4.2, 15.5, 5, 1.2);

    [Fact]
    public void Glace_de_la_chute_rideau_colonnes_et_dome()
    {
        Assert.True(FrozenFallLooks.Mesh(Fall, 16, 9, 0, true).IsEmpty);
        Assert.True(FrozenFallLooks.Mesh(Fall, 16, 9, double.NaN, true).IsEmpty);
        Assert.Equal(0.3, FrozenFallLooks.Stepped(0.31), 9);
        Assert.Equal(1.0, FrozenFallLooks.Stepped(7), 9);
        Assert.Equal((4, 6, 9), (FrozenFallLooks.Columns(DeviceTier.Phone), FrozenFallLooks.Columns(DeviceTier.Modest), FrozenFallLooks.Columns(DeviceTier.Full)));
        double previousLongest = 0;
        foreach (double freeze in new[] { 0.05, 0.3, 0.5, 0.75, 1.0 })
        {
            FrozenFallMesh m = FrozenFallLooks.Mesh(Fall, 16, 9, freeze, true);
            Assert.Equal(0, m.Triangles.Count % 3);
            Assert.All(m.Triangles, i => Assert.InRange(i, 0, m.Vertices.Count - 1));
            // Le rideau seulement à partir de CurtainFrom : la nappe, deux faces.
            Assert.Equal(freeze >= FrozenFallLooks.CurtainFrom ? 2 * 3 * 17 : 0, m.CurtainEnd);
            Assert.Equal(9 * 17 * FrozenFallLooks.Sides, m.ColumnsEnd - m.CurtainEnd);
            Assert.Equal(FrozenFallLooks.MoundRings * FrozenFallLooks.MoundSides + 1, m.Vertices.Count - m.ColumnsEnd);
            // Tout au-dessus du pied (surface de l'eau) et sous la lèvre ; toujours la même glace pour le même gel.
            Assert.All(m.Vertices, v => Assert.InRange(v.Y, 0, Fall.Lip + 1e-9));
            Assert.Equal(m.Vertices, FrozenFallLooks.Mesh(Fall, 16, 9, freeze, true).Vertices);
            // Les colonnes pendent devant la face de la falaise (z = 50, la chute part vers −z), dans la largeur de la nappe.
            for (int i = m.CurtainEnd; i < m.ColumnsEnd; i++)
            {
                Assert.True(m.Vertices[i].Z < Fall.Z, "devant la face");
                Assert.InRange(m.Vertices[i].X, Fall.X - Fall.Width, Fall.X + Fall.Width);
            }
            // La plus longue colonne s'allonge avec le gel.
            double longest = 0;
            for (int c = 0; c < 9; c++)
            {
                int top = m.CurtainEnd + c * 17 * FrozenFallLooks.Sides, tip = top + 16 * FrozenFallLooks.Sides;
                longest = Math.Max(longest, m.Vertices[top].Y - m.Vertices[tip].Y);
            }
            Assert.True(longest > previousLongest, "les colonnes s'allongent : " + freeze);
            previousLongest = longest;
            // Normales vers l'extérieur (Unity : normale = (b − a) × (c − a)) : colonnes depuis leur axe, dôme depuis son pied.
            for (int t = 0; t < m.Triangles.Count; t += 3)
            {
                int ia = m.Triangles[t], ib = m.Triangles[t + 1], ic = m.Triangles[t + 2];
                if (ia < m.CurtainEnd) continue;
                var (a, b, c) = (m.Vertices[ia], m.Vertices[ib], m.Vertices[ic]);
                (double nx, double ny, double nz) = Cross((b.X - a.X, b.Y - a.Y, b.Z - a.Z), (c.X - a.X, c.Y - a.Y, c.Z - a.Z));
                (double cx, double cy, double cz) = ((a.X + b.X + c.X) / 3, (a.Y + b.Y + c.Y) / 3, (a.Z + b.Z + c.Z) / 3);
                (double ox, double oy, double oz) center;
                if (ia < m.ColumnsEnd)
                {
                    // L'axe vu de chaque sommet : le centre de son anneau (l'axe suit l'arc d'un anneau à l'autre).
                    (double X, double Z) Ring(int i)
                    {
                        int first = m.CurtainEnd + (i - m.CurtainEnd) / FrozenFallLooks.Sides * FrozenFallLooks.Sides;
                        var r = Enumerable.Range(first, FrozenFallLooks.Sides).Select(k => m.Vertices[k]).ToList();
                        return (r.Average(v => v.X), r.Average(v => v.Z));
                    }
                    var (ra, rb, rc) = (Ring(ia), Ring(ib), Ring(ic));
                    center = ((ra.X + rb.X + rc.X) / 3, cy, (ra.Z + rb.Z + rc.Z) / 3);
                }
                else center = (Fall.FootX, 0, Fall.FootZ);
                Assert.True(nx * (cx - center.ox) + ny * (cy - center.oy) + nz * (cz - center.oz) > 0, "face vers l'extérieur : triangle " + t);
            }
        }
        // Sans dôme (le rideau de la grotte) ; bornes.
        Assert.Equal(0, FrozenFallLooks.Mesh(Fall, 16, 9, 1, false).Vertices.Count - FrozenFallLooks.Mesh(Fall, 16, 9, 1, false).ColumnsEnd);
        Assert.Throws<ArgumentOutOfRangeException>(() => FrozenFallLooks.Mesh(Fall, 1, 9, 1, true));
        Assert.Throws<ArgumentOutOfRangeException>(() => FrozenFallLooks.Mesh(Fall, 16, 33, 1, true));
    }

    private static (double, double, double) Cross((double X, double Y, double Z) u, (double X, double Y, double Z) v) =>
        (u.Y * v.Z - u.Z * v.Y, u.Z * v.X - u.X * v.Z, u.X * v.Y - u.Y * v.X);

    /// <summary>
    /// Relecture indépendante de la PR #387 : la chute du dehors et le rideau de la grotte basculent au même seuil (gel arrondi au pas, dans
    /// la règle elle-même) ; la glace du dehors suit la même règle en solo et en réseau (0 dans l'Envers).
    /// </summary>
    [Fact]
    public void Meme_seuil_dehors_et_dans_la_grotte_et_meme_glace_en_solo_et_en_reseau()
    {
        foreach (double raw in new[] { 0.0, 0.47, 0.474, 0.475, 0.48, 0.49, 0.499, 0.5, 0.6, 1.0 })
        {
            float step = (float)FrozenFallLooks.Stepped(raw);   // ce que fait WaterfallFlow avant ShowIce
            Assert.Equal(FrozenFallLooks.WaterShown(step), FrozenFallLooks.WaterShown(raw));   // le rideau de la grotte lit le gel brut
            Assert.Equal(FrozenFallLooks.CurtainShown(step), FrozenFallLooks.CurtainShown(raw));
            Assert.Equal(FrozenFallLooks.CurtainShown(step), FrozenFallLooks.Mesh(Fall, 16, 9, raw, true).CurtainEnd > 0);   // et la glace dessinée
            Assert.NotEqual(FrozenFallLooks.WaterShown(raw), FrozenFallLooks.CurtainShown(raw));
        }
        Assert.True(FrozenFallLooks.CurtainShown(0.48));   // arrondi à 0,5 : rideau, dehors comme dedans
        Assert.True(FrozenFallLooks.WaterShown(0.47));     // arrondi à 0,45 : encore de l'eau
        SeasonState winter = SeasonCalendar.AtUtc(Essai);
        Assert.Equal(1f, FrozenFallLooks.OutsideIce(winter, false));
        Assert.Equal(0f, FrozenFallLooks.OutsideIce(winter, true));
        Assert.Equal(0f, FrozenFallLooks.OutsideIce(null, false));
        string season = File.ReadAllText(Root("unity", "Assets", "EdS", "Game", "SeasonView.cs"));
        Assert.Contains("OutsideIce = FrozenFallLooks.OutsideIce(state, envers);", season);
        Assert.Contains("public float OutsideIce => FrozenFallLooks.OutsideIce(World.CivilSeason, World.Definition?.Envers == true);",
            File.ReadAllText(Root("src", "EdS.Runtime", "AdventureSession.Winter.cs")));
    }

    [Fact]
    public void Rideau_de_la_grotte_en_chute_tournee_vers_l_interieur()
    {
        // Une porte sur le bord sud de la grotte : on sort vers −z. La lèvre est dehors, le rideau retombe vers l'intérieur.
        Waterfall curtain = FrozenFallLooks.CaveCurtain("porte", 0, -4, 0, -1, 6);
        Assert.Equal((0.0, -4 - FrozenFallLooks.CaveBack), (curtain.X, curtain.Z));
        Assert.Equal((0.0, 1.0), (curtain.OutX, curtain.OutZ));
        Assert.Equal((FrozenFallLooks.CaveWidth, 6.0, 0.0), (curtain.Width, curtain.Lip, curtain.Inset));
        Assert.True(curtain.FootZ < -4, "le pied reste devant l'ouverture, hors des salles");
        FrozenFallMesh m = FrozenFallLooks.Mesh(curtain, 10, 6, 1, false);
        Assert.True(m.CurtainEnd > 0 && m.ColumnsEnd > m.CurtainEnd);
        Assert.Throws<ArgumentNullException>(() => FrozenFallLooks.CaveCurtain(null!, 0, 0, 0, -1, 6));
        Assert.Throws<ArgumentOutOfRangeException>(() => FrozenFallLooks.CaveCurtain("porte", 0, 0, 0, -1, 0));
    }

    [Fact]
    public void Branche_dans_unity()
    {
        string Unity(string file) => File.ReadAllText(Root("unity", "Assets", "EdS", "Game", file));
        string flow = Unity("WaterfallFlow.cs"), cascade = Unity("SpaceView.Cascade.cs"), cave = Unity("SpaceView.Cave.cs"), season = Unity("SeasonView.cs");
        // La chute du dehors : la nappe d'eau se cache, la glace se refait au pas du gel, hors de l'image courante (Update sans allocation).
        string update = flow.Substring(flow.IndexOf("private void Update()", StringComparison.Ordinal));
        update = update.Substring(0, update.IndexOf("private void OnDestroy()", StringComparison.Ordinal));
        Assert.Contains("float step = (float)FrozenFallLooks.Stepped(freeze);", update);
        Assert.Contains("if (_iced != step) ShowIce(step);", update);
        Assert.Contains("WaterRenderer.enabled = FrozenFallLooks.WaterShown(step);", flow);
        Assert.Contains("FrozenFallLooks.Mesh(Fall, Segments, Columns, step, Mound)", flow);
        Assert.Contains("flow.WaterRenderer = renderer;", cascade);
        Assert.Contains("flow.Columns = FrozenFallLooks.Columns(tier);", cascade);
        Assert.Contains("flow.Foot = sunk;", cascade);
        // Le rideau de la grotte : suit la glace du dehors, même à l'abri.
        Assert.Contains("FrozenFallLooks.CaveCurtain(door.Id, door.X, door.Z, facing.OutX, facing.OutZ, h)", cave);
        Assert.Contains("FrozenFallLooks.CurtainShown(SeasonView.OutsideIce)", cave);
        Assert.Contains("OutsideIce = adventure.OutsideIce;", season);
                Assert.Contains("OutsideIce = 0f;", season);
    }
}
