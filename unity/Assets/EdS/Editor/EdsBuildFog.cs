using System.Collections.Generic;
using System.Linq;
using EdS.Runtime;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace EdS.Game.Editor
{
    /// <summary>
    /// Essai du 28 décembre 2026 (« aucune brume dans le jeu construit », alors que l'éditeur la montre) : le réglage « Fog Modes » du projet reste par
    /// défaut sur « Automatic », Unity ne garde alors que la brume allumée dans les scènes construites, et <c>Jeu.unity</c> est vide (la brume est posée
    /// en jouant par <c>StyleWorld</c>). Avant chaque construction, il passe sur « Custom » avec les modes du jeu (<see cref="BuildFog.Modes"/>) : aucune
    /// image n'est réimportée. Pendant la construction, les variantes gardées sont relevées ; après, un avertissement dit
    /// celles qui semblent manquer.
    /// </summary>
    public sealed class EdsBuildFog : IPreprocessBuildWithReport, IPostprocessBuildWithReport, IPreprocessShaders
    {
        private static readonly Dictionary<string, ISet<string>> Kept = new Dictionary<string, ISet<string>>();
        private static readonly ShaderKeyword[] Words = BuildFog.Keywords.Select(k => new ShaderKeyword(k)).ToArray();

        /// <summary>Après le tri d'URP : on compte ce qui reste vraiment.</summary>
        public int callbackOrder => 10000;

        /// <summary>Le réglage n'a pas pu être posé à la dernière construction (null : il l'est).</summary>
        internal static string Problem { get; private set; }

        /// <summary>Garde les variantes de brume du jeu ; faux si cette version de Unity n'a pas ces réglages.</summary>
        internal static bool Prepare()
        {
            Object settings = GraphicsSettings.GetGraphicsSettings();
            if (settings == null) return false;
            var so = new SerializedObject(settings);
            SerializedProperty mode = so.FindProperty(BuildFog.Stripping);
            if (mode == null) return false;
            bool changed = mode.intValue != BuildFog.Custom;
            mode.intValue = BuildFog.Custom;
            foreach ((string name, bool keep) in BuildFog.Modes)
            {
                SerializedProperty property = so.FindProperty(name);
                if (property == null) return false;
                if (!keep || property.boolValue) continue;   // un mode en trop, coché à la main, reste
                property.boolValue = true;
                changed = true;
            }
            if (!changed) return true;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            Debug.Log("Éclats du Seuil : le jeu construit garde les variantes de brume (Graphics → Fog Modes → Custom). La prochaine construction compile ces "
                + "variantes une fois : elle est plus longue ; les suivantes les reprennent.");
            return true;
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            Kept.Clear();
            bool set = Prepare();   // déjà fait avant la construction par les menus et le bouton Build ; ici pour une construction par script
            Problem = BuildFog.Problem(set);
            if (Problem != null) Debug.LogError("Éclats du Seuil : " + Problem);
        }

        public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
        {
            if (shader == null || data.Count == 0 || !BuildFog.Carries(shader.name, snippet.passName)) return;
            if (!Kept.TryGetValue(shader.name, out ISet<string> kept)) Kept[shader.name] = kept = new HashSet<string>();
            for (int i = 0; i < data.Count && kept.Count < Words.Length; i++)
                for (int k = 0; k < Words.Length; k++)
                    if (data[i].shaderKeywordSet.IsEnabled(Words[k])) kept.Add(BuildFog.Keywords[k]);
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            if (Problem != null) return;   // déjà dit
            string lacking = BuildFog.Lacking(Kept);
            if (lacking != null) Debug.LogWarning("Éclats du Seuil : " + lacking);
            else Debug.Log("Éclats du Seuil : brume du jeu construit : " + (Kept.Count > 0 ? "variantes gardées dans " + string.Join(", ", Kept.Keys.OrderBy(k => k)) + "."
                : "réglage en place, shaders repris de la construction d'avant."));
        }
    }
}
