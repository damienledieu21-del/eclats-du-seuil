using System.Text.RegularExpressions;
using EdS.Runtime;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23.18 (essai de Damien du 18 décembre 2026 à 14 h 28, photo : le héros Bastion porte le pavois des hautes pierres et la lame de la
/// tour ; le bouclier est dédoublé, un grand pavois tenu devant et un écu pointu qui le traverse en biais) : un seul bouclier sur le héros.
/// Règle pure <see cref="HeroKit.ShieldSources"/> (les sources essayées dans l'ordre, la première posée est la seule montrée, celle du
/// corps cachée sinon), reconnaissance des pièces de bouclier du corps et des supports posés, et gardes dans le code Unity (lu ici comme
/// le dépôt le fait pour Unity). Affichage seulement : aucune règle de jeu, donnée, sauvegarde ni journal ne change. Sans Unity.
/// </summary>
[Trait("Category", "Runtime")]
public sealed class V32318BouclierTests
{
    private static string Unity(params string[] path) =>
        File.ReadAllText(Path.Combine(new[] { Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game" }.Concat(path).ToArray())).Replace("\r\n", "\n");

    /// <summary>
    /// Ce que montre le héros, comme <c>GearLook.PlaceShield</c> : chaque source essayée dans l'ordre jusqu'à la première qui se pose
    /// (<paramref name="poses"/> : celles qui se posent sur cette machine) ; le bouclier du corps en plus seulement s'il est cette source.
    /// </summary>
    private static List<HeroKit.ShieldSource> Shown(ShieldLook look, bool bodyHasShield, ISet<HeroKit.ShieldSource> poses)
    {
        HeroKit.ShieldSource? placed = null;
        foreach (HeroKit.ShieldSource source in HeroKit.ShieldSources(look, bodyHasShield))
            if (source == HeroKit.ShieldSource.Body || source == HeroKit.ShieldSource.Simple || poses.Contains(source))
            {
                placed = source;
                break;
            }
        var shown = new List<HeroKit.ShieldSource>();
        if (placed.HasValue && placed != HeroKit.ShieldSource.Body) shown.Add(placed.Value);
        if (bodyHasShield && HeroKit.ShowsBodyShield(placed)) shown.Add(HeroKit.ShieldSource.Body);
        return shown;
    }

    [Fact]
    public void Le_heros_ne_montre_jamais_deux_boucliers()
    {
        var all = new[] { HeroKit.ShieldSource.Kit, HeroKit.ShieldSource.PaladinCopy };
        // Toutes les machines possibles : le kit posé ou non (modèle absent, sans matière, sans main gauche), la copie du paladin posée ou non.
        var machines = new List<HashSet<HeroKit.ShieldSource>>();
        for (int mask = 0; mask < 1 << all.Length; mask++)
            machines.Add(new HashSet<HeroKit.ShieldSource>(all.Where((_, i) => (mask & (1 << i)) != 0)));
        foreach (ShieldLook look in Enum.GetValues<ShieldLook>())
            foreach (bool body in new[] { false, true })
                foreach (HashSet<HeroKit.ShieldSource> poses in machines)
                {
                    List<HeroKit.ShieldSource> shown = Shown(look, body, poses);
                    // Sans bouclier porté, rien ; avec un bouclier porté, exactement un.
                    Assert.Equal(look == ShieldLook.None ? 0 : 1, shown.Count);
                    IReadOnlyList<HeroKit.ShieldSource> sources = HeroKit.ShieldSources(look, body);
                    Assert.Equal(sources.Count, sources.Distinct().Count());
                    // Le bouclier du corps n'est une source que pour un corps qui en a un, et alors toujours la dernière.
                    Assert.Equal(body && look != ShieldLook.None, sources.Contains(HeroKit.ShieldSource.Body));
                    if (body && look != ShieldLook.None) Assert.Equal(HeroKit.ShieldSource.Body, sources[sources.Count - 1]);
                    // La copie du paladin et les formes simples ne s'ajoutent jamais au bouclier d'un corps qui en a un.
                    if (body) Assert.DoesNotContain(HeroKit.ShieldSource.PaladinCopy, sources);
                    if (body) Assert.DoesNotContain(HeroKit.ShieldSource.Simple, sources);
                }
    }

    [Fact]
    public void Le_pavois_sur_le_paladin_cache_l_ecu_du_paladin()
    {
        // Le cas de la photo : le paladin de Mixamo (un écu dans son modèle) porte le pavois des hautes pierres.
        Assert.Equal(ShieldLook.Tower, GearLooks.ShieldOf("item.pavois_des_hautes_pierres"));
        Assert.Equal(WeaponLook.Sword, GearLooks.WeaponOf("item.lame_de_la_tour"));
        Assert.Equal(new[] { HeroKit.ShieldSource.Kit, HeroKit.ShieldSource.Body }, HeroKit.ShieldSources(ShieldLook.Tower, true));
        Assert.False(HeroKit.ShowsBodyShield(HeroKit.ShieldSource.Kit));   // le pavois posé : l'écu du paladin caché
        Assert.True(HeroKit.ShowsBodyShield(HeroKit.ShieldSource.Body));   // pas de pavois du kit : l'écu du paladin reste, seul
        Assert.False(HeroKit.ShowsBodyShield(null));                       // sans bouclier : caché
        Assert.Equal(new[] { HeroKit.ShieldSource.Body }, HeroKit.ShieldSources(ShieldLook.Heater, true));
        Assert.Equal(new[] { HeroKit.ShieldSource.Kit, HeroKit.ShieldSource.PaladinCopy, HeroKit.ShieldSource.Simple }, HeroKit.ShieldSources(ShieldLook.Tower, false));
        Assert.Empty(HeroKit.ShieldSources(ShieldLook.None, true));
        // Même décision que la règle d'avant (UsesKitShield) pour le premier essai.
        foreach (ShieldLook look in Enum.GetValues<ShieldLook>())
            foreach (bool body in new[] { false, true })
                Assert.Equal(HeroKit.UsesKitShield(look, body), HeroKit.ShieldSources(look, body).FirstOrDefault() == HeroKit.ShieldSource.Kit);
    }

    [Fact]
    public void Les_pieces_de_bouclier_du_corps_et_les_supports_poses_sont_reconnus()
    {
        foreach (string name in new[] { "Paladin_J_Nordstrom_Shield", "Shield", "shield_LOD0", "Bouclier", "Knight_Buckler" })
            Assert.True(HeroKit.IsBodyShieldPart(name), name);
        // Ni le corps, ni l'épée, ni les supports posés par GearLook, ni les modèles du kit (ils sont à lui, détruits à chaque changement).
        foreach (string? name in new[] { null, "", "Paladin_J_Nordstrom", "Paladin_J_Nordstrom_Sword", "Bouclier (V3.15.3 · pavois_heros)", "Bouclier (V2.94)",
                     "pavois_heros", "pavois_heros(Clone)", "ecu_heros_leger", "rondache_heros" })
            Assert.False(HeroKit.IsBodyShieldPart(name), name ?? "null");
        foreach (string name in new[] { "Bouclier (V2.94)", "Bouclier (V3.15.3 · ecu_heros)", "Arme (V2.11)", "Arme (V3.15.3 · epee_heros)", "Cape (V3.15.3)", "Cape (V2.11)" })
            Assert.True(HeroKit.IsGearHolder(name), name);
        // Le disque de garde du corps simple (ArenaView, « Bouclier ») et les formes de repli ne sont pas des supports.
        foreach (string? name in new[] { null, "", "Bouclier", "Pavois · cerclage", "Umbo", "Cape", "mixamorig:LeftForeArm" })
            Assert.False(HeroKit.IsGearHolder(name), name ?? "null");
    }

    [Fact]
    public void Unity_pose_un_seul_bouclier_et_garde_cachee_la_piece_du_corps()
    {
        string gear = Unity("GearLook.cs");
        string kit = Unity("GearLook.Heros.cs");
        // Une seule pose : les sources de la règle pure, la première posée rend la main ; le bouclier du corps suit ShowsBodyShield.
        Assert.Contains("HeroKit.ShieldSource? placed = PlaceShield(gear.Shield, gear.ShieldRarity);", gear, StringComparison.Ordinal);
        Assert.Contains("_bodyShieldShown = HeroKit.ShowsBodyShield(placed);", gear, StringComparison.Ordinal);
        Assert.Contains("r.enabled = _bodyShieldShown;", gear, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(gear, @"PlaceShield\(gear\.Shield"));
        // Aucun autre chemin ne pose un bouclier : KitShield, ShieldModel et Shield ne sont appelés que depuis PlaceShield.
        Assert.Single(Regex.Matches(gear + kit, @"(?<!bool )KitShield\(look, rarity\)"));
        Assert.Single(Regex.Matches(gear, @"(?<!bool )ShieldModel\(rarity\)"));
        Assert.Single(Regex.Matches(gear, @"(?<!void )\bShield\(look, rarity\);"));
        Assert.DoesNotContain("ShieldModel(gear.ShieldRarity)", gear, StringComparison.Ordinal);
        // Les pièces du corps, actives ou non, reconnues par la règle pure ; tenues cachées à chaque image (jamais rallumées hors changement).
        Assert.Contains("foreach (Renderer r in body.GetComponentsInChildren<Renderer>(true))", gear, StringComparison.Ordinal);
        Assert.Contains("else if (HeroKit.IsBodyShieldPart(r.name)) _shield.Add(r);", gear, StringComparison.Ordinal);
        Assert.Contains("KeepBodyPiecesHidden();", gear, StringComparison.Ordinal);
        Assert.Contains("if (_shield[i] != null && _shield[i].enabled) _shield[i].enabled = false;", gear, StringComparison.Ordinal);
        Assert.DoesNotContain("_shield[i].enabled = true", gear, StringComparison.Ordinal);
        // Tout support resté d'un habillage précédent est détruit avant d'en poser un nouveau ; tous les supports portent un nom reconnu.
        Assert.Contains("DropStrayHolders();", gear, StringComparison.Ordinal);
        Assert.Contains("if (t != null && t != _body && HeroKit.IsGearHolder(t.name)) Object.Destroy(t.gameObject);", gear, StringComparison.Ordinal);
        Assert.DoesNotContain("new GameObject(\"Bouclier (", gear + kit, StringComparison.Ordinal);
        Assert.DoesNotContain("new GameObject(\"Arme (", gear + kit, StringComparison.Ordinal);
        Assert.DoesNotContain("KitHolder(\"", kit, StringComparison.Ordinal);
        Assert.Equal(2, Regex.Matches(kit, @"KitHolder\(HeroKit\.ShieldHolderPrefix \+").Count);
        // L'épée du corps (celle du paladin) ne se montre que sans arme posée à sa place : jamais deux épées.
        Assert.Contains("_bodySwordShown = sword && _styled && _sword.Count > 0;", gear, StringComparison.Ordinal);
        Assert.Contains("if (gear.Weapon != WeaponLook.None && !_bodySwordShown) Weapon(gear.Weapon, gear.WeaponRarity);", gear, StringComparison.Ordinal);
        // Relevé pour l'essai : une ligne de console à chaque changement d'équipement visible.
        Assert.Contains("Debug.Log(\"Équipement visible (V3.23.18) : bouclier \"", gear, StringComparison.Ordinal);

        // Jamais deux corps du héros : le corps d'avant est défait avec ce qu'il porte avant d'en faire un nouveau.
        string arena = Unity("ArenaView.cs");
        int clear = arena.IndexOf("_gear?.Clear();", StringComparison.Ordinal);
        int drop = arena.IndexOf("if (_player != null) Object.Destroy(_player);", StringComparison.Ordinal);
        int make = arena.IndexOf("_player = Body(combat.PlayerId, PrimitiveType.Capsule", StringComparison.Ordinal);
        Assert.True(clear > 0 && clear < drop && drop < make, "le corps d'avant du héros doit être défait avant le nouveau");
    }
}
