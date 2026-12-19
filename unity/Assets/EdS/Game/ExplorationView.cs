using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.19 : l'exploration récompensée dans la scène (affichage seulement, d'après <see cref="AdventureSession.ExplorationMarks"/>) : trésors
    /// (coffre, cache, urne, sac, reliquaire, bourse ; ouverts, le couvercle levé), pierres gravées, éléments des énigmes (leviers abaissés,
    /// plaques allumées, pierres tournées, mots, symboles choisis ou associés, cloches, braseros), traces des pistes (empreintes, branches,
    /// sang, poils, griffures, terre) et tanières. Formes simples en attendant des modèles (liste dans la PR du V3.19) ; tailles et couleurs
    /// par des règles pures testées (<see cref="ExplorationLooks"/>). Une marque n'est reconstruite que si son état change.
    /// V3.23.26 (décision de Damien du 19 décembre 2026) : un trésor « sous la neige d'hiver » (le coffre des bergers) se montre l'hiver sous
    /// un dôme de neige tassée d'où dépasse un coin de son couvercle (<see cref="TreasureSnow.Buried"/>) ; F le dégage et l'ouvre : la neige
    /// repoussée en bourrelet autour, une bouffée de neige au moment où il s'ouvre (<see cref="TreasureSnow.Dug"/>). Hors de l'hiver, un coffre
    /// ordinaire.
    /// </summary>
    public sealed class ExplorationView
    {
        private static readonly Dictionary<Color, Material> Materials = new Dictionary<Color, Material>();
        private static readonly Color Iron = new Color(0.25f, 0.25f, 0.27f), Gold = new Color(0.86f, 0.68f, 0.3f), Flame = new Color(1f, 0.55f, 0.15f);
        private static readonly Color Snow = new Color(0.9f, 0.93f, 0.98f), SnowShade = new Color(0.8f, 0.85f, 0.94f);   // V3.23.26

        /// <summary>V3.23.26 : un trésor enfoui vient d'être dégagé à cette place (la bouffée de neige est à jouer par l'aventure).</summary>
        public Vector3? Uncovered { get; private set; }

        private sealed class Shown
        {
            public GameObject Root;
            public string State;
        }

        private readonly GameObject _root;
        private readonly Dictionary<string, Shown> _shown = new Dictionary<string, Shown>();
        private static readonly Dictionary<int, AudioClip> BellClips = new Dictionary<int, AudioClip>();   // V3.24.1 : un coup par note, synthétisé une fois
        private static readonly Dictionary<Material, Material> StagTints = new Dictionary<Material, Material>();
        private static readonly List<Material> StagOwned = new List<Material>();
        private AudioSource _bellVoice;
        private int _heardStrikes = -1;
        private AdventureSession _heardSession;
        private readonly HashSet<string> _seen = new HashSet<string>();
        private readonly List<string> _gone = new List<string>();
        private float _sinceSync;

        public ExplorationView()
        {
            _root = new GameObject("Exploration (V3.19)");
        }

        public void Destroy()
        {
            foreach (Shown s in _shown.Values) if (s.Root != null) Object.Destroy(s.Root);
            _shown.Clear();
            if (_root != null) Object.Destroy(_root);
            foreach (Material m in StagOwned) if (m != null) Object.Destroy(m);
            StagOwned.Clear();
            StagTints.Clear();
        }

        /// <summary>
        /// V3.24.1 : le coup de la cloche qu'on vient de sonner, à sa place (son en 3D : on l'entend de loin, plus fort tout près). Chaque cloche
        /// a sa note (<see cref="ExplorationLooks.BellStrike"/>, synthèse pure, aucun son acheté). Une nouvelle session repart de son compte.
        /// </summary>
        private void SoundBells(AdventureSession a)
        {
            if (!ReferenceEquals(_heardSession, a) || _heardStrikes > a.BellStrikes) { _heardSession = a; _heardStrikes = a.BellStrikes; return; }
            if (a.BellStrikes == _heardStrikes) return;
            _heardStrikes = a.BellStrikes;
            if (_bellVoice == null)
            {
                var voice = new GameObject("Voix des cloches (V3.24.1)");
                voice.transform.SetParent(_root.transform, false);
                _bellVoice = voice.AddComponent<AudioSource>();
                _bellVoice.playOnAwake = false;
                _bellVoice.spatialBlend = 0.85f;
                _bellVoice.rolloffMode = AudioRolloffMode.Linear;
                _bellVoice.minDistance = 6f;
                _bellVoice.maxDistance = 160f;
            }
            _bellVoice.transform.position = StyleWorld.OnGround(new Vector3((float)a.LastBellX, 0f, (float)a.LastBellZ)) + Vector3.up * 2f;
            _bellVoice.PlayOneShot(BellClip(a.LastBellTone), 1f);
        }

        /// <summary>
        /// V3.24.1 (relecture indépendante de la PR #401) : un coup de cloche, c'est 88 200 échantillons à six partiels ; synthétisé au premier
        /// coup, il pouvait donner un à-coup. Avec des cloches au catalogue, les sept notes sont faites dès l'ouverture de l'aventure, une par
        /// image (jamais toutes la même image) ; le son ne change pas (même <see cref="ExplorationLooks.BellStrike"/>).
        /// </summary>
        private static void PrewarmBells(AdventureSession a)
        {
            if (BellClips.Count > ExplorationValidatorMaxTone || a.Exploration == null || a.Exploration.Bells.Count == 0) return;
            for (int tone = 0; tone <= ExplorationValidatorMaxTone; tone++)
            {
                AudioClip clip;
                if (BellClips.TryGetValue(tone, out clip) && clip != null) continue;
                BellClip(tone);
                return;
            }
        }

        private const int ExplorationValidatorMaxTone = EdS.Data.Exploration.ExplorationValidator.MaxTone;

        private static AudioClip BellClip(int tone)
        {
            AudioClip clip;
            if (BellClips.TryGetValue(tone, out clip) && clip != null) return clip;
            float[] data = ExplorationLooks.BellStrike(tone, 22050);
            clip = AudioClip.Create("cloche_des_couronnes_" + tone, data.Length, 1, 22050, false);
            clip.SetData(data, 0);
            BellClips[tone] = clip;
            return clip;
        }

        /// <summary>À chaque image de l'aventure (les marques sont relues quatre fois par seconde au plus) : construit, change, défait.</summary>
        public void Sync(AdventureSession a, Vector3 camera, float deltaTime)
        {
            Uncovered = null;
            if (a == null) return;
            PrewarmBells(a);   // V3.24.1 (relecture de la PR #401) : les sept notes synthétisées d'avance, une par image
            SoundBells(a);   // V3.24.1 : chaque image, pour que le coup parte avec la touche
            _sinceSync += deltaTime;
            if (_sinceSync < 0.25f && _shown.Count > 0) return;
            _sinceSync = 0f;
            IReadOnlyList<ExplorationMark> marks = a.ExplorationMarks(camera.x, camera.z);
            _seen.Clear();
            for (int i = 0; i < marks.Count; i++)
            {
                ExplorationMark m = marks[i];
                _seen.Add(m.Key);
                Shown s;
                if (_shown.TryGetValue(m.Key, out s) && s.State == m.State && s.Root != null) continue;
                // V3.23.26 : de enfoui à dégagé : une bouffée de neige.
                if (s != null && s.State != null && s.State.EndsWith("/" + TreasureSnow.Buried) && m.Snow == TreasureSnow.Dug)
                    Uncovered = StyleWorld.OnGround(new Vector3((float)m.X, 0f, (float)m.Z));
                if (s != null && s.Root != null) Object.Destroy(s.Root);
                _shown[m.Key] = new Shown { Root = Build(m), State = m.State };
            }
            _gone.Clear();
            foreach (string key in _shown.Keys) if (!_seen.Contains(key)) _gone.Add(key);
            foreach (string key in _gone)
            {
                if (_shown[key].Root != null) Object.Destroy(_shown[key].Root);
                _shown.Remove(key);
            }
        }

        private GameObject Build(ExplorationMark m)
        {
            var holder = new GameObject("Exploration " + m.Key);
            holder.transform.SetParent(_root.transform, false);
            holder.transform.position = StyleWorld.OnGround(new Vector3((float)m.X, 0f, (float)m.Z));
            holder.transform.rotation = Quaternion.Euler(0f, (float)m.Yaw, 0f);
            var size = ExplorationLooks.Size(m.Kind, m.Look);
            float l = (float)size.Length, w = (float)size.Width, h = (float)size.Height;
            var c = ExplorationLooks.Color(m.Kind, m.Look, m.Value, m.Active);
            Color color = new Color((float)c.R, (float)c.G, (float)c.B);
            Transform t = holder.transform;
            switch (m.Kind)
            {
                case ExplorationMarkKind.Treasure:
                case ExplorationMarkKind.TreasureOpened:
                    Treasure(t, m, l, w, h, color);
                    SnowOn(t, m, l, w, h);   // V3.23.26 : sous la neige d'hiver
                    break;
                case ExplorationMarkKind.Stone:
                case ExplorationMarkKind.StoneRead:
                    Box(PrimitiveType.Cube, "stele", color, t, new Vector3(l, h, w), new Vector3(0f, h / 2f, 0f));
                    Box(PrimitiveType.Cube, "socle", color * 0.8f, t, new Vector3(l * 1.3f, 0.2f, w * 1.6f), new Vector3(0f, 0.1f, 0f));
                    if (m.Kind == ExplorationMarkKind.StoneRead) Box(PrimitiveType.Cube, "signes", Gold, t, new Vector3(l * 0.6f, h * 0.35f, 0.02f), new Vector3(0f, h * 0.6f, w / 2f + 0.01f));
                    break;
                case ExplorationMarkKind.PuzzleElement:
                    Element(t, m, l, w, h, color);
                    break;
                case ExplorationMarkKind.Den:
                    Box(PrimitiveType.Sphere, "taniere", color, t, new Vector3(l, h * 2f, w), Vector3.zero);
                    Box(PrimitiveType.Sphere, "entree", new Color(0.05f, 0.04f, 0.03f), t, new Vector3(l * 0.45f, h * 0.9f, 0.4f), new Vector3(0f, h * 0.35f, w / 2f - 0.1f));
                    break;
                case ExplorationMarkKind.Bell:
                case ExplorationMarkKind.BellRung:
                    BellFrame(t, m, l, h, color);
                    break;
                case ExplorationMarkKind.Hall:
                    Hall(t, m, l, h, color);
                    break;
                case ExplorationMarkKind.Stag:
                    Stag(t, h, color);
                    break;
                default:
                    Trace(t, m, l, w, h, color);
                    break;
            }
            return holder;
        }

        private static void Treasure(Transform t, ExplorationMark m, float l, float w, float h, Color color)
        {
            bool open = m.Kind == ExplorationMarkKind.TreasureOpened;
            switch (m.Look)
            {
                case "urne":
                    Box(PrimitiveType.Cylinder, "urne", color, t, new Vector3(l, h / 2f, w), new Vector3(0f, h / 2f, 0f));
                    if (!open) Box(PrimitiveType.Sphere, "bouchon", color * 0.7f, t, new Vector3(l * 0.5f, 0.12f, w * 0.5f), new Vector3(0f, h, 0f));
                    break;
                case "sac":
                case "bourse":
                    Box(PrimitiveType.Sphere, m.Look, open ? color * 0.6f : color, t, new Vector3(l, open ? h * 0.4f : h, w), new Vector3(0f, h / 2f, 0f));
                    break;
                case "cache":
                    Box(PrimitiveType.Cube, "dalle", new Color(0.5f, 0.48f, 0.44f), t, new Vector3(l, 0.12f, w), new Vector3(open ? l * 0.6f : 0f, 0.06f, 0f));
                    if (open) Box(PrimitiveType.Cube, "trou", new Color(0.08f, 0.06f, 0.05f), t, new Vector3(l * 0.8f, 0.02f, w * 0.8f), new Vector3(0f, 0.01f, 0f));
                    break;
                default:   // coffre, reliquaire
                    Box(PrimitiveType.Cube, "corps", color, t, new Vector3(l, h * 0.6f, w), new Vector3(0f, h * 0.3f, 0f));
                    Box(PrimitiveType.Cube, "cercle", Iron, t, new Vector3(l * 1.02f, 0.06f, w * 1.02f), new Vector3(0f, h * 0.45f, 0f));
                    Transform lid = Box(PrimitiveType.Cube, "couvercle", color * 0.85f, t, new Vector3(l, h * 0.3f, w), new Vector3(0f, h * 0.75f, 0f));
                    if (open)
                    {
                        lid.localRotation = Quaternion.Euler(-70f, 0f, 0f);
                        lid.localPosition = new Vector3(0f, h * 0.85f, -w * 0.45f);
                    }
                    else Box(PrimitiveType.Cube, "serrure", Gold, t, new Vector3(0.12f, 0.14f, 0.04f), new Vector3(0f, h * 0.55f, w / 2f + 0.02f));
                    break;
            }
        }

        /// <summary>
        /// V3.23.26 : la neige d'un trésor d'hiver : enfoui, un dôme de neige tassée (<see cref="ExplorationLooks.Dome"/>) d'où dépasse un coin
        /// du couvercle, et deux mottes au pied ; dégagé, six mottes en bourrelet autour (la neige repoussée).
        /// </summary>
        private static void SnowOn(Transform t, ExplorationMark m, float l, float w, float h)
        {
            if (m.Snow == TreasureSnow.None) return;
            var dome = ExplorationLooks.Dome(l, w, h);
            float r = (float)dome.Radius, dh = (float)dome.Height;
            if (m.Snow == TreasureSnow.Buried)
            {
                Box(PrimitiveType.Sphere, "dome_de_neige", Snow, t, new Vector3(r * 2f, dh * 2f, r * 1.8f), Vector3.zero);
                Transform corner = Box(PrimitiveType.Cube, "coin_du_couvercle", new Color(0.42f, 0.3f, 0.18f), t, new Vector3(0.22f, 0.1f, 0.18f), new Vector3(l * 0.3f, dh - 0.02f, w * 0.25f));
                corner.localRotation = Quaternion.Euler(8f, 25f, 4f);
                Box(PrimitiveType.Sphere, "motte_1", SnowShade, t, new Vector3(0.6f, 0.25f, 0.5f), new Vector3(-r * 0.8f, 0.02f, r * 0.5f));
                Box(PrimitiveType.Sphere, "motte_2", SnowShade, t, new Vector3(0.5f, 0.2f, 0.45f), new Vector3(r * 0.7f, 0.02f, -r * 0.6f));
                return;
            }
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f + 0.3f;
                Box(PrimitiveType.Sphere, "bourrelet_" + i, i % 2 == 0 ? Snow : SnowShade, t, new Vector3(0.7f, 0.28f, 0.45f),
                    new Vector3(Mathf.Cos(a) * (r + 0.15f), 0.04f, Mathf.Sin(a) * (r + 0.15f))).localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
            }
        }

        private static void Element(Transform t, ExplorationMark m, float l, float w, float h, Color color)
        {
            switch (m.Look)
            {
                case "leviers":
                    Box(PrimitiveType.Cube, "socle", Iron, t, new Vector3(0.5f, 0.25f, 0.5f), new Vector3(0f, 0.12f, 0f));
                    Transform arm = Box(PrimitiveType.Cylinder, "levier", color, t, new Vector3(0.1f, h / 2f, 0.1f), new Vector3(0f, 0.25f + h / 2f, 0f));
                    arm.localRotation = Quaternion.Euler(m.Value > 0 ? 50f : -30f, 0f, 0f);   // abaissé dans l'ordre en cours
                    break;
                case "plaques":
                    Box(PrimitiveType.Cube, "dalle", color, t, new Vector3(l, h, w), new Vector3(0f, h / 2f, 0f));
                    break;
                case "pierres":
                {
                    // La pierre tourne sur son socle : la couronne gravée regarde l'une des faces (un quart de tour par face pour quatre).
                    var pivot = new GameObject("pivot");
                    pivot.transform.SetParent(t, false);
                    pivot.transform.localRotation = Quaternion.Euler(0f, m.Faces > 0 ? m.Value * 360f / m.Faces : 0f, 0f);
                    Box(PrimitiveType.Cylinder, "pierre", new Color(0.5f, 0.48f, 0.45f), pivot.transform, new Vector3(l, h / 2f, w), new Vector3(0f, h / 2f, 0f));
                    Box(PrimitiveType.Cube, "couronne", color, pivot.transform, new Vector3(l * 0.5f, 0.3f, 0.12f), new Vector3(0f, h * 0.7f, w / 2f + 0.04f));
                    break;
                }
                case "cloches":
                    Box(PrimitiveType.Cylinder, "poteau", Iron, t, new Vector3(0.12f, h / 2f, 0.12f), new Vector3(0f, h / 2f, 0f));
                    Box(PrimitiveType.Sphere, "cloche", m.Value > 0 ? Gold : color, t, new Vector3(l, l * 0.9f, w), new Vector3(0f, h * 0.75f, 0f));
                    break;
                case "braseros":
                    Box(PrimitiveType.Cylinder, "vasque", Iron, t, new Vector3(l, h / 2f, w), new Vector3(0f, h / 2f, 0f));
                    if (m.Value > 0) Box(PrimitiveType.Sphere, "flamme", Flame, t, new Vector3(l * 0.6f, 0.6f, w * 0.6f), new Vector3(0f, h + 0.2f, 0f));
                    break;
                default:   // phrase, symboles : une petite stèle, colorée quand elle compte (choisie, associée, dite)
                    Box(PrimitiveType.Cube, "pierre", new Color(0.42f, 0.4f, 0.38f), t, new Vector3(l, h, w), new Vector3(0f, h / 2f, 0f));
                    Box(PrimitiveType.Cube, "signe", color, t, new Vector3(l * 0.6f, h * 0.4f, 0.03f), new Vector3(0f, h * 0.6f, w / 2f + 0.02f));
                    break;
            }
        }

        /// <summary>
        /// V3.24.1 : une cloche des Sept Couronnes sous son joug de bois (deux poteaux, une traverse) ; perchée (clocher, branche), une corde
        /// pend jusqu'à hauteur de main ; sonnée, elle est dorée et une couronne d'or la coiffe. Formes simples (aucun modèle acheté).
        /// </summary>
        private static void BellFrame(Transform t, ExplorationMark m, float l, float h, Color color)
        {
            float lift = (float)m.Height;
            Color wood = new Color(0.3f, 0.21f, 0.13f);
            float top = lift + h + 0.35f;
            Box(PrimitiveType.Cube, "poteau_gauche", wood, t, new Vector3(0.16f, top, 0.16f), new Vector3(-l * 0.75f, top / 2f, 0f));
            Box(PrimitiveType.Cube, "poteau_droit", wood, t, new Vector3(0.16f, top, 0.16f), new Vector3(l * 0.75f, top / 2f, 0f));
            Box(PrimitiveType.Cube, "joug", wood, t, new Vector3(l * 1.7f, 0.2f, 0.22f), new Vector3(0f, top, 0f));
            // La cloche : une coupe (cylindre évasé simulé par deux pièces) et sa lèvre, le battant dessous.
            Box(PrimitiveType.Sphere, "epaule", color, t, new Vector3(l * 0.7f, h * 0.55f, l * 0.7f), new Vector3(0f, lift + h * 0.72f, 0f));
            Box(PrimitiveType.Cylinder, "robe", color, t, new Vector3(l * 0.85f, h * 0.3f, l * 0.85f), new Vector3(0f, lift + h * 0.38f, 0f));
            Box(PrimitiveType.Cylinder, "levre", color * 0.85f, t, new Vector3(l, 0.06f, l), new Vector3(0f, lift + h * 0.08f, 0f));
            Box(PrimitiveType.Sphere, "battant", Iron, t, new Vector3(0.16f, 0.16f, 0.16f), new Vector3(0f, lift + h * 0.05f, 0f));
            if (lift > 0.6f) Box(PrimitiveType.Cylinder, "corde", new Color(0.55f, 0.45f, 0.3f), t, new Vector3(0.04f, (lift - 0.4f) / 2f, 0.04f), new Vector3(l * 0.3f, 0.4f + (lift - 0.4f) / 2f, 0f));
            if (m.Kind == ExplorationMarkKind.BellRung)
                for (int i = 0; i < 7; i++)
                {
                    float a = i * Mathf.PI * 2f / 7f;
                    Box(PrimitiveType.Cube, "fleuron" + i, Gold, t, new Vector3(0.07f, 0.16f, 0.07f), new Vector3(Mathf.Cos(a) * l * 0.22f, lift + h * 1.02f, Mathf.Sin(a) * l * 0.22f));
                }
        }

        /// <summary>
        /// V3.24.1 : la salle cachée des Sept Couronnes : sept piliers de pierre blanche en cercle, chacun coiffé d'une couronne d'or, une dalle
        /// glissée sur le côté et l'escalier qui descend au centre (un puits sombre et ses marches) ; fouillée, la lueur du reliquaire s'éteint.
        /// Décor sans collision (les piliers sont à 6 m du centre, hors du passage).
        /// </summary>
        private static void Hall(Transform t, ExplorationMark m, float l, float h, Color stone)
        {
            float r = l / 2f;
            for (int i = 0; i < 7; i++)
            {
                float a = i * Mathf.PI * 2f / 7f;
                var at = new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r);
                Box(PrimitiveType.Cylinder, "pilier" + i, stone, t, new Vector3(0.7f, h / 2f, 0.7f), at + Vector3.up * h / 2f);
                Box(PrimitiveType.Cube, "chapiteau" + i, stone * 0.9f, t, new Vector3(0.95f, 0.22f, 0.95f), at + Vector3.up * (h + 0.11f));
                Box(PrimitiveType.Cylinder, "couronne" + i, Gold, t, new Vector3(0.6f, 0.12f, 0.6f), at + Vector3.up * (h + 0.32f));
            }
            // Le reliquaire (le trésor de la salle) est au centre ; l'escalier descend à 3 m de lui, la dalle glissée à côté.
            Box(PrimitiveType.Cube, "dalle_glissee", stone * 0.8f, t, new Vector3(2.4f, 0.25f, 1.6f), new Vector3(2.2f, 0.12f, -3f)).localRotation = Quaternion.Euler(0f, 18f, 0f);
            Box(PrimitiveType.Cube, "puits", new Color(0.05f, 0.04f, 0.04f), t, new Vector3(2f, 0.02f, 1.4f), new Vector3(0f, 0.02f, -3f));
            for (int k = 0; k < 4; k++)
                Box(PrimitiveType.Cube, "marche" + k, stone * (0.75f - 0.1f * k), t, new Vector3(1.8f, 0.03f, 0.3f), new Vector3(0f, 0.035f + 0.005f * k, -3.5f + 0.32f * k));
            if (m.Value == 0) Box(PrimitiveType.Sphere, "lueur_du_reliquaire", new Color(1f, 0.85f, 0.45f), t, new Vector3(0.9f, 0.9f, 0.9f), new Vector3(0f, 1.1f, 0f));
        }

        /// <summary>
        /// V3.24.1 : le Cerf d'Aube : le modèle du cerf des Vallons (StyleSlot.Stag), teint de pâleur dorée par des matières partagées ; sans
        /// modèle, sa silhouette en formes simples. Il regarde la salle.
        /// </summary>
        private static void Stag(Transform t, float h, Color pale)
        {
            StyleCatalog catalog = StyleCatalog.Loaded;
            GameObject prefab = catalog != null ? catalog.Model(StyleSlot.Stag, null) : null;
            if (prefab != null)
            {
                GameObject look = StyleLook.Fit(prefab, h * 0.75f, 0f, null, false, out float bottom, out GameObject _, true);
                look.name = "Cerf d'Aube (V3.24.1)";
                float s = look.transform.localScale.y;
                look.transform.SetParent(t, false);
                look.transform.localPosition = Vector3.up * (-bottom * s);
                StyleLook.Retint(look, pale, StagTints, StagOwned, "Cerf d'Aube, V3.24.1");
                Animation anim = look.GetComponentInChildren<Animation>();
                if (anim != null)
                    foreach (AnimationState state in anim)
                        if (StyleRules.Key(state.name).EndsWith("idle", System.StringComparison.Ordinal)) { state.wrapMode = WrapMode.Loop; anim.Play(state.name); break; }
                return;
            }
            Box(PrimitiveType.Capsule, "corps", pale, t, new Vector3(0.7f, 0.75f, 1.5f), new Vector3(0f, 1.25f, 0f)).localRotation = Quaternion.Euler(90f, 0f, 0f);
            Box(PrimitiveType.Cylinder, "cou", pale, t, new Vector3(0.28f, 0.45f, 0.28f), new Vector3(0f, 1.75f, 0.75f)).localRotation = Quaternion.Euler(35f, 0f, 0f);
            Box(PrimitiveType.Sphere, "tete", pale, t, new Vector3(0.32f, 0.3f, 0.5f), new Vector3(0f, 2.15f, 1.05f));
            for (int side = -1; side <= 1; side += 2)
            {
                Box(PrimitiveType.Cylinder, "bois" + side, Gold, t, new Vector3(0.06f, 0.4f, 0.06f), new Vector3(0.18f * side, 2.55f, 0.95f)).localRotation = Quaternion.Euler(0f, 0f, -25f * side);
                Box(PrimitiveType.Cylinder, "andouiller" + side, Gold, t, new Vector3(0.05f, 0.22f, 0.05f), new Vector3(0.38f * side, 2.75f, 1.0f)).localRotation = Quaternion.Euler(20f, 0f, -60f * side);
            }
            for (int k = 0; k < 4; k++)
                Box(PrimitiveType.Cylinder, "patte" + k, pale * 0.9f, t, new Vector3(0.1f, 0.45f, 0.1f), new Vector3(k < 2 ? -0.22f : 0.22f, 0.45f, k % 2 == 0 ? 0.55f : -0.55f));
        }

        private static void Trace(Transform t, ExplorationMark m, float l, float w, float h, Color color)
        {
            switch (m.Look)
            {
                case "branches":
                    for (int i = 0; i < 3; i++)
                        Box(PrimitiveType.Cylinder, "branche" + i, color, t, new Vector3(0.06f, l / 2f, 0.06f), new Vector3((i - 1) * 0.25f, h * 0.5f, 0f))
                            .localRotation = Quaternion.Euler(0f, 0f, 60f + 25f * i);
                    break;
                case "griffures":
                    Box(PrimitiveType.Cylinder, "tronc", new Color(0.35f, 0.25f, 0.16f), t, new Vector3(0.6f, h, 0.6f), new Vector3(0f, h, 0f));
                    for (int i = 0; i < 4; i++)
                        Box(PrimitiveType.Cube, "sillon" + i, new Color(0.75f, 0.62f, 0.45f), t, new Vector3(0.04f, 0.6f, 0.02f), new Vector3(-0.15f + i * 0.1f, h * 1.1f, 0.31f));
                    break;
                case "empreintes":
                    for (int i = 0; i < 4; i++)
                        Box(PrimitiveType.Cylinder, "empreinte" + i, color, t, new Vector3(0.22f, 0.01f, 0.28f), new Vector3((i % 2 == 0 ? -0.15f : 0.15f), 0.02f, -l / 2f + i * l / 3f));
                    break;
                default:   // sang, poils, terre : une tache au sol
                    Box(m.Look == "poils" ? PrimitiveType.Sphere : PrimitiveType.Cylinder, m.Look, color, t, new Vector3(l, Mathf.Max(h, 0.01f), w), new Vector3(0f, Mathf.Max(h, 0.01f) / 2f, 0f));
                    break;
            }
        }

        private static Transform Box(PrimitiveType shape, string name, Color color, Transform parent, Vector3 scale, Vector3 position)
        {
            GameObject piece = GameObject.CreatePrimitive(shape);
            piece.name = name;
            Object.Destroy(piece.GetComponent<Collider>());
            piece.GetComponent<Renderer>().sharedMaterial = MaterialFor(color);
            piece.transform.SetParent(parent, false);
            piece.transform.localScale = scale;
            piece.transform.localPosition = position;
            return piece.transform;
        }

        private static Material MaterialFor(Color color)
        {
            Material m;
            if (Materials.TryGetValue(color, out m) && m != null) return m;
            m = ArenaView.MakeMaterial(color);
            Materials[color] = m;
            return m;
        }
    }
}
