using System.Reflection;
using System.Text.RegularExpressions;
using EdS.Runtime;

namespace EdS.Data.Tests;

/// <summary>
/// V3.23.19 (essai en jeu du 18 décembre 2026, 14 h 40, PC de Damien, écran de 1456 × 819) : le menu « Éclats du Seuil » de l'éditeur
/// dépassait l'écran (83 entrées à la racine) ; les essais sont rangés dans « Essais/… » et les mesures dans « Mesures/… ». Et la cascade de
/// glace sculptée (V3.23.17) restait en formes simples dans le jeu construit faute de matière : toute construction prépare d'abord ce qui
/// manque. Outils de l'éditeur seulement : lus dans le dépôt (Unity les compile, pas ces tests).
/// </summary>
[Trait("Category", "World")]
public sealed class V32319MenuTests
{
    private const string Racine = "Éclats du Seuil/";

    private static string Root(params string[] path) => Path.Combine(new[] { Lot93UnityPackageTests.Root }.Concat(path).ToArray());

    private static readonly Regex MenuItem = new("\\[MenuItem\\(\"([^\"]+)\"(?:, (false|true), (-?\\d+))?\\)\\]", RegexOptions.Compiled);

    /// <summary>Toutes les entrées de menu des scripts de Unity : (chemin, priorité ou null, fichier).</summary>
    private static List<(string Path, int? Priority, string File)> Entries() =>
        Directory.GetFiles(Root("unity", "Assets"), "*.cs", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal)
            .SelectMany(f => MenuItem.Matches(File.ReadAllText(f)).Select(m =>
                (m.Groups[1].Value, m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : (int?)null, Path.GetFileName(f))))
            .ToList();

    private static List<(string Path, int? Priority, string File)> Ours() => Entries().Where(e => e.Path.StartsWith(Racine, StringComparison.Ordinal)).ToList();

    [Fact]
    public void La_racine_du_menu_tient_dans_l_ecran()
    {
        var ours = Ours();
        Assert.True(ours.Count >= 80, "entrées trouvées : " + ours.Count);   // 83 au 18 décembre 2026 : aucune perdue en route
        List<string> direct = ours.Select(e => e.Path.Substring(Racine.Length).Split('/')[0]).Distinct().ToList();
        // 819 px de haut, une ligne de menu fait environ 22 px : 20 entrées au plus (18 aujourd'hui), séparateurs compris.
        Assert.True(direct.Count <= 20, "entrées directes : " + direct.Count + " (" + string.Join(" | ", direct) + ")");
        Assert.Contains("Essais", direct);
        Assert.Contains("Mesures", direct);
        // Aucun essai à la racine.
        Assert.DoesNotContain(direct, d => d.StartsWith("Essai ", StringComparison.Ordinal));
        Assert.All(ours.Where(e => Path.GetFileName(e.File).EndsWith("Trial.cs", StringComparison.Ordinal)),
            e => Assert.StartsWith(Racine + "Essais/", e.Path, StringComparison.Ordinal));
        // Chaque sous-menu tient aussi dans l'écran.
        foreach (var group in ours.Select(e => e.Path).GroupBy(p => p.Substring(0, p.LastIndexOf('/'))))
            Assert.True(group.Count() <= 20, group.Key + " : " + group.Count());
        List<string> essais = ours.Select(e => e.Path).Where(p => p.StartsWith(Racine + "Essais/", StringComparison.Ordinal))
            .Select(p => p.Substring((Racine + "Essais/").Length).Split('/')[0]).Distinct().ToList();
        // V3.28.1 : « Dessous » est le vingt et unième (462 px sur les 819 de l'écran) ; au-delà de 24, regrouper.
        Assert.True(essais.Count is >= 10 and <= 24, "sous-menus des essais : " + essais.Count);
    }

    [Fact]
    public void Les_commandes_principales_restent_en_haut()
    {
        var ours = Ours();
        // Chaque entrée a sa priorité : l'ordre ne dépend plus de l'ordre de chargement des scripts.
        Assert.All(ours, e => Assert.True(e.Priority.HasValue, e.Path + " (" + e.File + ") sans priorité"));
        string[] main = { "Construire le jeu pour ce PC", "Régler le projet pour ce PC", "Préparer l'essai de style", "Préparer et lancer l'essai",
            "Lancer l'essai (déjà préparé)", "Vérifier l'essai", "Sauvegarder le dossier des ressources" };
        var byPath = ours.ToDictionary(e => e.Path, e => e.Priority!.Value);   // un chemin en double ferait échouer ici
        for (int i = 0; i < main.Length; i++)
        {
            Assert.True(byPath.ContainsKey(Racine + main[i]), main[i]);
            Assert.Equal(i, byPath[Racine + main[i]]);
        }
        Assert.All(ours.Where(e => !main.Any(m => e.Path == Racine + m)), e => Assert.True(e.Priority > main.Length + 10, e.Path));
        // Les essais après tout le reste, les mesures avant eux.
        int lastTool = ours.Where(e => !e.Path.Contains("/Essais/", StringComparison.Ordinal)).Max(e => e.Priority!.Value);
        Assert.All(ours.Where(e => e.Path.Contains("/Essais/", StringComparison.Ordinal)), e => Assert.True(e.Priority > lastTool, e.Path));
        // Un chemin n'est jamais à la fois une entrée et un sous-menu ; aucun raccourci de Unity (« %x », « #x », « &x », « _x ») par mégarde.
        var paths = ours.Select(e => e.Path).ToList();
        Assert.All(paths, p => Assert.DoesNotContain(paths, q => q.StartsWith(p + "/", StringComparison.Ordinal)));
        Assert.All(paths, p => Assert.DoesNotMatch(" [%#&_]\\S*$", p));
    }

    [Fact]
    public void Les_guides_citent_les_nouveaux_chemins()
    {
        string unity = File.ReadAllText(Root("docs", "UNITY.md"));
        int start = unity.IndexOf("## Menu « Éclats du Seuil » rangé", StringComparison.Ordinal);
        string section = unity.Substring(start);
        section = section.Substring(0, section.IndexOf("\n## ", 3, StringComparison.Ordinal));
        string[] lines = section.Split('\n');
        // Chaque entrée est décrite à sa place, avec son libellé entier : essais dans la ligne de leur sous-menu, mesures dans la ligne
        // « Mesures », les autres dans la liste de la racine.
        string rootList = section.Substring(section.IndexOf("La racine n'a plus", StringComparison.Ordinal));
        rootList = rootList.Substring(0, rootList.IndexOf("**Mesures**", StringComparison.Ordinal));
        string mesures = lines.Single(l => l.Contains("**Mesures** →", StringComparison.Ordinal));
        foreach (var e in Ours())
        {
            string[] parts = e.Path.Substring(Racine.Length).Split('/');
            string label = parts[^1];
            if (parts[0] == "Essais")
            {
                string row = lines.Single(l => l.StartsWith("| " + parts[1] + " |", StringComparison.Ordinal));
                Assert.Contains(label, row.Substring(row.LastIndexOf('|', row.Length - 2)), StringComparison.Ordinal);
            }
            else if (parts[0] == "Mesures") Assert.Contains(label, mesures, StringComparison.Ordinal);
            else Assert.Contains(label + " ;", rootList, StringComparison.Ordinal);
        }
        // Les guides vivants (pas les comptes rendus d'essais passés ni l'historique des plans) ne citent plus les anciens noms, sous
        // aucune forme (« Éclats du Seuil → Essai des … », « menu « Essai des … » », « menu Essai des … », tableau d'un guide).
        var old = new Regex("Essai (de la |des |du )(nuit|météo|journée du village|PNJ qui|chemins|boutiques|fêtes|saisons|animaux|bêtes qui|événements|Seuil qui|suites du Seuil|compagnon)"
            + "|(menu|→)\\W{0,6}Essai automatique|Éclats du Seuil → (Rapport du catalogue|Construire le jeu de mesure|Analyser le relevé)");
        foreach (string guide in new[] { "UNITY.md", "PERFS.md", "ESSAI_V1.10.md", "MONDE.md" })
        {
            string text = File.ReadAllText(Root("docs", guide));
            if (guide == "UNITY.md") text = text.Remove(start, section.Length);   // la table de correspondance garde les anciens noms
            Match found = old.Match(text);
            Assert.False(found.Success, guide + " : « " + (found.Success ? text.Substring(Math.Max(0, found.Index - 40), Math.Min(100, text.Length - Math.Max(0, found.Index - 40))) : "") + " »");
        }
        Assert.Contains("Éclats du Seuil → Essais → Automatique → Parcours complet", File.ReadAllText(Root("docs", "PERFS.md")), StringComparison.Ordinal);
    }

    /// <summary>
    /// Les familles de la préparation avant construction (<c>EdsStyle.Construction.cs</c>) : (nom, dossier, étape). Une famille peut avoir un
    /// contrôle de plus (quatrième argument, revue Codex de la PR #406 : l'avatar Humanoid des villageois), pris en compte ici.
    /// </summary>
    private static List<(string Name, string Folder, string Step)> BuildKits()
    {
        string source = File.ReadAllText(Root("unity", "Assets", "EdS", "Editor", "EdsStyle.Construction.cs"));
        Assembly runtime = typeof(IceFallLooks).Assembly;
        return Regex.Matches(source, "new BuildKit\\(\"([^\"]+)\", (\\w+)\\.(\\w+), (\\w+)(?:, \\w+)?\\)").Select(m =>
        {
            Type type = runtime.GetType("EdS.Runtime." + m.Groups[2].Value) ?? throw new InvalidOperationException(m.Groups[2].Value);
            FieldInfo field = type.GetField(m.Groups[3].Value) ?? throw new InvalidOperationException(m.Value);
            return (m.Groups[1].Value, (string)field.GetRawConstantValue()!, m.Groups[4].Value);
        }).ToList();
    }

    [Fact]
    public void Toute_famille_chargee_par_son_nom_est_preparee_avant_la_construction()
    {
        var kits = BuildKits();
        Assert.True(kits.Count >= 17, "familles : " + kits.Count);
        // Chaque modèle de Assets/EdS/Modeles/Resources est dans le dossier d'une famille préparée.
        string unity = Root("unity");
        foreach (string fbx in Directory.GetFiles(Root("unity", "Assets", "EdS", "Modeles", "Resources"), "*.fbx", SearchOption.AllDirectories))
        {
            string asset = Path.GetRelativePath(unity, fbx).Replace('\\', '/');
            Assert.True(kits.Any(k => asset.StartsWith(k.Folder + "/", StringComparison.Ordinal)), asset + " : aucune famille ne le prépare avant la construction");
        }
        // Chaque étape « …Pieces(notes) » de « Préparer l'essai de style » (familles sans catalogue) est reprise.
        string style = File.ReadAllText(Root("unity", "Assets", "EdS", "Editor", "EdsStyle.cs"));
        string prepare = style.Substring(style.IndexOf("internal static bool Prepare(bool showReport)", StringComparison.Ordinal));
        prepare = prepare.Substring(0, prepare.IndexOf("\n        }\n", StringComparison.Ordinal));
        List<string> steps = Regex.Matches(prepare, "^\\s+(\\w+(?:Pieces|Piece|Model))\\(notes\\);", RegexOptions.Multiline).Select(m => m.Groups[1].Value).ToList();
        Assert.Contains("IceFallPiece", steps);
        Assert.Equal(steps.OrderBy(s => s, StringComparer.Ordinal), kits.Select(k => k.Step).Distinct().OrderBy(s => s, StringComparer.Ordinal));
        // La cascade de glace (V3.23.17) : son dossier, son modèle et ses deux textures sont dans le dépôt.
        var cascade = kits.Single(k => k.Step == "IceFallPiece");
        Assert.Equal(IceFallLooks.AssetFolder, cascade.Folder);
        foreach (string file in new[] { IceFallLooks.Model + ".fbx", IceFallLooks.Model + "_couleur.jpg", IceFallLooks.Model + "_normale.png" })
            Assert.True(File.Exists(Path.Combine(unity, cascade.Folder, file)), file);
    }

    [Fact]
    public void Les_constructions_preparent_ce_qui_manque()
    {
        string Editor(string file) => File.ReadAllText(Root("unity", "Assets", "EdS", "Editor", file));
        string pc = Editor("EdsPcBuild.cs"), hook = Editor("EdsBuildPreparation.cs"), prep = Editor("EdsStyle.Construction.cs");
        // PC (et jeu de mesure) : avant le rangement des étagères et la construction.
        string build = pc.Substring(pc.IndexOf("private static void Build(bool profiled)", StringComparison.Ordinal));
        int prepared = build.IndexOf("EdsStyle.PrepareForBuild();", StringComparison.Ordinal);
        Assert.True(prepared > 0);
        Assert.True(prepared > build.IndexOf("if (step != PcBuildStep.Build)", StringComparison.Ordinal), "après le choix de la cible");
        Assert.True(prepared < build.IndexOf("EdsShelves.Shelve();", StringComparison.Ordinal));
        Assert.True(prepared < build.IndexOf("BuildPipeline.BuildPlayer(", StringComparison.Ordinal));
        // Fenêtre de construction (téléphone compris) : la préparation, puis la construction par défaut.
        Assert.Contains("BuildPlayerWindow.RegisterBuildPlayerHandler(BuildFromWindow);", hook, StringComparison.Ordinal);
        string window = hook.Substring(hook.IndexOf("private static void BuildFromWindow(", StringComparison.Ordinal));
        Assert.True(window.IndexOf("EdsStyle.PrepareForBuild();", StringComparison.Ordinal)
            < window.IndexOf("BuildPlayerWindow.DefaultBuildMethods.BuildPlayer(options);", StringComparison.Ordinal));
        // Toute autre construction : vérification seule (rien n'est réimporté pendant la construction).
        string preprocess = hook.Substring(hook.IndexOf("public void OnPreprocessBuild(", StringComparison.Ordinal));
        Assert.Contains("EdsStyle.MissingForBuild()", preprocess, StringComparison.Ordinal);
        Assert.DoesNotContain("PrepareForBuild", preprocess, StringComparison.Ordinal);
        // Même règle que le jeu (SpaceView.Dressed) pour dire qu'un modèle n'a pas ses matières ; rien sans Assets/Style.
        Assert.Contains("!SpaceView.Wears(model)", prep, StringComparison.Ordinal);
        string cave = File.ReadAllText(Root("unity", "Assets", "EdS", "Game", "SpaceView.Cave.cs"));
        Assert.Contains("if (Wears(model)) return model;", cave, StringComparison.Ordinal);
        Assert.Contains("if (!AssetDatabase.IsValidFolder(Root))", prep, StringComparison.Ordinal);
        // Une famille déjà prête n'est pas refaite ; l'aurochs seulement s'il manque au catalogue.
        Assert.Contains("if (bare.Count == 0) return false;", prep, StringComparison.Ordinal);
        // Relecture indépendante de la PR #391 : une étape qui échoue ne bloque pas la construction ; une famille restée sans matière
        // n'est pas refaite à chaque construction de la session.
        string prepare = prep.Substring(prep.IndexOf("internal static List<string> PrepareForBuild()", StringComparison.Ordinal));
        prepare = prepare.Substring(0, prepare.IndexOf("private const string BareKey", StringComparison.Ordinal));
        Assert.Contains("changed |= PrepareKitForBuild(kit, notes);", prepare.Substring(prepare.IndexOf("try", prepare.IndexOf("foreach (BuildKit kit", StringComparison.Ordinal), StringComparison.Ordinal)), StringComparison.Ordinal);
        Assert.Equal(5, Regex.Matches(prepare, "catch \\(System.Exception e\\)").Count);   // V3.23.21 : la teinte de la cascade a la sienne ; essai du 28 décembre 2026 : la brume aussi
        Assert.Contains("if (SessionState.GetString(BareKey + kit.Name, \"\") == BareMark(kit.Folder, bare)) return false;", prep, StringComparison.Ordinal);
        Assert.Contains("SessionState.SetString(BareKey + kit.Name, BareMark(kit.Folder, still));", prep, StringComparison.Ordinal);
        // Revue Codex de la PR #391 : la marque tient compte du chemin et de l'empreinte de chaque texture du dossier (une texture renommée
        // en « _couleur » ou modifiée relance l'étape), et de l'empreinte des modèles sans matière ; pas d'un simple nombre de textures.
        string mark = prep.Substring(prep.IndexOf("private static string BareMark(", StringComparison.Ordinal));
        mark = mark.Substring(0, mark.IndexOf("\n        }\n", StringComparison.Ordinal));
        Assert.Contains("FindAssets(\"t:Texture2D\", new[] { folder })", mark, StringComparison.Ordinal);
        Assert.Contains("textures.Select(p => p + \"=\" + AssetDatabase.GetAssetDependencyHash(p))", mark, StringComparison.Ordinal);
        Assert.Contains("bare.OrderBy(p => p, System.StringComparer.Ordinal).Select(p => p + \"=\" + AssetDatabase.GetAssetDependencyHash(p))", mark, StringComparison.Ordinal);
        Assert.DoesNotContain(".Length", mark, StringComparison.Ordinal);
        Assert.DoesNotContain("FindAssets(\"t:Texture2D\"", prep.Replace(mark, ""), StringComparison.Ordinal);   // une seule façon de marquer
        Assert.Contains("if (catalog == null || catalog.Aurochs != null) return false;", prep, StringComparison.Ordinal);
    }
}
