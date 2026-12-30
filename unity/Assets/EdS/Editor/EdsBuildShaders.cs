using System.IO;
using EdS.Runtime;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace EdS.Editor
{
    /// <summary>
    /// Correctif du sous-lot 11.8 (premier essai sur le Galaxy Note8) : le jeu fabrique ses matériaux au démarrage
    /// (<c>ArenaView.MakeMaterial</c>), et Unity n'emporte dans un jeu construit que les shaders utilisés par un matériau ou une scène
    /// du projet : sur Android, <c>Shader.Find</c> ne trouvait plus rien, le démarrage s'arrêtait sur « Préparation des données du jeu… »
    /// et le sol restait rose (shader manquant). Avant la construction, un matériau modèle du rendu actif (URP « Lit », sinon
    /// « Standard ») est créé dans <c>Assets/EdS/Resources</c> : Unity l'emporte avec son shader, et le jeu y copie ses couleurs. Après,
    /// il est retiré (le dossier est ignoré par git), comme les données de <see cref="EdsBuildData"/>.
    /// <para>
    /// Essai réaliste 6 : les polices de l'interface sont créées au lancement avec le shader « TextMeshPro/Mobile/Distance Field » ; un
    /// second matériau modèle (<see cref="TextName"/>) l'emporte aussi, quand les ressources de TextMeshPro sont dans le projet. Les annonces
    /// d'attaque au sol et les anneaux de la cible ont leur shader (« EdS/Annonce ») : un troisième matériau (<see cref="AnnonceName"/>),
    /// que le jeu copie.
    /// </para>
    /// <para>Essai réaliste 7 : les effets en particules ont le leur (« EdS/Particule ») : un quatrième matériau (<see cref="ParticuleName"/>).</para>
    /// </summary>
    public sealed class EdsBuildShaders : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        /// <summary>Nom du modèle, chargé par <c>ArenaView.MakeMaterial</c> (<c>Resources.Load</c>).</summary>
        public const string TemplateName = "EdsCouleur";

        /// <summary>Matériau qui emporte le shader du texte de l'interface (TextMeshPro).</summary>
        public const string TextName = "EdsTexte";

        private const string TextShader = "TextMeshPro/Mobile/Distance Field";

        /// <summary>Matériau des annonces au sol, chargé par le jeu (nom partagé avec <c>Annonces.MaterialName</c>).</summary>
        public const string AnnonceName = "EdsAnnonce";

        /// <summary>Essai réaliste 7 : matériau des particules, chargé par le jeu (nom partagé avec <c>Effects.MaterialName</c>).</summary>
        public const string ParticuleName = "EdsParticule";

        /// <summary>Sous-lot V2.9.1 : matériau des échos fantômes (nom partagé avec <c>EchoGhosts.MaterialName</c>).</summary>
        public const string EchoName = "EdsEcho";

        /// <summary>Sous-lot V2.9.1 : matériau des déchirures des failles (nom partagé avec <c>WorldEventsView.TearMaterialName</c>).</summary>
        public const string FailleName = "EdsFaille";

        /// <summary>V2.44.3 : neige posée sur le décor (« EdS/Neige », SnowCover).</summary>
        public const string NeigeName = "EdsNeige";

        /// <summary>Essai du 22 décembre 2026 : l'eau de la crue, les berges, les nuages d'orage.</summary>
        public const string CrueName = "EdsCrue", BergeName = "EdsBerge", OrageName = "EdsCielOrage", CielName = "EdsCiel";

        /// <summary>V3.26.3 : façades des bâtiments de l'atelier (nom partagé avec <c>SpaceView.FacadeMaterialName</c>).</summary>
        public const string FacadeName = "EdsFacade";

        /// <summary>V3.26.5 : le sol du dehors sur ordinateur.</summary>
        public const string SolName = GroundLooks.MaterialName;

        /// <summary>V3.28.1 : objets, eau et lueurs des dessous (noms partagés avec <c>DungeonArt</c>).</summary>
        public const string PropName = "EdsObjet", CaveWaterName = "EdsEauDessous", GlintName = "EdsLueurs";

        /// <summary>V3.28.0 : enveloppe des dessous, copiée par le jeu (<c>DungeonSkin</c>).</summary>
        public const string DessousName = "EdsDessous";
        /// <summary>V3.29.2 : la rase campagne.</summary>
        public const string CampagneName = CountryProfile.MaterialName;

        private const string Folder = "Assets/EdS/Resources";

        private static string TemplatePath => Folder + "/" + TemplateName + ".mat";

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            Clean();
            bool urp = GraphicsSettings.defaultRenderPipeline != null;
            Shader shader = urp ? Shader.Find("Universal Render Pipeline/Lit") : Shader.Find("Standard");
            if (shader == null)
                throw new BuildFailedException("Éclats du Seuil : shader de couleur introuvable (" + (urp ? "URP Lit" : "Standard")
                    + ") ; menu Éclats du Seuil → Configurer le rendu URP, puis reconstruire.");
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/EdS", "Resources");
            AssetDatabase.CreateAsset(new Material(shader), TemplatePath);
            if (urp)
            {
                // V1.10 : les décors qui cachent le joueur passent en transparence (SpaceView.PrepareFade) : un modèle transparent garde la
                // variante « _SURFACE_TYPE_TRANSPARENT » du shader dans le jeu construit (sinon retirée, aucun matériau ne l'employant).
                var faded = new Material(shader);
                faded.SetFloat("_Surface", 1f);
                faded.SetFloat("_ZWrite", 0f);
                faded.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                faded.SetOverrideTag("RenderType", "Transparent");
                faded.renderQueue = 3000;
                AssetDatabase.CreateAsset(faded, Folder + "/" + TemplateName + "Fondu.mat");
                // Essai du 28 décembre 2026 : même risque pour les lueurs allumées en jouant (fenêtres, lanternes, braises : « _EMISSION ») et pour les
                // voiles additifs (rais de lumière, Échos, scènes). Rien de plus à compiler si un matériau du projet les emploie déjà.
                var glow = new Material(shader);
                glow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;   // « noire » par défaut : URP pourrait lui retirer son mot-clé
                glow.EnableKeyword("_EMISSION");
                glow.SetColor("_EmissionColor", Color.white);
                AssetDatabase.CreateAsset(glow, Folder + "/" + TemplateName + "Lueur.mat");
                Shader veil = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (veil != null)
                {
                    var additive = new Material(veil);
                    additive.SetFloat("_Surface", 1f);
                    additive.SetFloat("_ZWrite", 0f);
                    additive.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    additive.SetOverrideTag("RenderType", "Transparent");
                    additive.renderQueue = 3000;
                    AssetDatabase.CreateAsset(additive, Folder + "/" + TemplateName + "Voile.mat");
                }
            }
            Shader text = Shader.Find(TextShader);
            if (text != null)
            {
                // Relecture de l'essai 6 : l'ombre (UNDERLAY_ON) et le contour (OUTLINE_ON) sont des variantes optionnelles du shader, retirées
                // de la construction si aucun matériau ne les emploie : un modèle par combinaison utilisée par l'interface.
                var shadow = new Material(text);
                shadow.EnableKeyword("UNDERLAY_ON");
                AssetDatabase.CreateAsset(shadow, Folder + "/" + TextName + ".mat");
                var outlined = new Material(text);
                outlined.EnableKeyword("UNDERLAY_ON");
                outlined.EnableKeyword("OUTLINE_ON");
                AssetDatabase.CreateAsset(outlined, Folder + "/" + TextName + "Contour.mat");
            }
            else Debug.LogWarning("Éclats du Seuil : shader « " + TextShader + " » absent (menu Éclats du Seuil → Préparer l'interface) ; le jeu construit "
                + "affichera le texte ordinaire.");
            Shader annonce = Shader.Find("EdS/Annonce");
            if (annonce != null) AssetDatabase.CreateAsset(new Material(annonce), Folder + "/" + AnnonceName + ".mat");
            else Debug.LogWarning("Éclats du Seuil : shader « EdS/Annonce » absent ; le jeu construit dessinera les annonces en formes pleines.");
            // Essai réaliste 7 : effets en particules (impacts, parades, sorts) ; le jeu copie ce matériau pour chaque texture.
            Shader particule = Shader.Find("EdS/Particule");
            if (particule != null) AssetDatabase.CreateAsset(new Material(particule), Folder + "/" + ParticuleName + ".mat");
            else Debug.LogWarning("Éclats du Seuil : shader « EdS/Particule » absent ; le jeu construit n'aura pas d'effets en particules.");
            // Sous-lot V2.9.1 : échos fantômes et déchirures des failles ; sans eux, échos pâles (V2.1) et failles en formes simples (V2.5).
            Shader echo = Shader.Find("EdS/Echo");
            if (echo != null) AssetDatabase.CreateAsset(new Material(echo), Folder + "/" + EchoName + ".mat");
            else Debug.LogWarning("Éclats du Seuil : shader « EdS/Echo » absent ; le jeu construit dessinera les échos pâles.");
            Shader faille = Shader.Find("EdS/Faille");
            if (faille != null) AssetDatabase.CreateAsset(new Material(faille), Folder + "/" + FailleName + ".mat");
            else Debug.LogWarning("Éclats du Seuil : shader « EdS/Faille » absent ; le jeu construit dessinera les failles en formes simples.");
            // V2.44.3 : neige sur les toits, les rochers et le sol (sans elle, l'hiver ne blanchit que l'herbe et le feuillage).
            Shader neige = Shader.Find("EdS/Neige");
            if (neige != null) AssetDatabase.CreateAsset(new Material(neige), Folder + "/" + NeigeName + ".mat");
            else Debug.LogWarning("Éclats du Seuil : shader « EdS/Neige » absent ; le jeu construit n'aura pas de neige sur le décor.");
            // Essai du 22 décembre 2026 : l'eau de la crue, les berges fondues, les nuages d'orage (sans eux : eau simple, bande de terre, ciel assombri).
            Shader crue = Shader.Find("EdS/Crue"), berge = Shader.Find("EdS/Berge"), orage = Shader.Find("EdS/CielOrage"), ciel = Shader.Find("EdS/Ciel"), facade = Shader.Find("EdS/Facade"), sol = Shader.Find(GroundLooks.ShaderName),
                dessous = Shader.Find("EdS/Dessous"), campagne = Shader.Find(CountryProfile.ShaderName);
            foreach ((string name, Shader wanted) in new[] { (CrueName, crue), (BergeName, berge), (OrageName, orage), (CielName, ciel), (FacadeName, facade), (SolName, sol), (DessousName, dessous), (CampagneName, campagne),
                (PropName, Shader.Find("EdS/Objet")), (CaveWaterName, Shader.Find("EdS/EauDessous")), (GlintName, Shader.Find("EdS/Lueurs")) })
                if (wanted != null) AssetDatabase.CreateAsset(new Material(wanted), Folder + "/" + name + ".mat");
                else Debug.LogWarning("Éclats du Seuil : shader de « " + name + " » absent ; le jeu construit garde son repli.");
            AssetDatabase.SaveAssets();
            Debug.Log("Éclats du Seuil : matériau modèle « " + shader.name + " » emporté dans le jeu construit.");
        }

        public void OnPostprocessBuild(BuildReport report) => Clean();

        private static void Clean()
        {
            if (AssetDatabase.IsValidFolder(Folder)) AssetDatabase.DeleteAsset(Folder);
            string full = Path.GetFullPath(Path.Combine(Application.dataPath, "..", Folder));
            if (Directory.Exists(full)) Directory.Delete(full, true);
            if (File.Exists(full + ".meta")) File.Delete(full + ".meta");
            AssetDatabase.Refresh();
        }
    }
}
