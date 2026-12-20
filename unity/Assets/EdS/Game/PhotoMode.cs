using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using EdS.Runtime;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace EdS.Game
{
    /// <summary>
    /// V3.24.3 (décision de Damien du 19 décembre 2026, mode photo et cartes postales) : le mode photo de l'aventure, affichage seulement.
    /// Caméra libre bornée autour du héros (<see cref="PhotoRules.Clamp"/> : distance, sol, hauteur), interface cachée, champ réglable, filtres
    /// de couleur et profondeur de champ par un volume d'URP propre au mode (rien ne coûte hors du mode ; sans URP, ni filtre ni flou), pose du
    /// héros (son orientation à l'image), capture enregistrée dans le dossier « Photos » du joueur (<c>Application.persistentDataPath</c>), hors
    /// de la sauvegarde. Clavier et souris (touches de <see cref="KeyBindings"/>, contexte Photo), et toucher (un doigt : regarder ; deux
    /// doigts : déplacer et pincer ; boutons à l'écran). Le jeu (<see cref="EdsGame"/>) l'ouvre hors combat seulement ; ouvert, le monde du
    /// solo est en pause comme sous un écran du livre.
    /// </summary>
    internal sealed class PhotoMode
    {
        public bool Active { get; private set; }

        public PhotoFilter Filter { get; private set; }
        public HeroPose Pose { get; private set; }
        public bool Focus { get; private set; }

        private bool _help = true;
        private Vector3 _position;
        private float _yaw, _pitch, _fov = (float)PhotoRules.DefaultFov, _fovBefore;
        private bool _dragging;
        private bool _capturing;

        // Demandes des boutons à l'écran (lues à l'image suivante par EdsGame, comme les touches).
        private bool _takeAsked, _leaveAsked;

        private Volume _volume;
        private ColorAdjustments _colors;
        private Vignette _vignette;
        private DepthOfField _depth;

        private Canvas _canvas;
        private UiText _title, _state, _help1, _spot, _notice;
        private float _noticeUntil;
        private readonly Vector2[] _touchBefore = new Vector2[2];
        private int _touchesBefore;

        /// <summary>Ouvre le mode : la caméra part d'où elle est, le champ d'avant est gardé pour la sortie.</summary>
        public void Open(Camera camera)
        {
            if (Active || camera == null) return;
            Transform t = camera.transform;
            _position = t.position;
            Vector3 e = t.rotation.eulerAngles;
            _yaw = e.y;
            _pitch = e.x > 180f ? e.x - 360f : e.x;
            _fovBefore = camera.fieldOfView;
            _fov = (float)PhotoRules.Fov(_fovBefore);
            Filter = PhotoFilter.Natural;
            Pose = HeroPose.Natural;
            Focus = false;
            _takeAsked = _leaveAsked = false;
            _dragging = false;
            _touchesBefore = 0;
            EnsureVolume();
            EnsureCanvas();
            _drawnFilter = (PhotoFilter)(-1);   // les lignes d'état se refont à l'ouverture
            _drawnSpot = null;
            _drawnKnown = false;
            _spot.Value = "";
            Active = true;
            Grade();
            UiKit.Show(_canvas, true);
        }

        /// <summary>Ferme le mode : champ d'avant, filtres et flou retirés, interface du mode cachée (la caméra du jeu reprend sa place).</summary>
        public void Close(Camera camera)
        {
            if (!Active) return;
            Active = false;
            if (camera != null) camera.fieldOfView = _fovBefore;
            if (_volume != null) _volume.weight = 0f;
            if (_canvas != null) UiKit.Show(_canvas, false);
        }

        /// <summary>Le bouton « Photo » a été pressé (ou la touche) depuis la dernière lecture.</summary>
        public bool TakeAsked()
        {
            bool asked = _takeAsked || Input.GetKeyDown(KeyCode.Space);
            _takeAsked = false;
            return asked && !_capturing;
        }

        /// <summary>Quitter : touche du mode photo (F12), Échap ou le bouton « Quitter ».</summary>
        public bool LeaveAsked(KeyCode photoKey)
        {
            bool asked = _leaveAsked || Input.GetKeyDown(photoKey) || Input.GetKeyDown(KeyCode.Escape);
            _leaveAsked = false;
            return asked && !_capturing;
        }

        /// <summary>Touches des réglages : filtre (X), flou (F), pose (R), recentrer (C), aide (H).</summary>
        public void ReadSettings(Camera camera, Transform hero)
        {
            if (Input.GetKeyDown(KeyCode.X)) NextFilter();
            if (Input.GetKeyDown(KeyCode.F)) ToggleFocus();
            if (Input.GetKeyDown(KeyCode.R)) NextPose();
            if (Input.GetKeyDown(KeyCode.H)) _help = !_help;
            if (Input.GetKeyDown(KeyCode.C) && hero != null)
            {
                // Derrière le héros, à 4 m, un peu au-dessus.
                Vector3 back = Quaternion.Euler(0f, _yaw, 0f) * (Vector3.forward * -1f);
                _position = hero.position + back * 4f + Vector3.up * 0.8f;
                _pitch = 10f;
            }
        }

        private void NextFilter()
        {
            Filter = PhotoRules.Next(Filter);
            Grade();
        }

        private void ToggleFocus()
        {
            Focus = !Focus;
            Grade();
        }

        private void NextPose() => Pose = PhotoRules.Next(Pose);

        /// <summary>
        /// Une image du mode : clavier (Z Q S D, A / E), souris (bouton tenu hors de l'interface : regarder ; molette : champ), doigts ; la
        /// caméra est ramenée dans ses bornes autour du héros (<paramref name="hero"/> : le milieu du corps affiché, les pieds plus 1 m).
        /// </summary>
        public void Drive(Camera camera, Transform hero, float deltaTime)
        {
            if (!Active || camera == null) return;
            float dt = Mathf.Min(deltaTime, 0.1f);
            Quaternion flat = Quaternion.Euler(0f, _yaw, 0f);
            Vector3 move = Vector3.zero;
            if (Input.GetKey(Keys.Forward)) move += flat * Vector3.forward;
            if (Input.GetKey(Keys.Back)) move += flat * (Vector3.forward * -1f);
            if (Input.GetKey(Keys.Left)) move += flat * (Vector3.right * -1f);
            if (Input.GetKey(Keys.Right)) move += flat * Vector3.right;
            // Touches physiques (Keys) : KeyCode.Q est la touche A d'un clavier AZERTY (Q en QWERTY) : descendre ; E (même place) : monter.
            if (Input.GetKey(Keys.TurnLeft)) move += Vector3.down;
            if (Input.GetKey(Keys.TurnRight)) move += Vector3.up;
            _position += move * (float)PhotoRules.MoveSpeed * dt;

            // Souris : un bouton tenu, commencé hors de l'interface, tourne la vue ; la molette règle le champ.
            if (Input.touchCount == 0)
            {
                if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1)) _dragging = !OverInterface();
                else if (!Input.GetMouseButton(0) && !Input.GetMouseButton(1)) _dragging = false;
                if (_dragging) Look(Input.GetAxis("Mouse X") * (float)PhotoRules.LookSpeed, -Input.GetAxis("Mouse Y") * (float)PhotoRules.LookSpeed);
                float scroll = Input.mouseScrollDelta.y;
                if (scroll != 0f && !OverInterface()) _fov = (float)PhotoRules.Fov(_fov - scroll * PhotoRules.FovStep);
                _touchesBefore = 0;   // revue Codex de la PR #402 : plus aucun doigt : le prochain contact repart de sa propre place
            }
            else ReadTouches(flat, dt);

            Vector3 feet = hero != null ? hero.position - Vector3.up : _position;
            (double x, double y, double z) = PhotoRules.Clamp(_position.x, _position.y, _position.z, feet.x, feet.y, feet.z,
                StyleWorld.HasRelief ? (Func<double, double, double>)((gx, gz) => StyleWorld.StandHeight((float)gx, (float)gz)) : null);
            _position = new Vector3((float)x, (float)y, (float)z);
            Transform t = camera.transform;
            t.position = _position;
            t.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            camera.fieldOfView = _fov;
            if (Focus && _depth != null && hero != null)
            {
                (double start, double end) = PhotoRules.Focus(Vector3.Distance(_position, hero.position));
                _depth.gaussianStart.value = (float)start;
                _depth.gaussianEnd.value = (float)end;
            }
        }

        private void Look(float yaw, float pitch)
        {
            _yaw = (float)PhotoRules.Wrap(_yaw + yaw);
            _pitch = (float)PhotoRules.Pitch(_pitch + pitch);
        }

        /// <summary>
        /// Un doigt (hors des boutons) : regarder ; deux doigts : déplacer la caméra (glisser) et régler le champ (pincer). Revue Codex de la
        /// PR #402 : un écart ne se calcule qu'entre deux images où ce sont les mêmes doigts (identifiants), déjà posés ; un nouveau contact
        /// (<c>TouchPhase.Began</c>), un doigt changé ou levé, ou une image sans doigt (<see cref="Drive"/>) repartent des places du moment,
        /// sans reprendre celles d'un geste précédent. Un geste (à un ou deux doigts) dont un contact est sur l'interface est ignoré.
        /// </summary>
        private void ReadTouches(Quaternion flat, float dt)
        {
            int n = Mathf.Min(Input.touchCount, 2);
            bool same = n > 0 && n == _touchesBefore, overInterface = false;
            for (int i = 0; i < n; i++)
            {
                Touch t = Input.GetTouch(i);
                _touchNow[i] = t.position;
                if (t.phase == TouchPhase.Began || t.fingerId != _fingerBefore[i]) same = false;
                if (OverInterface(t.fingerId)) overInterface = true;
                _fingerBefore[i] = t.fingerId;
            }
            // Revue Codex de la PR #402 : un geste dont un doigt est sur l'interface (un bouton du mode) ne touche ni à la vue, ni à la place, ni
            // au champ ; le suivi est oublié, et le geste suivant repart de ses propres places.
            if (overInterface)
            {
                _touchesBefore = 0;
                return;
            }
            if (same)
            {
                float k = 1080f / Mathf.Max(1, Screen.height);
                if (n == 1)
                {
                    Vector2 d = (_touchNow[0] - _touchBefore[0]) * k;
                    Look(d.x * 0.15f, -d.y * 0.15f);
                }
                else if (n == 2)
                {
                    Vector2 mid = (_touchNow[0] + _touchNow[1]) * 0.5f, midBefore = (_touchBefore[0] + _touchBefore[1]) * 0.5f;
                    Vector2 d = (mid - midBefore) * k;
                    _position += (flat * new Vector3(-d.x, 0f, -d.y)) * 0.01f;
                    float pinch = (Vector2.Distance(_touchNow[0], _touchNow[1]) - Vector2.Distance(_touchBefore[0], _touchBefore[1])) * k;
                    _fov = (float)PhotoRules.Fov(_fov - pinch * 0.05f);
                }
            }
            _touchesBefore = n;
            _touchBefore[0] = _touchNow[0];
            _touchBefore[1] = _touchNow[1];
        }

        private readonly Vector2[] _touchNow = new Vector2[2];
        private readonly int[] _fingerBefore = { -1, -1 };

        private static bool OverInterface() =>
            UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();

        /// <summary>Relecture indépendante de la PR #402 : au toucher, le doigt lui-même (sans identifiant, uGUI ne regarde que la souris).</summary>
        private static bool OverInterface(int finger) =>
            UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject(finger);

        /// <summary>La pose demandée, appliquée au héros après le jeu (son orientation à l'image seulement).</summary>
        public void ApplyPose(Transform hero, Camera camera)
        {
            if (!Active || hero == null || camera == null) return;
            if (PhotoRules.PoseYaw(Pose, camera.transform.rotation.eulerAngles.y) is double yaw) hero.rotation = Quaternion.Euler(0f, (float)yaw, 0f);
        }

        /// <summary>Direction de la vue au sol (x, z) : ce que le cœur juge pour la carte postale.</summary>
        public (double X, double Z) Aim(Camera camera)
        {
            Vector3 f = camera != null ? camera.transform.forward : Vector3.forward;
            return (f.x, f.z);
        }

        // --- Volume d'URP propre au mode (filtres, vignette, profondeur de champ) ---------------------------------------------------

        private void EnsureVolume()
        {
            if (_volume != null || GraphicsSettings.currentRenderPipeline == null) return;
            var go = new GameObject("Mode photo : filtres et flou");
            UnityEngine.Object.DontDestroyOnLoad(go);
            _volume = go.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 50f;   // au-dessus du volume du style (10) ; seuls les réglages du filtre choisi sont pris
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _volume.sharedProfile = profile;
            _colors = profile.Add<ColorAdjustments>(false);
            _vignette = profile.Add<Vignette>(false);
            _depth = profile.Add<DepthOfField>(false);
            _volume.weight = 0f;
        }

        /// <summary>Recopie le filtre et le flou dans le volume (rien à recopier sans URP).</summary>
        private void Grade()
        {
            if (_volume == null) return;
            _volume.weight = Active ? 1f : 0f;
            PhotoGrade g = PhotoRules.Grade(Filter);
            bool on = Filter != PhotoFilter.Natural;
            _colors.saturation.overrideState = on;
            _colors.saturation.value = g.Saturation;
            _colors.contrast.overrideState = on;
            _colors.contrast.value = g.Contrast;
            _colors.postExposure.overrideState = on;
            _colors.postExposure.value = g.Exposure;
            _colors.colorFilter.overrideState = on;
            _colors.colorFilter.value = new Color(g.Red, g.Green, g.Blue);
            _vignette.intensity.overrideState = on;
            _vignette.intensity.value = g.Vignette;
            // Flou gaussien (le moins coûteux d'URP), seulement quand on le demande.
            _depth.active = Focus;
            _depth.mode.overrideState = true;
            _depth.mode.value = Focus ? DepthOfFieldMode.Gaussian : DepthOfFieldMode.Off;
            _depth.gaussianStart.overrideState = Focus;
            _depth.gaussianEnd.overrideState = Focus;
        }

        // --- Interface du mode (cachée à la capture) -------------------------------------------------------------------------------

        private void EnsureCanvas()
        {
            if (_canvas != null) return;
            UiKit.EnsureEvents();
            _canvas = UiKit.CreateCanvas("Mode photo", 30);
            RectTransform root = (RectTransform)_canvas.transform;
            _title = Label(root, UiFace.Title, 28f, UiKit.Dawn, TextAnchor.MiddleLeft, 40f, 40f, 600f, 36f);
            _title.Gold();
            _state = Label(root, UiFace.Body, 18f, UiKit.Ink, TextAnchor.MiddleLeft, 40f, 78f, 900f, 26f);
            _spot = Label(root, UiFace.Bold, 20f, UiKit.Teal, TextAnchor.MiddleLeft, 40f, 108f, 900f, 28f);
            _notice = Label(root, UiFace.Bold, 20f, UiKit.Ink, TextAnchor.MiddleCenter, 0f, 160f, 1920f, 60f);
            _help1 = Label(root, UiFace.Body, 16f, UiKit.Muted, TextAnchor.MiddleLeft, 40f, 1020f, 1840f, 24f);
            string[] names = { "button.take", "button.filter", "button.focus", "button.pose", "button.leave" };
            Action[] actions = { () => _takeAsked = true, NextFilter, ToggleFocus, NextPose, () => _leaveAsked = true };
            for (int i = 0; i < names.Length; i++)
            {
                UiButton b = UiKit.Button(root, names[i], "bouton_sobre", names[i], UiFace.Bold, i == 0 ? 20f : 16f, UiKit.Ink, actions[i]);
                _buttons.Add((b, "text.ui.v3243." + names[i]));
            }
            UiKit.Show(_canvas, false);
        }

        private readonly List<(UiButton Button, string Key)> _buttons = new List<(UiButton, string)>();

        private static UiText Label(Transform parent, UiFace face, float size, Color color, TextAnchor anchor, float x, float y, float w, float h)
        {
            UiText text = UiText.Create(parent, "Texte", face, size, color, anchor);
            UiKit.Place(text.Rect, new Vector2(x, y), new Vector2(w, h), Vector2.zero);
            return text;
        }

        /// <summary>Un message montré quelques secondes dans le mode (l'interface du jeu est cachée).</summary>
        public void Notice(string text)
        {
            if (_notice == null || string.IsNullOrEmpty(text)) return;
            // Deux lignes au plus : la carte postale, puis la photo enregistrée.
            string before = Time.unscaledTime <= _noticeUntil ? _notice.Value : "";
            int cut = before.IndexOf('\n');
            if (cut >= 0) before = before.Substring(cut + 1);
            _notice.Value = string.IsNullOrEmpty(before) ? text : before + "\n" + text;
            _noticeUntil = Time.unscaledTime + 4f;
        }

        /// <summary>Textes du mode, à chaque image (rien de coûteux : quelques lignes).</summary>
        private PhotoFilter _drawnFilter = (PhotoFilter)(-1);
        private HeroPose _drawnPose;
        private bool _drawnFocus, _drawnKnown;
        private int _drawnFov = -1;
        private EdS.World.PostcardSpot _drawnSpot;

        public void Draw(AdventureSession a, bool touch)
        {
            if (!Active || _canvas == null || a == null) return;
            float width = UiKit.Width;
            _title.Value = a.Text("text.ui.v3243.title");
            // Relecture indépendante de la PR #402 : les lignes ne se refont qu'au changement (aucune chaîne neuve à chaque image).
            int fov = Mathf.RoundToInt(_fov);
            if (Filter != _drawnFilter || Pose != _drawnPose || Focus != _drawnFocus || fov != _drawnFov)
            {
                _drawnFilter = Filter;
                _drawnPose = Pose;
                _drawnFocus = Focus;
                _drawnFov = fov;
                _state.Value = string.Format(a.Text("text.ui.v3243.state"), a.Text(PhotoRules.FilterKey(Filter)), a.Text(PhotoRules.PoseKey(Pose)),
                    a.Text(Focus ? "text.ui.v3243.on" : "text.ui.v3243.off"), fov);
            }
            EdS.World.PostcardSpot spot = a.World.PostcardSpotHere;
            bool known = spot != null && a.World.HasPostcard(spot.Id);
            if (!ReferenceEquals(spot, _drawnSpot) || known != _drawnKnown)
            {
                _drawnSpot = spot;
                _drawnKnown = known;
                _spot.Value = spot == null ? "" : known ? string.Format(a.Text("text.ui.v3243.viewpoint"), a.Text(spot.NameKey)) : a.Text("text.ui.v3243.viewpoint_unknown");
            }
            UiKit.Place(_notice.Rect, new Vector2(0f, 160f), new Vector2(width, 60f), Vector2.zero);
            if (Time.unscaledTime > _noticeUntil) _notice.Value = "";
            _help1.Value = _help ? a.Text(touch ? "text.ui.v3243.help_touch" : "text.ui.v3243.help") : "";
            for (int i = 0; i < _buttons.Count; i++)
            {
                (UiButton b, string key) = _buttons[i];
                b.Text.Value = a.Text(key);
                float h = i == 0 ? 72f : 52f, y = i == 0 ? 360f : 448f + (i - 1) * 64f;
                UiKit.Place(b.Rect, new Vector2(width - 40f, y), new Vector2(200f, h), new Vector2(1f, 0f));
            }
        }

        // --- Capture --------------------------------------------------------------------------------------------------------------

        /// <summary>Dossier des photos du joueur.</summary>
        public static string Folder => Path.Combine(Application.persistentDataPath, PhotoRules.Folder);

        /// <summary>
        /// Prend la photo à la fin de l'image (l'interface du mode cachée pour cette image), l'enregistre dans <see cref="Folder"/> et, si
        /// <paramref name="postcard"/> n'est pas null, en garde une copie réduite pour l'album (<see cref="PhotoRules.PostcardFile"/>, au plus
        /// <see cref="PhotoRules.PostcardWidth"/> de large). <paramref name="done"/> : (fichier ou motif de l'échec, photo enregistrée, motif de
        /// l'échec de la seule copie de l'album ou null) ; si seule la copie échoue, la photo est bien enregistrée et le message le dit.
        /// </summary>
        public void Capture(MonoBehaviour host, string postcard, Action<string, bool, string> done)
        {
            if (_capturing || host == null) return;
            _capturing = true;
            host.StartCoroutine(CaptureAtEndOfFrame(postcard, done));
        }

        private IEnumerator CaptureAtEndOfFrame(string postcard, Action<string, bool, string> done)
        {
            if (_canvas != null) _canvas.enabled = false;
            yield return new WaitForEndOfFrame();
            Texture2D shot = null;
            string file = null;
            try
            {
                shot = ScreenCapture.CaptureScreenshotAsTexture();
                byte[] png = shot != null ? shot.EncodeToPNG() : null;
                if (png == null) throw new IOException("image vide");
                Directory.CreateDirectory(Folder);
                DateTime now = DateTime.Now;
                string path = Path.Combine(Folder, PhotoRules.PhotoFile(now, 0));
                for (int i = 1; File.Exists(path) && i < 100; i++) path = Path.Combine(Folder, PhotoRules.PhotoFile(now, i));
                File.WriteAllBytes(path, png);
                file = Path.GetFileName(path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is NotSupportedException || e is ArgumentException)
            {
                Debug.LogException(e);
                done?.Invoke(e.Message, false, null);
            }
            // Relecture indépendante de la PR #402 : la copie de l'album est réduite (l'album la garde en mémoire), et son échec seul ne dit pas
            // que la photo est perdue.
            if (file != null)
            {
                string copyError = null;
                if (postcard != null)
                {
                    try
                    {
                        File.WriteAllBytes(Path.Combine(Folder, PhotoRules.PostcardFile(postcard)), Reduced(shot));
                        PostcardPhotos.Forget(postcard);
                    }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is NotSupportedException || e is ArgumentException)
                    {
                        Debug.LogException(e);
                        copyError = e.Message;
                    }
                }
                done?.Invoke(file, true, copyError);
            }
            if (shot != null) UnityEngine.Object.Destroy(shot);
            if (_canvas != null) _canvas.enabled = true;
            _capturing = false;
        }

        /// <summary>La capture réduite pour l'album (PNG, <see cref="PhotoRules.PostcardSize"/>), par le processeur graphique.</summary>
        private static byte[] Reduced(Texture2D shot)
        {
            (int w, int h) = PhotoRules.PostcardSize(shot.width, shot.height);
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 0);
            RenderTexture before = RenderTexture.active;
            Texture2D small = new Texture2D(w, h, TextureFormat.RGBA32, false);
            try
            {
                Graphics.Blit(shot, rt);
                RenderTexture.active = rt;
                small.ReadPixels(new Rect(0f, 0f, w, h), 0, 0);
                small.Apply();
                byte[] png = small.EncodeToPNG();
                if (png == null) throw new IOException("image réduite vide");
                return png;
            }
            finally
            {
                RenderTexture.active = before;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.Destroy(small);
            }
        }
    }

    /// <summary>V3.24.3 : les photos du joueur qui accompagnent les cartes postales de l'album, lues une fois puis gardées.</summary>
    internal static class PostcardPhotos
    {
        private static readonly Dictionary<string, Texture2D> Read = new Dictionary<string, Texture2D>();

        /// <summary>La photo du joueur pour le point de vue <paramref name="viewpoint"/>, ou null (pas encore prise, ou illisible).</summary>
        public static Texture2D For(string viewpoint)
        {
            if (Read.TryGetValue(viewpoint, out Texture2D known)) return known;
            Texture2D tex = null;
            try
            {
                string path = Path.Combine(PhotoMode.Folder, PhotoRules.PostcardFile(viewpoint));
                if (File.Exists(path))
                {
                    tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (!ImageConversion.LoadImage(tex, File.ReadAllBytes(path), true))   // sans copie gardée côté processeur
                    {
                        UnityEngine.Object.Destroy(tex);
                        tex = null;
                    }
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
            {
                Debug.LogException(e);
                tex = null;
            }
            Read[viewpoint] = tex;
            return tex;
        }

        /// <summary>
        /// Relecture indépendante de la PR #402 : détruit toutes les photos lues (l'album se ferme) ; elles se relisent à la prochaine ouverture.
        /// </summary>
        public static void Clear()
        {
            foreach (Texture2D tex in Read.Values) if (tex != null) UnityEngine.Object.Destroy(tex);
            Read.Clear();
        }

        /// <summary>Oublie la photo lue (une nouvelle vient d'être prise).</summary>
        public static void Forget(string viewpoint)
        {
            if (Read.TryGetValue(viewpoint, out Texture2D old) && old != null) UnityEngine.Object.Destroy(old);
            Read.Remove(viewpoint);
        }
    }
}
