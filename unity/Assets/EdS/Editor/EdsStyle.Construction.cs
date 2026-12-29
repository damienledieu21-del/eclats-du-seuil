using System.Collections.Generic;
using System.Linq;
using EdS.Runtime;
using UnityEditor;
using UnityEngine;

namespace EdS.Game.Editor
{
    public static partial class EdsStyle
    {
        /// <summary>
        /// Une famille de modèles chargée par son nom dans <c>Resources</c> (sans le catalogue), et l'étape qui lui pose ses matières.
        /// <see cref="Ready"/> (facultatif, revue Codex de la PR #406) : ce qu'un modèle de la famille doit avoir en plus de ses matières
        /// pour que le jeu le prenne (les villageois : un avatar Humanoid) ; sans lui, l'étape repasse avant la construction.
        /// </summary>
        private readonly struct BuildKit
        {
            public BuildKit(string name, string folder, System.Action<List<string>> prepare, System.Func<string, bool> ready = null)
            {
                Name = name;
                Folder = folder;
                Prepare = prepare;
                Ready = ready;
            }

            public string Name { get; }

            public string Folder { get; }

            public System.Action<List<string>> Prepare { get; }

            public System.Func<string, bool> Ready { get; }
        }

        /// <summary>
        /// V3.23.19 (essai de Damien du 18 décembre 2026, 14 h 40) : les familles chargées par <c>Resources.Load</c> et écartées par le jeu tant
        /// qu'elles n'ont pas reçu leurs matières (<see cref="SpaceView.Dressed"/>), avec l'étape de « Préparer l'essai de style » qui les leur
        /// pose. Toute nouvelle famille de ce genre s'ajoute ici (un test le vérifie : chaque dossier de modèles de
        /// <c>Assets/EdS/Modeles/Resources</c> et chaque étape « …Pieces(notes) » de la préparation y figurent).
        /// </summary>
        private static BuildKit[] BuildKits() => new[]
        {
            new BuildKit("Grotte", CaveLooks.AssetFolder, CavePieces),
            new BuildKit("Mine", MineLooks.AssetFolder, MinePieces),
            new BuildKit("Crypte", CryptLooks.AssetFolder, CryptPieces),
            new BuildKit("Créatures des donjons", DungeonCreatures.AssetFolder, DungeonCreaturePieces),
            new BuildKit("Villageois", VillagerKit.AssetFolder, VillagerPieces, VillagerReady),
            new BuildKit("Galeries", GalleryLooks.AssetFolder, GalleryPieces),
            new BuildKit("Égouts", SewerLooks.AssetFolder, SewerPieces),
            new BuildKit("Grottes noyées", DrownedLooks.AssetFolder, DrownedPieces),
            new BuildKit("Lac des Aubes", LakeLooks.AssetFolder, LakePieces),
            new BuildKit("Kit du héros", HeroKit.AssetFolder, HeroPieces),
            new BuildKit("Coteaux et collines", CoteauxLooks.AssetFolder, CoteauxPieces),
            new BuildKit("Envers", EnversLook.AssetFolder, EnversPieces),
            new BuildKit("Envers des lieux", EnversLieux.AssetFolder, EnversLieuxPieces),
            new BuildKit("Abbaye", AbbeyLooks.AssetFolder, AbbeyPieces),
            new BuildKit("Mine, fort et passages", FortMineLooks.AssetFolder, FortMinePieces),
            new BuildKit("Rats", SewerLooks.RatAssetFolder, RatModel),
            new BuildKit("Vallée et forêt", ValleyLooks.AssetFolder, ValleyPieces),
            new BuildKit("Cascade de glace sculptée", IceFallLooks.AssetFolder, IceFallPiece),
            new BuildKit("Meubles de la maison", HomeModels.AssetFolder, HomePieces),
        };

        /// <summary>
        /// V3.23.19 : avant chaque construction (« Construire le jeu pour ce PC », jeu de mesure, construction pour téléphone depuis la
        /// fenêtre de construction de Unity), prépare seulement ce qui manque, sans relancer toute la préparation du style :
        /// <list type="bullet">
        /// <item>chaque famille de <see cref="BuildKits"/> dont un modèle n'a pas reçu ses matières (règle du jeu, <see cref="SpaceView.Wears"/>)
        /// repasse par son étape (par exemple la cascade de glace : matière d'après <c>cascade_glace_couleur</c> et <c>cascade_glace_normale</c>,
        /// glace polie) ; les familles déjà prêtes ne sont pas touchées ;</item>
        /// <item>le Grand Solitaire (V3.23) : si le catalogue n'a pas d'aurochs alors que le « Bull » de Quaternius est dans <c>Assets/Style</c>,
        /// il le reçoit (animations « Legacy », matière), comme à la préparation complète.</item>
        /// </list>
        /// Sans le dossier <c>Assets/Style</c>, sans modèle ou sans texture : rien n'est cassé (une note le dit, le jeu garde les formes
        /// simples). Rend les notes, aussi écrites dans la Console.
        /// </summary>
        internal static List<string> PrepareForBuild()
        {
            var notes = new List<string>();
            try
            {
                EdsBuildFog.Prepare();   // essai du 28 décembre 2026 : sans ce réglage, le jeu construit n'a aucune brume
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Éclats du Seuil : réglage de la brume impossible (" + e.Message + ") ; la construction continue.");
            }
            // Relecture indépendante de la PR #391 : une étape qui échoue (shader introuvable, modèle illisible…) ne doit jamais empêcher la
            // construction : elle est notée dans la Console et la construction continue.
            try
            {
                EdS.Editor.EdsFacadeTextures.Sort();   // V3.26.3 : masques et détail des façades de l'atelier
                EdS.Editor.EdsSharpTextures.Sort();   // essai du 23 décembre 2026 : logo, titre et étals nets, même si l'éditeur vient de s'ouvrir
                if (!AssetDatabase.IsValidFolder(Root))
                {
                    notes.Add("Avant la construction : dossier « " + Root + " » absent, rien à préparer (les modèles sans matière gardent les formes simples).");
                    Report(notes);
                    return notes;
                }
                if (!AssetDatabase.IsValidFolder(Generated)) AssetDatabase.CreateFolder(Root, "Generated");
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Éclats du Seuil : préparation avant la construction impossible (" + e.Message + ") ; la construction continue.");
                return notes;
            }
            bool changed = false;
            foreach (BuildKit kit in BuildKits())
            {
                try
                {
                    changed |= PrepareKitForBuild(kit, notes);
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning("Éclats du Seuil : avant la construction, " + kit.Name + " n'a pas pu être préparé (" + e.Message + ") ; la construction continue.");
                }
            }
            try
            {
                changed |= IceFallTintForBuild(notes);   // V3.23.21 : la teinte bleu glacé, même sur une matière déjà faite
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Éclats du Seuil : avant la construction, cascade de glace non teintée (" + e.Message + ") ; la construction continue.");
            }
            try
            {
                changed |= AurochsForBuild(notes);
                if (changed) AssetDatabase.SaveAssets();
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Éclats du Seuil : avant la construction, Grand Solitaire non préparé (" + e.Message + ") ; la construction continue.");
            }
            Report(notes);
            return notes;
        }

        /// <summary>Préfixe des marques de session : familles restées sans matière, à ne pas refaire à chaque construction.</summary>
        private const string BareKey = "EdS.BuildPrep.Bare.";

        /// <summary>
        /// Une famille : son étape repasse si un de ses modèles serait écarté. Restée sans matière (textures absentes), elle est notée une
        /// fois, puis laissée telle quelle aux constructions suivantes de la session tant que ses modèles sans matière et ses textures ne
        /// changent pas (relecture indépendante de la PR #391). Vrai si l'étape a tourné.
        /// </summary>
        private static bool PrepareKitForBuild(BuildKit kit, List<string> notes)
        {
            List<string> bare = Undressed(kit);
            if (bare.Count == 0) return false;
            if (SessionState.GetString(BareKey + kit.Name, "") == BareMark(kit.Folder, bare)) return false;   // déjà essayé, rien n'a changé depuis
            kit.Prepare(notes);
            List<string> still = Undressed(kit);
            string lack = kit.Ready != null ? "sans matière ou pas prêt" : "sans matière";
            notes.Add("Avant la construction : " + kit.Name + " préparé (" + bare.Count + " modèle" + (bare.Count > 1 ? "s" : "") + " " + lack + " : "
                + string.Join(", ", bare.Select(System.IO.Path.GetFileNameWithoutExtension)) + ").");
            if (still.Count > 0)
            {
                notes.Add("Avant la construction : " + kit.Name + ", toujours " + lack + " (textures « _couleur » absentes" + (kit.Ready != null ? ", avatar Humanoid refusé" : "")
                    + " ?) : " + string.Join(", ", still.Select(System.IO.Path.GetFileNameWithoutExtension)) + " ; le jeu garde son repli.");
                SessionState.SetString(BareKey + kit.Name, BareMark(kit.Folder, still));
            }
            else SessionState.SetString(BareKey + kit.Name, "");
            return true;
        }

        /// <summary>
        /// Marque d'une famille restée sans matière : ses modèles sans matière, puis chaque texture de son dossier (chemin et empreinte de
        /// Unity, <see cref="AssetDatabase.GetAssetDependencyHash"/> : contenu et réglages d'import), ainsi que l'empreinte de chaque modèle
        /// sans matière. Revue Codex de la PR #391 : une texture renommée en « _couleur », ajoutée, retirée ou modifiée change la marque, et
        /// l'étape repasse à la construction suivante.
        /// </summary>
        private static string BareMark(string folder, IEnumerable<string> bare)
        {
            IEnumerable<string> textures = (AssetDatabase.FindAssets("t:Texture2D", new[] { folder }) ?? new string[0]).Select(AssetDatabase.GUIDToAssetPath)
                .Distinct().OrderBy(p => p, System.StringComparer.Ordinal);
            return string.Join("|", bare.OrderBy(p => p, System.StringComparer.Ordinal).Select(p => p + "=" + AssetDatabase.GetAssetDependencyHash(p)))
                + "#" + string.Join("|", textures.Select(p => p + "=" + AssetDatabase.GetAssetDependencyHash(p)));
        }

        /// <summary>V3.23.19 : ce qui manquerait au jeu construit, sans rien changer (vérification faite au début de toute construction).</summary>
        internal static List<string> MissingForBuild()
        {
            var missing = new List<string>();
            try
            {
                if (!AssetDatabase.IsValidFolder(Root)) return missing;
                foreach (BuildKit kit in BuildKits())
                {
                    List<string> bare = Undressed(kit);
                    if (bare.Count > 0) missing.Add(kit.Name + " (" + string.Join(", ", bare.Select(System.IO.Path.GetFileNameWithoutExtension)) + ")");
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Éclats du Seuil : vérification avant la construction impossible (" + e.Message + ").");
            }
            return missing;
        }

        /// <summary>
        /// Les modèles du dossier de la famille (sous-dossiers compris) que le jeu écarterait : faute de matières, ou (revue Codex de la PR
        /// #406) faute de ce que <see cref="BuildKit.Ready"/> demande ; vide sans dossier.
        /// </summary>
        private static List<string> Undressed(BuildKit kit)
        {
            string folder = kit.Folder;
            System.Func<string, bool> ready = kit.Ready;
            if (string.IsNullOrEmpty(folder) || !AssetDatabase.IsValidFolder(folder)) return new List<string>();
            return (AssetDatabase.FindAssets("t:Model", new[] { folder }) ?? new string[0]).Select(AssetDatabase.GUIDToAssetPath).Distinct()
                .OrderBy(p => p, System.StringComparer.Ordinal)
                .Where(p => AssetDatabase.LoadAssetAtPath<GameObject>(p) is GameObject model && (!SpaceView.Wears(model) || ready != null && !ready(p))).ToList();
        }

        /// <summary>
        /// Revue Codex de la PR #406 : un modèle du kit des villageois n'est prêt qu'importé en Humanoid avec un avatar valide (sans lui, le jeu
        /// garde les anciens personnages) et avec une texture sur sa matière : la couleur grise unie de l'import brut (0,8) passe
        /// <see cref="SpaceView.Wears"/> mais n'est pas la matière préparée par <see cref="VillagerPieces"/>.
        /// </summary>
        private static bool VillagerReady(string path)
        {
            if (!(AssetDatabase.LoadAssetAtPath<GameObject>(path) is GameObject model)) return false;
            bool human = (AssetDatabase.LoadAllAssetsAtPath(path) ?? new Object[0]).OfType<Avatar>().Any(a => a != null && a.isValid && a.isHuman);
            bool textured = model.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials)
                .Any(m => m != null && (m.GetTexturePropertyNames() ?? new string[0]).Any(t => m.GetTexture(t) != null));
            return human && textured;
        }

        /// <summary>Le Grand Solitaire (V3.23) : l'aurochs du catalogue, s'il manque et que le « Bull » est là. Vrai si le catalogue a changé.</summary>
        private static bool AurochsForBuild(List<string> notes)
        {
            StyleCatalog catalog = AssetDatabase.LoadAssetAtPath<StyleCatalog>(CatalogPath);
            if (catalog == null || catalog.Aurochs != null) return false;
            List<string> models = StyleRules.Highest((AssetDatabase.FindAssets("t:Model", new[] { Root }) ?? new string[0]).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => !MadeHumans.IsUnderFolder(p)).Distinct()).ToList();
            string aurochs = StyleRules.Candidates(models, StyleSlot.Aurochs).FirstOrDefault();
            if (aurochs == null) return false;
            Legacy(aurochs, false);
            AnimalMaterial(aurochs, notes);
            catalog = AssetDatabase.LoadAssetAtPath<StyleCatalog>(CatalogPath);   // rechargé : la réimportation a pu le décharger
            if (catalog == null) return false;
            catalog.Aurochs = Load(aurochs);
            EditorUtility.SetDirty(catalog);
            notes.Add("Avant la construction : Grand Solitaire, aurochs du catalogue « " + System.IO.Path.GetFileNameWithoutExtension(aurochs) + " ».");
            return true;
        }

        private static void Report(List<string> notes)
        {
            foreach (string note in notes) Debug.Log("Éclats du Seuil : " + note);
        }
    }
}
