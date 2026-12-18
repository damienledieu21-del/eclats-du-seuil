using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.15.4 : fait défiler vers le bas la texture de filets d'eau d'une chute (<see cref="WaterfallLooks.Scroll"/>, d'après un temps de
    /// flot : plusieurs chutes sur le même matériau donnent le même décalage) et l'assombrit la nuit (la nappe n'est pas éclairée).
    /// V3.15.7 (demande de Damien du 11 décembre 2026 : la chute gèle en hiver) : le taux de gel (<see cref="WaterfallLooks.Freeze"/>, d'après
    /// la glace de la saison montrée, <see cref="SeasonView"/> : 0 sans saison) ralentit le temps de flot (figé une fois gelé : aucun saut
    /// quand le gel change, le défilement reprend là où il était), teinte la nappe de glace bleu pâle et plus opaque (le matériau est
    /// partagé : la teinte n'est écrite qu'à un changement), et éteint brume, écume et grondement (posés seulement à un changement du gel).
    /// Aucune allocation par image. Le maillage de la nappe est détruit avec elle ; le matériau, partagé, reste. Affichage seulement.
    /// V3.23.17 (décision de Damien du 18 décembre 2026 : modèle Tripo de cascade de glace) : une fois la chute prise
    /// (<see cref="IceFallLooks.Shown"/>), la cascade de glace sculptée (<c>Resources/Cascade/cascade_glace</c>) remplace rideau, colonnes et
    /// dôme ; sans le modèle, les formes simples restent (repli).
    /// </summary>
    public sealed class WaterfallFlow : MonoBehaviour
    {
        internal Material Water;
        internal Mesh Sheet;

        /// <summary>V3.15.7 : brume et écume (null : sans), leur débit de plein été (bouffées par seconde), le grondement (null : sans) et son volume de base.</summary>
        internal ParticleSystem Mist, Foam;
        internal float MistRate, FoamRate, RumbleBase;
        internal AudioSource Rumble;

        /// <summary>
        /// V3.23.15 (essai du 17 décembre 2026 : « la chute coule normalement ») : la nappe d'eau (cachée une fois le rideau de glace venu),
        /// la chute (pour sa glace : <see cref="FrozenFallLooks.Mesh"/>), ses rangs, ses colonnes de glace, son dôme du pied et la hauteur de
        /// son pied (la surface de l'eau dessinée).
        /// </summary>
        internal Renderer WaterRenderer;
        internal Waterfall Fall;
        internal int Segments, Columns;
        internal bool Mound;
        internal float Foot;

        private GameObject _ice;
        private Mesh _iceMesh;
        private GameObject _sculpture;   // V3.23.17 : la cascade de glace sculptée de cette chute (faite au premier gel pris)
        private static GameObject _sculptureModel;
        private static bool _sculptureTried, _sculptureMeasured, _sculptureKnown;
        private static Bounds _sculptureBounds;
        private float _iced = -1f;   // le gel (arrondi) dont la glace est faite (-1 : rien de fait)
        private static Material _iceMaterial;

        /// <summary>Clarté de la nappe en pleine nuit (part de celle du jour).</summary>
        internal const float NightLight = 0.32f;

        private static readonly int MainTex = Shader.PropertyToID("_MainTex"), Intensity = Shader.PropertyToID("_Intensity"),
            Tint = Shader.PropertyToID("_Tint"), Opacity = Shader.PropertyToID("_Opacity");

        // Le temps de flot (s), commun à toutes les chutes (une avance par image) ; le gel appliqué au matériau partagé (-1 : rien d'écrit).
        private static double _flowTime;
        private static int _flowFrame = -1;
        private static float _tinted = -1f;

        private float _frozen = -1f;   // le gel appliqué aux particules et au son de cette chute (-1 : rien d'appliqué)

        /// <summary>Le taux de gel montré (0 : coule) d'après la glace de la saison montrée ; 0 sans saison.</summary>
        internal static float Frozen() => SeasonView.HasLook ? (float)WaterfallLooks.Freeze(SeasonView.Shown.Ice) : 0f;

        private void Update()
        {
            if (Water == null) return;
            float freeze = Frozen();
            if (_flowFrame != Time.frameCount)
            {
                _flowFrame = Time.frameCount;
                _flowTime += Time.deltaTime * WaterfallLooks.FlowSpeed(freeze);
            }
            Water.SetTextureOffset(MainTex, new Vector2(0f, (float)WaterfallLooks.Scroll(_flowTime)));
            Water.SetFloat(Intensity, Mathf.Lerp(1f, NightLight, StyleWorld.NightShare));
            if (_tinted != freeze)
            {
                _tinted = freeze;
                (double r, double g, double b, double mix, double opacity) = WaterfallLooks.Tint(freeze);
                Water.SetColor(Tint, new Color((float)r, (float)g, (float)b, (float)mix));
                Water.SetFloat(Opacity, (float)opacity);
            }
            float step = (float)FrozenFallLooks.Stepped(freeze);
            if (_iced != step) ShowIce(step);   // V3.23.15 : rideau, colonnes et dôme de glace, refaits seulement quand le gel change de pas
            if (_frozen == freeze) return;
            _frozen = freeze;
            float spray = (float)WaterfallLooks.Spray(freeze);
            if (Mist != null)
            {
                ParticleSystem.EmissionModule emission = Mist.emission;
                emission.rateOverTime = MistRate * spray;
            }
            if (Foam != null)
            {
                ParticleSystem.EmissionModule emission = Foam.emission;
                emission.rateOverTime = FoamRate * spray;
            }
            if (Rumble != null) SoundMixer.Retrack(Rumble, RumbleBase * (float)WaterfallLooks.Rumble(freeze));
        }

        private void OnDestroy()
        {
            if (Sheet != null) Destroy(Sheet);
            if (_iceMesh != null) Destroy(_iceMesh);
        }

        /// <summary>
        /// V3.23.15 : la glace de la chute au gel <paramref name="step"/> (arrondi) : la nappe d'eau se cache dès le rideau de glace
        /// (<see cref="FrozenFallLooks.WaterShown"/>), le maillage de glace (formes simples, matériau éclairé bleu très pâle, partagé) est refait
        /// d'après la règle pure ; rien sans gel.
        /// </summary>
        private void ShowIce(float step)
        {
            _iced = step;
            if (WaterRenderer != null) WaterRenderer.enabled = FrozenFallLooks.WaterShown(step);
            // V3.23.17 : la chute prise : la cascade sculptée, si son modèle est là ; sinon (ou pendant la formation), les formes simples.
            bool sculpted = IceFallLooks.Shown(step, SculptureModel() != null);
            if (sculpted && _sculpture == null) _sculpture = Sculpture(transform, Fall, Foot);
            if (_sculpture != null) _sculpture.SetActive(sculpted);
            if (sculpted && _sculpture != null)
            {
                if (_ice != null) _ice.SetActive(false);
                return;
            }
            FrozenFallMesh ice = FrozenFallLooks.Mesh(Fall, Segments, Columns, step, Mound);
            if (ice.IsEmpty)
            {
                if (_ice != null) _ice.SetActive(false);
                return;
            }
            if (_ice == null)
            {
                _ice = Pose(transform, "Glace de la chute (V3.23.15)", out _iceMesh);
            }
            Fill(_iceMesh, ice, Foot);
            _ice.SetActive(true);
        }

        /// <summary>V3.23.17 : changement de zone : le modèle et ses bornes sont cherchés de nouveau (comme les modèles des kits).</summary>
        internal static void ForgetSculpture()
        {
            _sculptureModel = null;
            _sculptureTried = false;
            _sculptureMeasured = false;
            _sculptureKnown = false;
        }

        /// <summary>
        /// V3.23.17 : le modèle de la cascade de glace sculptée (<see cref="IceFallLooks.Model"/>), cherché une seule fois ; null s'il manque
        /// ou s'il n'a pas encore reçu ses matières (<see cref="SpaceView.Dressed"/> : il serait blanc).
        /// </summary>
        private static GameObject SculptureModel()
        {
            if (_sculptureTried) return _sculptureModel;
            _sculptureTried = true;
            _sculptureModel = SpaceView.Dressed(Resources.Load<GameObject>(IceFallLooks.Folder + IceFallLooks.Model));
            if (_sculptureModel == null)
                Debug.Log("Cascade de glace : le modèle « " + IceFallLooks.Model + " » manque dans Resources/" + IceFallLooks.Folder + " : formes simples.");
            return _sculptureModel;
        }

        /// <summary>
        /// V3.23.17 : pose la cascade de glace sculptée de la chute <paramref name="fall"/> sous <paramref name="parent"/> d'après
        /// <see cref="IceFallLooks.Pose"/>, comme <see cref="SpaceView.ValleyPose"/> : la copie du modèle garde sa transformation d'import
        /// (rotation et échelle du FBX) sous « pose » ; ses bornes visibles sont mesurées une fois, sur la première copie, racine à
        /// l'origine sans rotation ni échelle (revue Codex de la PR #389 : mesurer puis effacer la transformation d'import couchait ou
        /// déformait la cascade) ; « pose » reçoit l'échelle voulue (avant le lacet : pas de cisaillement), la racine le lacet et la place,
        /// son pied <see cref="IceFallLooks.Sink"/> m sous la surface de l'eau (<paramref name="foot"/>). Null si le modèle manque.
        /// </summary>
        private static GameObject Sculpture(Transform parent, Waterfall fall, float foot)
        {
            GameObject model = SculptureModel();
            if (model == null) return null;
            var root = new GameObject("Cascade de glace sculptée (V3.23.17)");
            var fit = new GameObject("pose");
            fit.transform.SetParent(root.transform, false);
            Instantiate(model, fit.transform, false);   // la transformation d'import du FBX reste sur la copie
            if (!_sculptureMeasured)
            {
                _sculptureMeasured = true;
                Bounds b;
                _sculptureKnown = StyleLook.VisibleBounds(root, out b) && b.size.x > 0.01f && b.size.y > 0.01f && b.size.z > 0.01f;
                _sculptureBounds = b;
            }
            IceFallPose pose = IceFallLooks.Pose(fall, IceFallLooks.ModelSize);
            Vector3 scale = Vector3.one, center = Vector3.zero;
            float bottom = 0f;
            if (_sculptureKnown)
            {
                Vector3 size = _sculptureBounds.size;
                scale = new Vector3((float)pose.Width / size.x, (float)pose.Height / size.y, (float)pose.Depth / size.z);
                center = new Vector3(_sculptureBounds.center.x * scale.x, 0f, _sculptureBounds.center.z * scale.z);
                bottom = _sculptureBounds.min.y * scale.y;
            }
            fit.transform.localScale = scale;
            fit.transform.localPosition = new Vector3(-center.x, -bottom, -center.z);
            root.transform.SetParent(parent, false);
            root.transform.localRotation = Quaternion.Euler(0f, (float)pose.Yaw, 0f);
            root.transform.localPosition = new Vector3((float)pose.X, foot - (float)IceFallLooks.Sink, (float)pose.Z);
            return root;
        }

        /// <summary>V3.23.15 : un objet de glace sous <paramref name="parent"/> (maillage à remplir, matériau de glace partagé, sans ombre portée).</summary>
        internal static GameObject Pose(Transform parent, string name, out Mesh mesh)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            mesh = new Mesh { name = name };
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = IceMaterial();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        /// <summary>V3.23.15 : remplit <paramref name="mesh"/> de la glace <paramref name="ice"/>, levée de <paramref name="foot"/> (le pied de la chute).</summary>
        internal static void Fill(Mesh mesh, FrozenFallMesh ice, float foot)
        {
            var vertices = new Vector3[ice.Vertices.Count];
            for (int i = 0; i < vertices.Length; i++)
                vertices[i] = new Vector3((float)ice.Vertices[i].X, foot + (float)ice.Vertices[i].Y, (float)ice.Vertices[i].Z);
            var triangles = new int[ice.Triangles.Count];
            for (int i = 0; i < triangles.Length; i++) triangles[i] = ice.Triangles[i];
            mesh.Clear();
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        private static Material IceMaterial()
        {
            if (_iceMaterial != null) return _iceMaterial;
            _iceMaterial = ArenaView.MakeMaterial(new Color((float)FrozenFallLooks.R, (float)FrozenFallLooks.G, (float)FrozenFallLooks.B));
            _iceMaterial.name = "Glace de chute";
            if (_iceMaterial.HasProperty("_Smoothness")) _iceMaterial.SetFloat("_Smoothness", (float)FrozenFallLooks.Smoothness);
            if (_iceMaterial.HasProperty("_Glossiness")) _iceMaterial.SetFloat("_Glossiness", (float)FrozenFallLooks.Smoothness);
            if (_iceMaterial.HasProperty("_Cull")) _iceMaterial.SetFloat("_Cull", 0f);   // vue des deux côtés (le rideau de la grotte, vu de dedans)
            return _iceMaterial;
        }
    }
}
