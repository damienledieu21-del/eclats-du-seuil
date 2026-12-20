using EdS.Runtime;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23.25 (essai automatique du 19 décembre 2026, « Marais — roselières » et « Campagne — déversoir des égouts ») : un arbre entre la
/// caméra et le héros passait à 25 % comme un mur, et son feuillage en couches couvrait encore la moitié de l'écran. Règles sans Unity :
/// genre de chaque matière, opacité selon le genre et la distance, maintien contre le clignotement, retour progressif.
/// </summary>
[Trait("Category", "Runtime")]
public class V32325FeuillageTests
{
    [Theory]
    [InlineData("saule_Feuillage", null, false, true, FadeKind.Foliage)]
    [InlineData("Leaves_Mat", null, false, true, FadeKind.Foliage)]
    [InlineData("Ivy_Leaves", null, false, false, FadeKind.Solid)]           // relecture de la PR #397 : lierre d'un mur, hors plante : solide
    [InlineData("rock_leaf_moss", "rock_leaf_moss_diff", false, false, FadeKind.Solid)]   // mousse sur un rocher : solide
    [InlineData("Wood_atlas", "tree_wood", false, true, FadeKind.Plant)]     // arbre d'un seul atlas « Wood » : plante, pas solide
    [InlineData("bois", null, false, true, FadeKind.Plant)]
    [InlineData("system_atlas", null, false, true, FadeKind.Plant)]          // « stem » dans « system » ne fait pas une écorce
    [InlineData("chene_Ecorce (arbres)", null, false, true, FadeKind.Solid)]
    [InlineData("chene_Feuillage (arbres)", null, false, true, FadeKind.Foliage)]
    [InlineData("Material_0", "willow_leaf_diffuse", false, true, FadeKind.Foliage)]
    [InlineData("Pine_Needles", null, false, true, FadeKind.Foliage)]
    [InlineData("twigs", null, false, true, FadeKind.Foliage)]
    [InlineData("Material_0", null, true, true, FadeKind.Foliage)]           // découpé par la transparence dans un arbre : feuilles
    [InlineData("Material_0", null, true, false, FadeKind.Solid)]            // découpé hors d'une plante (grille, toile) : solide
    [InlineData("chene_Ecorce", null, false, true, FadeKind.Solid)]          // on devine le tronc
    [InlineData("Tree_Bark", null, false, true, FadeKind.Solid)]
    [InlineData("Material_0", "tree_trunk_col", false, true, FadeKind.Solid)]
    [InlineData("Material_0", "tripo_texture", false, true, FadeKind.Plant)] // feuilles et tronc dans une seule matière
    [InlineData(null, null, false, true, FadeKind.Plant)]
    [InlineData("Rock_01", "rock_diff", false, false, FadeKind.Solid)]
    [InlineData("Wall", null, false, false, FadeKind.Solid)]
    public void Genre_d_une_matiere(string? material, string? texture, bool clip, bool plant, FadeKind expected) =>
        Assert.Equal(expected, OccluderRules.KindOf(material, texture, clip, plant));

    [Fact]
    public void Les_murs_et_rochers_gardent_leurs_25_pour_cent()
    {
        // Retenu par Damien à la relecture de la PR #97 : inchangé, à toute distance.
        foreach (double d in new[] { 0.0, 2.0, 5.0, 50.0, double.NaN })
            Assert.Equal(OccluderRules.FadeAlpha, OccluderRules.FadeAlphaFor(FadeKind.Solid, d));
        Assert.Equal(0.25, OccluderRules.FadeAlpha);
    }

    [Fact]
    public void Le_feuillage_disparait_tout_pres_et_reste_tres_leger_de_loin()
    {
        Assert.Equal(0, OccluderRules.FadeAlphaFor(FadeKind.Foliage, 0));
        Assert.Equal(0, OccluderRules.FadeAlphaFor(FadeKind.Foliage, OccluderRules.NearDistance));
        Assert.Equal(OccluderRules.FoliageFarAlpha, OccluderRules.FadeAlphaFor(FadeKind.Foliage, OccluderRules.FarDistance), 9);
        Assert.Equal(OccluderRules.FoliageFarAlpha, OccluderRules.FadeAlphaFor(FadeKind.Foliage, 100), 9);
        Assert.Equal(OccluderRules.FoliageFarAlpha / 2, OccluderRules.FadeAlphaFor(FadeKind.Foliage, 6.5), 9);
        Assert.Equal(0, OccluderRules.FadeAlphaFor(FadeKind.Foliage, double.NaN));
        // Quatre couches de feuilles (sans écriture de profondeur) loin : moins d'un quart de l'image couvert, contre 68 % à 25 %.
        double far = OccluderRules.FadeAlphaFor(FadeKind.Foliage, 50);
        Assert.True(1 - System.Math.Pow(1 - far, 4) < 0.25);
        Assert.True(1 - System.Math.Pow(1 - OccluderRules.FadeAlpha, 4) > 0.6);
    }

    [Fact]
    public void Un_arbre_d_une_seule_matiere_est_plus_efface_qu_un_mur_mais_se_devine()
    {
        double near = OccluderRules.FadeAlphaFor(FadeKind.Plant, 1), far = OccluderRules.FadeAlphaFor(FadeKind.Plant, 30);
        Assert.Equal(OccluderRules.PlantNearAlpha, near, 9);
        Assert.Equal(OccluderRules.PlantFarAlpha, far, 9);
        Assert.True(near > 0 && near < far && far < OccluderRules.FadeAlpha);
        // Croissant avec la distance, sans saut, pour chaque genre.
        foreach (FadeKind kind in new[] { FadeKind.Solid, FadeKind.Plant, FadeKind.Foliage })
        {
            double before = -1;
            for (double d = 0; d <= 15; d += 0.25)
            {
                double a = OccluderRules.FadeAlphaFor(kind, d);
                Assert.InRange(a, 0, OccluderRules.FadeAlpha);
                Assert.True(a >= before);
                Assert.True(before < 0 || a - before < 0.01);
                before = a;
            }
        }
    }

    [Fact]
    public void Opacite_affichee_entre_le_plein_et_l_efface()
    {
        Assert.Equal(1, OccluderRules.Mix(1, 0.06), 9);
        Assert.Equal(0.06, OccluderRules.Mix(0, 0.06), 9);
        Assert.Equal(0.625, OccluderRules.Mix(0.5, 0.25), 9);
        Assert.Equal(0, OccluderRules.Mix(0, 0), 9);                   // décor au-dessus : plus dessiné
        Assert.False(OccluderRules.Shown(OccluderRules.Mix(0, OccluderRules.FadeAlphaFor(FadeKind.Foliage, 1))));
        Assert.True(OccluderRules.Shown(OccluderRules.Mix(0, OccluderRules.FadeAlphaFor(FadeKind.Plant, 1))));
        Assert.Equal(1, OccluderRules.Mix(double.NaN, 0.2), 9);
        Assert.Equal(1, OccluderRules.Mix(3, 0.2), 9);
        Assert.Equal(0.2, OccluderRules.Mix(-1, 0.2), 9);
    }

    [Fact]
    public void Effacement_rapide_et_retour_progressif()
    {
        // Un quart de seconde pour s'effacer, une demi-seconde pour revenir, sans dépasser.
        double p = 1;
        for (int i = 0; i < 5; i++) p = OccluderRules.Advance(p, true, 0.05);
        Assert.Equal(0, p, 9);
        for (int i = 0; i < 5; i++) p = OccluderRules.Advance(p, false, 0.05);
        Assert.Equal(0.5, p, 9);
        for (int i = 0; i < 5; i++) p = OccluderRules.Advance(p, false, 0.05);
        Assert.Equal(1, p, 9);
        Assert.Equal(1, OccluderRules.Advance(1, false, 10), 9);
        Assert.Equal(0.4, OccluderRules.Advance(0.4, true, -1), 9);   // temps négatif : rien ne bouge
        Assert.Equal(1, OccluderRules.Advance(double.NaN, false, 0.1), 9);
        Assert.True(OccluderRules.ReturnSpeed < OccluderRules.FadeSpeed);
    }

    [Fact]
    public void Au_bord_de_la_ligne_de_vue_le_decor_ne_clignote_pas()
    {
        // Le décor cache le héros une image sur deux (au bord) : il reste effacé tant que le maintien dure.
        double held = 0, p = 1;
        int shownFull = 0;
        for (int i = 0; i < 40; i++)
        {
            bool now = i % 2 == 0;
            bool masks = OccluderRules.Held(now, held);
            held = OccluderRules.Hold(now, held, 0.05);
            p = OccluderRules.Advance(p, masks, 0.05);
            Assert.True(masks);
            if (p >= 1) shownFull++;
        }
        Assert.Equal(0, shownFull);
        // Il ne le cache plus : le maintien finit en 0,3 s, puis le retour se fait.
        int frames = 0;
        while (OccluderRules.Held(false, held))
        {
            held = OccluderRules.Hold(false, held, 0.05);
            frames++;
            Assert.True(frames < 100);
        }
        Assert.InRange(frames, 5, 6);   // 0,25 s restantes à 0,05 s par image (arrondi des doubles)
        Assert.Equal(0, OccluderRules.Hold(false, 0.01, 1));
        Assert.Equal(OccluderRules.MaskHold, OccluderRules.Hold(true, 0, 0.05));
        Assert.Equal(0, OccluderRules.Hold(false, double.NaN, 0.05));
        Assert.False(OccluderRules.Held(false, 0));
    }

    [Fact]
    public void Les_arbres_de_l_atelier_ont_un_vrai_fondu_et_gardent_leur_ombre()
    {
        // Relecture indépendante de la PR #397 : le shader « EdS/Feuillage » (sans « _Surface ») sait se fondre, par défaut plein comme avant.
        string game = Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game");
        string shader = File.ReadAllText(Path.Combine(game, "Feuillage.shader"));
        Assert.Contains("[HideInInspector] _Fade (\"Fondu devant le héros\", Range(0, 1)) = 1", shader);
        Assert.Contains("[HideInInspector] _FadeSrc (\"__fadesrc\", Float) = 1", shader);
        Assert.Contains("[HideInInspector] _FadeDst (\"__fadedst\", Float) = 0", shader);
        Assert.Contains("[HideInInspector] _FadeZWrite (\"__fadezwrite\", Float) = 1", shader);
        Assert.Contains("half _Fade;", shader);
        Assert.Contains("Blend [_FadeSrc] [_FadeDst]", shader);
        Assert.Contains("ZWrite [_FadeZWrite]", shader);
        Assert.Contains("return half4(color.rgb, saturate(_Fade));", shader);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(shader, "Blend \\[_FadeSrc\\]"));   // la passe éclairée seule
        string view = File.ReadAllText(Path.Combine(game, "SpaceView.cs"));
        Assert.Contains("copies[m] = copy = leaf ? LeafFade(m) : Transparent(m);", view);
        Assert.Contains("m.SetFloat(FadeId, mix);", view);
        Assert.Contains("UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly", view);
        Assert.Contains("Show(o, i, shown, !hidden);", view);
        Assert.DoesNotContain("r.enabled = shown && o.WasEnabled[i]", view);
    }

    [Fact]
    public void Les_copies_en_usage_suivent_la_saison_et_la_lueur()
    {
        // Revue Codex de la PR #397 : un arbre qui reste effacé pendant un changement de saison ou de lueur ne garde pas l'ancienne
        // texture (ni l'ancienne ombre découpée) : TreeSeason et TreeGlow avancent la version, la coupe resynchronise les copies en usage.
        string game = Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game");
        string trees = File.ReadAllText(Path.Combine(game, "SpaceView.Trees.cs"));
        string view = File.ReadAllText(Path.Combine(game, "SpaceView.cs"));
        int season = trees.IndexOf("private void TreeSeason(int season)", System.StringComparison.Ordinal);
        int glow = trees.IndexOf("private void TreeGlow(float lamps)", System.StringComparison.Ordinal);
        Assert.True(season > 0 && glow > season);
        Assert.Contains("_leafVersion++;", trees.Substring(season, glow - season));
        int glowEnd = trees.IndexOf("\n        }", glow, System.StringComparison.Ordinal);
        Assert.True(glowEnd > glow);
        string glowBody = trees.Substring(glow, glowEnd - glow);
        Assert.Contains("_leafVersion++;", glowBody);
        int shownAt = glowBody.IndexOf("_shownTreeGlow = lamps;", System.StringComparison.Ordinal);
        int bumpAt = glowBody.IndexOf("_leafVersion++;", System.StringComparison.Ordinal);
        Assert.True(shownAt >= 0 && bumpAt >= 0 && shownAt < bumpAt);
        Assert.Contains("if (o.HasLeaf && o.Clearing && o.LeafVersion != _leafVersion) SyncLeaves(o, _leafVersion);", view);
        Assert.Contains("if (!clear) o.LeafVersion = -1;", view);
        Assert.Contains("o.HasLeaf |= leaf;", view);
        // La resynchronisation se fait après la mise en transparence de l'image (les copies sont en place avant le rendu).
        int applyAt = view.IndexOf("ApplyFade(o, hidden, distance, deltaTime);", System.StringComparison.Ordinal);
        int syncAt = view.IndexOf("SyncLeaves(o, _leafVersion);", System.StringComparison.Ordinal);
        Assert.True(applyAt >= 0 && syncAt >= 0 && applyAt < syncAt);
    }

    [Fact]
    public void Passage_cache_transparent_lisse()
    {
        // Revue Codex de la PR #397 : « hidden » qui change (sortie de dessous un toit, caméra sous une poutre) ne fait plus sauter l'opacité.
        string view = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "SpaceView.cs"));
        Assert.Contains("public float HideMix;", view);
        Assert.Contains("ApplyFade(o, hidden, distance, deltaTime);", view);
        Assert.Contains("o.HideMix = clear ? Mathf.MoveTowards(o.HideMix, hideTarget, deltaTime * 4f) : hideTarget;", view);
        Assert.Contains("float solidFloor = (float)OccluderRules.FadeAlphaFor(FadeKind.Solid, distance) * keep;", view);
        Assert.DoesNotContain("hidden ? 0f : (float)OccluderRules.FadeAlphaFor", view);
    }

    [Fact]
    public void Distance_a_une_boite()
    {
        Assert.Equal(0, OccluderRules.DistanceToBox((0, 0, 0), (-1, -1, -1), (1, 1, 1)));
        Assert.Equal(2, OccluderRules.DistanceToBox((3, 0, 0), (-1, -1, -1), (1, 1, 1)), 9);
        Assert.Equal(5, OccluderRules.DistanceToBox((4, 5, 0), (-1, -1, -1), (1, 1, 1)), 9);   // 3-4-5
        Assert.Equal(1, OccluderRules.DistanceToBox((0, 0, -2), (-1, -1, -1), (1, 1, 1)), 9);
    }
}
