using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace EdS.Game
{
    /// <summary>
    /// Essai réaliste 6 (choix de Damien du 27 octobre 2026 : « je veux vraiment le meilleur », interface « Fragments du Seuil ») : outils
    /// de l'interface uGUI construite par le code. Un canevas plein écran (écran de référence 1920 × 1080, mis à l'échelle sur la
    /// hauteur), des images tirées des dessins exportés des maquettes (<c>Resources/EdsInterface/Hud</c>, deux fois la taille d'affichage)
    /// et des icônes peintes (<c>Resources/EdsInterface/Peintes</c>). Coordonnées en pixels de l'écran de référence, origine en haut à
    /// gauche comme l'ancienne interface (IMGUI).
    /// </summary>
    public static class UiKit
    {
        public const float ReferenceWidth = 1920f, ReferenceHeight = 1080f;

        /// <summary>Les dessins sont exportés au double de leur taille d'affichage.</summary>
        private const float SpritePixelsPerUnit = 200f;

        private static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, Texture2D> Textures = new Dictionary<string, Texture2D>();

        /// <summary>Couleurs de l'interface : lumière du Seuil (aube : or, rose, turquoise), or fin, texte, gris bleuté.</summary>
        public static readonly Color Dawn = new Color(1f, 0.847f, 0.541f), Rose = new Color(1f, 0.616f, 0.722f), Teal = new Color(0.561f, 0.961f, 0.91f),
            Gold = new Color(0.886f, 0.706f, 0.353f), Ink = new Color(0.933f, 0.953f, 0.973f), Muted = new Color(0.624f, 0.698f, 0.769f),
            Night = new Color(0.043f, 0.063f, 0.094f), Health = new Color(0.89f, 0.196f, 0.29f), Endurance = new Color(1f, 0.706f, 0.247f),
            Resonance = new Color(0.706f, 0.549f, 1f), Danger = new Color(1f, 0.29f, 0.37f);

        /// <summary>Canevas plein écran par-dessus le jeu (sous l'ancienne interface IMGUI, qui reste dessinée au-dessus).</summary>
        public static Canvas CreateCanvas(string name, int order)
        {
            var go = new GameObject(name);
            Object.DontDestroyOnLoad(go);
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;   // même hauteur partout, comme l'écran virtuel de 1080 de haut d'avant
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        /// <summary>Largeur de l'écran de référence à la hauteur 1080 (plus de 1920 sur un écran plus large).</summary>
        public static float Width => Screen.height > 0 ? ReferenceHeight * Screen.width / Screen.height : ReferenceWidth;

        /// <summary>V3.02 (5/n) : images de l'interface demandées pendant la lecture du catalogue, lues en arrière-plan.</summary>
        private static readonly Dictionary<string, ResourceRequest> Waiting = new Dictionary<string, ResourceRequest>();

        /// <summary>Texture d'un fichier de <c>Resources</c> (null s'il manque), gardée.</summary>
        public static Texture2D Texture(string path)
        {
            if (Textures.TryGetValue(path, out Texture2D known)) return known;
            // V3.02 (5/n) : pendant la lecture du catalogue, une image pas encore lue l'est en arrière-plan (null en attendant) : une lecture
            // immédiate attendrait la fin du catalogue (StyleCatalog.Pending).
            if (Waiting.TryGetValue(path, out ResourceRequest waiting))
            {
                if (!waiting.isDone && StyleCatalog.Pending) return null;
                Waiting.Remove(path);
            }
            else if (StyleCatalog.Pending)
            {
                Waiting[path] = Resources.LoadAsync<Texture2D>(path);
                return null;
            }
            Texture2D texture = waiting != null ? waiting.asset as Texture2D : Resources.Load<Texture2D>(path);
            if (texture != null) texture.wrapMode = TextureWrapMode.Clamp;
            Textures[path] = texture;
            return texture;
        }

        /// <summary>Oublie la texture d'un fichier de <c>Resources</c> et libère sa mémoire (écrans passagers : logo, écran titre). Sans effet si elle n'a pas été prise.</summary>
        public static void Forget(string path)
        {
            if (path == null || !Textures.TryGetValue(path, out Texture2D known)) return;
            Textures.Remove(path);
            if (known != null) Resources.UnloadAsset(known);
        }

        /// <summary>
        /// Image d'interface (<c>Resources/EdsInterface/Hud/name</c>) ; <paramref name="border"/> : bords à garder entiers quand on l'étire
        /// (pixels d'affichage), 0 pour une image simple. Null si le fichier manque (le jeu continue sans cette image).
        /// </summary>
        public static Sprite Sprite(string name, float border = 0f)
        {
            string key = name + "|" + border;
            if (Sprites.TryGetValue(key, out Sprite known)) return known;
            Texture2D texture = Texture("EdsInterface/Hud/" + name);
            Sprite sprite = texture == null ? null : UnityEngine.Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f),
                SpritePixelsPerUnit, 0u, SpriteMeshType.FullRect, new Vector4(border, border, border, border) * 2f);
            Sprites[key] = sprite;
            return sprite;
        }

        /// <summary>
        /// Sous-lot V2.12 (décision de Damien du 9 novembre 2026 : la pierre) : fond d'une grande fenêtre (livre : sac, boutique, dialogue ; forge,
        /// voyage, réglages) : la planche de Fantasy Wooden GUI choisie au catalogue, bords gardés entiers en proportion de l'image
        /// (<see cref="StyleCatalog.GuiBorderFraction"/>) ; sinon la dalle du jeu. Les petits cadres (infobulle, avis, aide, quête) gardent la dalle.
        /// </summary>
        public static Sprite WindowSprite()
        {
            StyleCatalog catalog = StyleCatalog.Loaded;
            Texture2D board = catalog != null ? catalog.GuiBoard() : null;
            if (board == null) return Sprite("dalle", 40f);
            string key = "board|" + board.name + "|" + catalog.GuiBorderFraction;
            if (Sprites.TryGetValue(key, out Sprite made) && made != null) return made;
            float b = Mathf.Clamp(catalog.GuiBorderFraction, 0f, 0.45f) * Mathf.Min(board.width, board.height);
            Sprite plank = UnityEngine.Sprite.Create(board, new Rect(0f, 0f, board.width, board.height), new Vector2(0.5f, 0.5f), SpritePixelsPerUnit, 0u,
                SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            Sprites[key] = plank;
            return plank;
        }

        /// <summary>Icône peinte (<c>Resources/EdsInterface/Peintes/name</c>) ; null si elle manque.</summary>
        /// <summary>
        /// Sous-lot V2.11 : icône d'un objet de l'inventaire ou d'une boutique : celle du pack de CraftPix choisie par la préparation
        /// (<see cref="StyleCatalog.ItemIcon"/>), sinon l'icône peinte du jeu (<paramref name="fallback"/>).
        /// </summary>
        public static Sprite ItemIcon(string itemId, string fallback)
        {
            if (itemId == EdS.World.CardMatch.RareDeck) return Icon(fallback);   // V2.32.1 : le dos doré du jeu rare, jamais une icône du pack
            StyleCatalog catalog = StyleCatalog.Loaded;
            Texture2D pack = catalog != null ? catalog.ItemIcon(itemId) : null;
            if (pack == null) return Icon(fallback);
            string key = "pack|" + itemId;
            if (Sprites.TryGetValue(key, out Sprite known) && known != null) return known;
            Sprite sprite = UnityEngine.Sprite.Create(pack, new Rect(0f, 0f, pack.width, pack.height), new Vector2(0.5f, 0.5f), 100f);
            Sprites[key] = sprite;
            return sprite;
        }

        public static Sprite Icon(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            string key = "icone|" + name;
            if (Sprites.TryGetValue(key, out Sprite known)) return known;
            Texture2D texture = Texture("EdsInterface/Peintes/" + name);
            Sprite sprite = texture == null ? null : UnityEngine.Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
            Sprites[key] = sprite;
            return sprite;
        }

        /// <summary>Nœud vide (rectangle) dans <paramref name="parent"/>.</summary>
        public static RectTransform Node(Transform parent, string name)
        {
            var go = new GameObject(name);
            RectTransform rect = go.AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        /// <summary>
        /// Place un rectangle de taille <paramref name="size"/> dont le point <paramref name="pivot"/> (0 à 1, origine en haut à gauche)
        /// est en <paramref name="position"/> pixels depuis le coin haut gauche du parent.
        /// </summary>
        public static RectTransform Place(RectTransform rect, Vector2 position, Vector2 size, Vector2 pivot)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(pivot.x, 1f - pivot.y);
            rect.sizeDelta = size;
            rect.anchoredPosition = new Vector2(position.x, -position.y);
            return rect;
        }

        /// <summary>Étire un rectangle sur tout son parent (marges en pixels).</summary>
        public static RectTransform Fill(RectTransform rect, float margin = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(margin, margin);
            rect.offsetMax = new Vector2(-margin, -margin);
            return rect;
        }

        /// <summary>Image (sprite) teintée ; type simple, étiré en 9 parties si le sprite a des bords, ou à remplissage.</summary>
        public static Image Image(Transform parent, string name, Sprite sprite, Color color, Image.Type type = UnityEngine.UI.Image.Type.Simple)
        {
            RectTransform rect = Node(parent, name);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.type = sprite == null ? UnityEngine.UI.Image.Type.Simple : type;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>Image brute (texture entière, ou une partie par <see cref="RawImage.uvRect"/>).</summary>
        public static RawImage Raw(Transform parent, string name, Texture texture, Color color)
        {
            RectTransform rect = Node(parent, name);
            RawImage image = rect.gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>
        /// Masque à la forme de <paramref name="sprite"/> (sa transparence) : ses enfants ne se dessinent que dedans ; la forme elle-même
        /// ne se voit pas. Sans dessin, un masque rectangulaire.
        /// </summary>
        public static RectTransform Mask(Transform parent, string name, Sprite sprite)
        {
            if (sprite == null)
            {
                RectTransform plain = Node(parent, name);
                plain.gameObject.AddComponent<RectMask2D>();
                return plain;
            }
            Image shape = Image(parent, name, sprite, Color.white);
            Mask mask = shape.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = false;
            return shape.rectTransform;
        }

        /// <summary>Montre ou cache sans détruire (évite un SetActive par image quand rien ne change).</summary>
        public static void Show(Component c, bool shown)
        {
            if (c != null && c.gameObject.activeSelf != shown) c.gameObject.SetActive(shown);
        }

        /// <summary>
        /// V3.26.1 : groupe d'opacité posé une fois sur <paramref name="c"/> ; <paramref name="apart"/> : il garde sa pleine opacité quand un parent
        /// s'efface (l'étoile de la quête sur la boussole et la carte).
        /// </summary>
        public static CanvasGroup Group(Component c, bool apart = false)
        {
            CanvasGroup group = c.gameObject.AddComponent<CanvasGroup>();
            group.ignoreParentGroups = apart;
            return group;
        }

        /// <summary>V3.26.1 : opacité d'un groupe, écrite seulement quand elle change.</summary>
        public static void Fade(CanvasGroup group, float alpha)
        {
            if (group != null && group.alpha != alpha) group.alpha = alpha;
        }

        /// <summary>Couleur avec une autre opacité.</summary>
        public static Color Alpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        /// <summary>
        /// Essai réaliste 6, étape 2 : système d'évènements de uGUI (clics et survol des écrans), créé une fois s'il n'y en a pas ; il lit
        /// la souris et le doigt par l'ancien gestionnaire d'entrées, celui du jeu.
        /// </summary>
        /// <remarks>
        /// Correctifs du 21 décembre 2026 (« There are 2 event systems in the scene » à chaque image) : pendant le logo et l'écran titre, le
        /// jeu coupe l'EventSystem (<c>EdsGame.LockInput</c>) : coupé, il n'est plus <c>EventSystem.current</c>, et un écran créé dessous en
        /// faisait un second, actif sous le titre, puis en double après lui. On regarde donc s'il en existe un, coupé ou non, et on n'en crée
        /// jamais un autre ; celui du titre est rendu par le même verrou.
        /// </remarks>
        public static void EnsureEvents()
        {
            if (EventSystem.current != null || _events != null) return;
            EventSystem[] there = Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None);   // un composant coupé est trouvé aussi
            if (there.Length > 0)
            {
                _events = there[0];
                return;
            }
            var go = new GameObject("Évènements de l'interface");
            Object.DontDestroyOnLoad(go);
            _events = go.AddComponent<EventSystem>();
            go.AddComponent<StandaloneInputModule>();
        }

        /// <summary>Le seul système d'évènements du jeu (gardé même quand il est coupé).</summary>
        private static EventSystem _events;

        /// <summary>
        /// Rend <paramref name="target"/> cliquable : clic (gauche ou doigt), clic droit, survol ; le graphisme reçoit les rayons (une image
        /// transparente aussi).
        /// </summary>
        public static UiPointer Pointer(Graphic target)
        {
            target.raycastTarget = true;
            UiPointer pointer = target.gameObject.GetComponent<UiPointer>();
            return pointer != null ? pointer : target.gameObject.AddComponent<UiPointer>();
        }

        /// <summary>
        /// Sous-lot V1.5 : rend <paramref name="target"/> glissable (souris ou doigt) ; le graphisme reçoit les rayons. Un glissé ne compte
        /// pas comme un clic : uGUI envoie le clic quand le doigt se lève sur l'image de départ, même après un glissé, et
        /// <see cref="UiPointer"/> l'ignore alors (relecture indépendante de la PR #71).
        /// </summary>
        public static UiDrag Drag(Graphic target)
        {
            target.raycastTarget = true;
            UiDrag drag = target.gameObject.GetComponent<UiDrag>();
            return drag != null ? drag : target.gameObject.AddComponent<UiDrag>();
        }

        /// <summary>Sous-lot V1.5 : <paramref name="target"/> reçoit ce qu'on y lâche (un glissé qui finit dessus).</summary>
        public static UiDrop Drop(Graphic target)
        {
            target.raycastTarget = true;
            UiDrop drop = target.gameObject.GetComponent<UiDrop>();
            return drop != null ? drop : target.gameObject.AddComponent<UiDrop>();
        }

        /// <summary>Bouton : dessin étiré en 9 parties, texte au milieu, action au clic ; plus clair au survol.</summary>
        public static UiButton Button(Transform parent, string name, string sprite, string label, UiFace face, float size, Color textColor, System.Action click,
            System.Action refused = null)
        {
            Image plate = Image(parent, name, Sprite(sprite, 12f), Color.white, UnityEngine.UI.Image.Type.Sliced);
            UiText text = UiText.Create(plate.rectTransform, "Texte", face, size, textColor, TextAnchor.MiddleCenter, 10f, true);
            Fill(text.Rect);
            text.Value = label;
            var button = new UiButton(plate, text);
            button.Enable(true);
            UiPointer pointer = Pointer(plate);
            // Essai réaliste 7 : un clic sonne (un bouton grisé répond par l'erreur), le survol d'un bouton actif glisse doucement.
            pointer.Left = () =>
            {
                UiSounds.Play(button.Enabled ? UiCue.Click : UiCue.Error);
                if (button.Enabled) click?.Invoke();
                else refused?.Invoke();   // V2.70 : un bouton grisé dit pourquoi (voyage rapide refusé)
            };
            pointer.Enter = () =>
            {
                // Relecture de l'essai 7 : au doigt, uGUI envoie le survol à l'appui ; seule la souris fait le son de survol.
                if (button.Enabled && !pointer.Touch) UiSounds.Play(UiCue.Hover);
                button.Hover(true);
            };
            pointer.Exit = () => button.Hover(false);
            return button;
        }
    }

    /// <summary>Essai réaliste 6, étape 2 : clic, clic droit et survol d'un élément de l'interface uGUI.</summary>
    public sealed class UiPointer : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler, IPointerUpHandler
    {
        public System.Action Left, Right, Enter, Exit;

        /// <summary>
        /// V2.70 (essai joué du 30 novembre 2026, point 4 : « le premier clic sur un bouton n'est souvent pas pris en compte ») : un relâchement
        /// sans clic derrière lui est écrit dans le journal du jeu (<see cref="ClickWatch"/>), avec le bouton et ce qui s'est passé.
        /// </summary>
        public void OnPointerUp(PointerEventData eventData) => ClickWatch.Up(name, eventData);

        /// <summary>Relecture de l'essai 7 : le dernier passage vient d'un doigt (identifiant de pointeur positif), pas de la souris.</summary>
        public bool Touch { get; private set; }

        public void OnPointerClick(PointerEventData eventData)
        {
            // Sous-lot V1.5 (relecture indépendante de la PR #71) : la fin d'un glissé n'est pas un clic (uGUI envoie les deux quand le doigt
            // se lève sur l'image d'où il est parti).
            ClickWatch.Clicked(name);
            if (eventData.dragging)
            {
                // V3.14.1 (essai joué du 10 décembre 2026, matin : des clics du sac sans effet ni ligne au journal) : un clic pris pour la fin
                // d'un glissé est écrit, avec le déplacement entre l'appui et le relâchement.
                Debug.Log("Clic pris pour un glissé : « " + name + " » (déplacement " + (eventData.position - eventData.pressPosition).magnitude.ToString("0")
                    + " px, glissé par « " + (eventData.pointerDrag != null ? eventData.pointerDrag.name : "rien") + " »)");
                return;
            }
            if (eventData.button == PointerEventData.InputButton.Right) Right?.Invoke();
            else if (eventData.button == PointerEventData.InputButton.Left) Left?.Invoke();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            Touch = eventData.pointerId >= 0;
            Enter?.Invoke();
        }

        public void OnPointerExit(PointerEventData eventData) => Exit?.Invoke();
    }

    /// <summary>
    /// Sous-lot V1.5 : début, suite et fin d'un glissé (souris ou doigt), avec la place du pointeur à l'écran (pixels). Le lâcher sur une
    /// cible passe par <see cref="UiDrop"/>, appelé avant la fin du glissé.
    /// </summary>
    public sealed class UiDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public System.Action<Vector2> Begin, Move, End;

        public void OnBeginDrag(PointerEventData eventData) => Begin?.Invoke(eventData.position);

        public void OnDrag(PointerEventData eventData) => Move?.Invoke(eventData.position);

        public void OnEndDrag(PointerEventData eventData) => End?.Invoke(eventData.position);
    }

    /// <summary>Sous-lot V1.5 : cible d'un glissé (une place de la barre des compétences).</summary>
    public sealed class UiDrop : MonoBehaviour, IDropHandler
    {
        public System.Action Dropped;

        public void OnDrop(PointerEventData eventData) => Dropped?.Invoke();
    }

    /// <summary>Essai réaliste 6, étape 2 : un bouton de l'interface (plaque, texte, actif ou grisé, éclairci au survol).</summary>
    public sealed class UiButton
    {
        private bool _hover;

        public Image Plate { get; }
        public UiText Text { get; }
        public bool Enabled { get; private set; } = true;
        public RectTransform Rect => Plate.rectTransform;

        public UiButton(Image plate, UiText text)
        {
            Plate = plate;
            Text = text;
        }

        public void Enable(bool enabled)
        {
            Enabled = enabled;
            Paint();
        }

        public void Hover(bool hover)
        {
            _hover = hover;
            Paint();
        }

        // Relecture : uGUI ramène les couleurs à 1 (sommets en Color32) : un peu plus sombre au repos, pleine lumière au survol.
        private void Paint() => Plate.color = !Enabled ? new Color(0.8f, 0.8f, 0.8f, 0.35f) : _hover ? Color.white : new Color(0.84f, 0.84f, 0.86f, 1f);
    }

    /// <summary>
    /// V2.70 : surveille les relâchements sur l'interface uGUI : un bouton relâché sans que uGUI envoie le clic dans les deux images suivantes
    /// (relâché sur un autre objet, image trop longue) est écrit dans <c>Player.log</c> (« Relâché sans clic »), avec ce qui s'est passé. Un
    /// glissé n'en est pas un (il n'envoie jamais de clic). Aucun effet sur le jeu.
    /// </summary>
    public static class ClickWatch
    {
        private static string _name;
        private static int _frame = -1;
        private static string _detail;

        public static void Up(string name, PointerEventData data)
        {
            if (data.dragging) return;
            _name = name;
            _frame = Time.frameCount;
            string over = data.pointerEnter != null ? data.pointerEnter.name : "rien";
            _detail = "relâché sur « " + over + " », image " + (Time.unscaledDeltaTime * 1000f).ToString("0") + " ms, déplacement "
                + (data.position - data.pressPosition).magnitude.ToString("0") + " px";
        }

        /// <summary>Le clic de <paramref name="name"/> est arrivé : rien à signaler.</summary>
        public static void Clicked(string name)
        {
            if (name == _name) _frame = -1;
        }

        private static readonly List<RaycastResult> _hits = new List<RaycastResult>();

        /// <summary>
        /// V3.14.1 (essai joué du 10 décembre 2026, matin : les clics sur les cases de droite du sac ne faisaient rien, sans « Sac : porter »
        /// ni « Relâché sans clic » au journal) : à l'appui et au relâchement du bouton gauche, quand un écran de l'aventure est ouvert,
        /// écrit les trois premiers éléments de l'interface sous la souris (nom, parent, toile, ordre), pour trouver ce qui prend le clic.
        /// Gardée dans le jeu livré (les essais se font sur lui) : une ligne par appui ou relâchement, écran ouvert seulement ; un appui et
        /// un relâchement dans la même image ne font qu'une ligne « relâché ». Au doigt : seulement avec la souris simulée par le toucher.
        /// </summary>
        public static void TraceClicks(bool screenOpen)
        {
            if (!screenOpen || EventSystem.current == null) return;
            bool down = Input.GetMouseButtonDown(0), up = Input.GetMouseButtonUp(0);
            if (!down && !up) return;
            Vector3 mouse = Input.mousePosition;
            var data = new PointerEventData(EventSystem.current) { position = new Vector2(mouse.x, mouse.y) };
            _hits.Clear();
            EventSystem.current.RaycastAll(data, _hits);
            var line = new System.Text.StringBuilder(up ? "Clic (relâché) à " : "Clic (appui) à ");
            line.Append(((int)data.position.x).ToString()).Append(", ").Append(((int)data.position.y).ToString()).Append(" :");
            if (_hits.Count == 0) line.Append(" rien");
            for (int i = 0; i < _hits.Count && i < 3; i++)
            {
                GameObject go = _hits[i].gameObject;
                Transform parent = go.transform.parent;
                Canvas canvas = go.GetComponentInParent<Canvas>();
                line.Append(i == 0 ? " « " : " ; « ").Append(go.name).Append(" » dans « ").Append(parent != null ? parent.name : "rien").Append(" »")
                    .Append(" (").Append(canvas != null ? canvas.name : "sans toile").Append(", ").Append(_hits[i].sortingOrder.ToString())
                    .Append(", ").Append(_hits[i].depth.ToString()).Append(")");
            }
            Debug.Log(line.ToString());
        }

        /// <summary>À appeler à chaque image de l'aventure.</summary>
        public static void Tick()
        {
            if (_frame < 0) return;
            int age = Time.frameCount - _frame;
            if (age < 2) return;
            if (age < 10) Debug.Log("Relâché sans clic : « " + _name + " » (" + _detail + ")");   // plus ancien : un autre écran l'a laissé, pas de bruit
            _frame = -1;
        }
    }
}
