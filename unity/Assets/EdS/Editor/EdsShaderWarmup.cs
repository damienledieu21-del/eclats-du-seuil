using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace EdS.Editor
{
    /// <summary>
    /// V3.02 (3/n), chargement à la demande : relevé des variantes de shaders utilisées en jouant, enregistré dans
    /// <c>Assets/Style/Resources/EdsShaders.shadervariants</c> (dossier non suivi, avec le catalogue) ; le jeu les préchauffe au lancement
    /// (<c>ShaderWarmup</c>). Menu « Shaders : relever en jouant » : le relevé de Unity est vidé et le jeu se lance ; jouer (écran titre,
    /// Continuer, quelques pas, la nuit si possible), puis arrêter (Ctrl+P) : le relevé est enregistré. Unity ne donne ce relevé que par des
    /// fonctions internes (<c>ShaderUtil</c>) : sans elles (autre version), un message le dit et rien ne change.
    /// </summary>
    [InitializeOnLoad]
    public static class EdsShaderWarmup
    {
        // V3.03 : avec les ressources générées (dossier non suivi) ; « Assets/EdS/Resources » est effacé après chaque construction
        // (EdsBuildShaders), le relevé y disparaissait.
        private const string Folder = EdS.Game.Editor.EdsStyle.CatalogFolder;
        private const string Path = Folder + "/EdsShaders.shadervariants";
        private const string RecordingKey = "EdS.ShaderWarmup.Recording";

        static EdsShaderWarmup()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(RecordingKey, false)) return;
                SessionState.SetBool(RecordingKey, false);
                Save();
            };
        }

        [MenuItem("Éclats du Seuil/Shaders : relever en jouant (lancement plus court)", false, -19)]
        private static void Record()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Call("ClearCurrentShaderVariantCollection")) return;
            SessionState.SetBool(RecordingKey, true);
            Debug.Log("Shaders : relevé commencé. Jouer (écran titre, Continuer, quelques pas), puis arrêter (Ctrl+P) pour l'enregistrer.");
            EditorApplication.isPlaying = true;
        }

        private static void Save()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(EdS.Game.Editor.EdsStyle.Root, "Resources");
            if (!Call("SaveCurrentShaderVariantCollection", Path)) return;
            AssetDatabase.ImportAsset(Path);
            var saved = AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(Path);
            Debug.Log("Shaders : relevé enregistré (" + (saved != null ? saved.shaderCount + " shaders, " + saved.variantCount + " variantes" : "illisible")
                + ") dans " + Path + ". Le jeu les préchauffe au lancement.");
        }

        /// <summary>Appelle une fonction interne de <c>ShaderUtil</c> ; false (et un message) si elle n'existe pas.</summary>
        private static bool Call(string name, params object[] args)
        {
            MethodInfo method = typeof(ShaderUtil).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (method == null)
            {
                Debug.LogWarning("Shaders : fonction « ShaderUtil." + name + " » absente de cette version de Unity ; relevé impossible.");
                return false;
            }
            method.Invoke(null, args);
            return true;
        }
    }
}
