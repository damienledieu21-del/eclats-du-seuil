using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// Sous-lot V2.55 (sujet 13, « L'âme du jeu » : écran titre vivant) : l'écran titre au lancement, après l'ouverture du logo (V2.54). Les règles
    /// (décor de la saison et de l'heure du monde avec fondu, Envers, crépuscule, placement du personnage, du logo et du menu, fondus) sont dans le
    /// cœur (<see cref="TitleScreen"/>) et l'état du menu dans <see cref="TitleMenu"/> (testés) ; ici, seulement l'affichage et la lecture des
    /// appuis : le décor (deux peintures mélangées, dérive très lente), le héros du joueur (son vrai modèle, rendu par une caméra à part dans une
    /// texture transparente, éclairé de la teinte du décor par une lumière qui ne touche que lui), le logo avec la devise, et le menu (Continuer s'il y
    /// a une sauvegarde, Nouvelle partie, Réglages, Quitter) au clavier (flèches, Entrée, Échap), à la souris et au doigt. Le jeu attend dessous, inerte.
    /// Aucune allocation par image (chemins calculés une fois, textures en cache) ; les images et la caméra sont libérées à la fin.
    /// </summary>
    public sealed class TitleView
    {
        /// <summary>Couche d'Unity prise par le héros pendant l'écran titre (la caméra et la lumière du héros ne voient que celle-ci) ; rendue ensuite à ses couches.</summary>
        private const int HeroLayer = 31;

        private bool _pending;
        private float _shown = -1f, _leaving = -1f, _rescan;
        private TitleMix _mix;

        /// <summary>V3.02 : dernière peinture de fond dessinée (gardée tant que la suivante se lit).</summary>
        private Texture2D _lastBack;
        private TitleMenu _menu;
        private TitleAction _choice;
        private Vector3 _lastMouse;
        private bool _downSeen;   // V2.96 (défaut 1) : l'appui du clic en cours a été vu
        private bool _menuRead;   // V2.96 (relecture de la PR #312) : le menu répondait déjà à l'image précédente
        private string _qualityRow = "", _brightnessRow = "", _volumeRow = "", _fullscreenRow = "", _resolutionRow = "";
        private string _qualityHint = "";   // V2.99 : aide de la rangée de la qualité (dépend de la machine et du réglage)
        private readonly string[] _paths = new string[18];
        private readonly List<Transform> _parts = new List<Transform>();
        private readonly List<int> _layers = new List<int>();
        private Transform _hero;
        private GameObject _rig;
        private Camera _camera;
        private Light _light;
        private RenderTexture _texture;

        /// <summary>L'écran titre n'est pas terminé (il couvre le jeu, qui attend).</summary>
        public bool Pending => _pending;

        /// <summary>L'interface du jeu peut se montrer (<see cref="TitleScreen.GameUiShown"/>).</summary>
        public bool ShowsGameUi => TitleScreen.GameUiShown(_pending, _leaving);

        /// <summary>V3.01 : texte de l'étape de la préparation, écrit sous le logo tant que l'écran n'est pas apparu (null : rien).</summary>
        public string Preparing { get; set; }

        /// <summary>
        /// V3.01 (relevé du jeu construit, 4 décembre 2026 : écran titre à 6 à 10 images/s, la caméra du jeu dessinant toute la zone sous la
        /// peinture opaque) : l'écran cache-t-il entièrement le jeu (fond sombre d'avant l'apparition, ou peinture tout opaque) ? Le jeu coupe
        /// alors sa caméra.
        /// </summary>
        public bool Covers => _pending && (_shown < 0f || TitleScreen.Opacity(_shown, _leaving) >= 1f);

        /// <summary>
        /// V3.01 (même essai : « Continuer » et « Réglages » ne répondaient pas au clic, la touche Entrée oui) : un clic court tombé entre deux
        /// images n'est pas vu par <c>Input.GetMouseButtonDown</c> à 6 images/s ; les événements de l'IMGUI, eux, arrivent un à un. Appelé au
        /// début de <c>OnGUI</c> : appui et relâchement du bouton gauche gardés pour la lecture du menu suivante, sauf ceux déjà vus par
        /// <c>Input</c> dans la même image.
        /// </summary>
        public void OnGui()
        {
            Event e = Event.current;
            // Relecture indépendante de la PR #318 : OnGUI vient après Update ; un appui de l'image où le menu ne répondait pas encore
            // (l'entrée du titre) n'est pas gardé pour la première lecture du menu (V2.96 : un appui d'avant le menu n'est pas un clic).
            if (e == null || e.button != 0 || !_pending || !_menuRead) return;
            if (e.type == EventType.MouseDown && _inputDownFrame != Time.frameCount) _guiDown = true;
            else if (e.type == EventType.MouseUp && _inputUpFrame != Time.frameCount) _guiUp = true;
        }

        private bool _guiDown, _guiUp;
        private int _inputDownFrame = -1, _inputUpFrame = -1;

        /// <summary>Prépare l'écran : le jeu attend jusqu'à ce que le joueur ait choisi.</summary>
        public void Begin()
        {
            // V2.86 : l'écran peut revenir (« Quitter l'aventure ») ; il repart de zéro (apparition, menu, choix).
            _pending = true;
            _shown = -1f;
            _leaving = -1f;
            _choice = TitleAction.None;
            _guiDown = _guiUp = false;
        }

        /// <summary>Annule l'écran (pas de partie à montrer, ou démarrage en erreur) et libère tout.</summary>
        public void Cancel()
        {
            _pending = false;
            Hide();
            Release();
        }

        /// <summary>Le choix fait (Continuer ou Nouvelle partie), une seule fois ; <see cref="TitleAction.None"/> sinon.</summary>
        public TitleAction TakeChoice()
        {
            TitleAction c = _choice;
            _choice = TitleAction.None;
            return c;
        }

        // Revue Codex de la PR #287 : Unity applique plein écran et résolution en fin d'image (parfois plus tard) ; l'écran relit les libellés dès
        // que la taille ou le mode affichés changent, sans délai fixe.
        private int _shownWidth = -1, _shownHeight = -1;
        private bool _shownFullscreen;

        /// <summary>
        /// Avance l'écran. <paramref name="canShow"/> : les données sont prêtes et le logo d'ouverture est fini ; <paramref name="hero"/> : le héros du
        /// joueur (null : sans héros) ; <paramref name="mix"/> : le décor du moment ; <paramref name="hasSave"/> : une sauvegarde existe (Continuer).
        /// </summary>
        public void Tick(float unscaledDelta, bool canShow, Transform hero, TitleMix mix, bool hasSave)
        {
            if (_menu != null && (Screen.width != _shownWidth || Screen.height != _shownHeight || Screen.fullScreen != _shownFullscreen)) RefreshRows();
            if (!_pending) return;
            _mix = mix;
            if (_shown < 0f && canShow)
            {
                _shown = 0f;
                _menu = new TitleMenu(hasSave, !Application.isMobilePlatform);
                _lastMouse = Input.mousePosition;
                RefreshRows();
                SetUpHero(hero);
            }
            if (_shown < 0f) return;
            _shown += unscaledDelta;
            if (_leaving >= 0f)
            {
                // V3.08 (essai joué du 8 décembre 2026, soir) : « Nouvelle partie » ouvre la partie par morceaux derrière l'écran ; son fondu
                // de sortie attend qu'elle soit prête (canShow), l'écran reste plein : rien de l'ancienne partie ne se montre entre-temps.
                if (canShow) _leaving += unscaledDelta;
                if (TitleScreen.Finished(_leaving)) Cancel();
                return;
            }
            if (TitleScreen.GestureStarts(_shown)) ReadMenu();
            else
            {
                _menuRead = false;
                _guiDown = _guiUp = false;   // V3.01 : un clic de l'IMGUI d'avant le menu n'en est pas un
            }
            Relayer(unscaledDelta);
            UpdateLight();
        }

        // --- Menu -----------------------------------------------------------------------------------------------------------------

        private void ReadMenu()
        {
            // Souris : la rangée survolée est choisie quand la souris bouge ; un clic la valide. Doigt : un nouvel appui valide la rangée touchée.
            int pressedRow = -1;
            float pressX = 0f;
            bool pressed = false;
            Vector3 mouse = Input.mousePosition;
            if (Input.touchCount > 0)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch t = Input.GetTouch(i);
                    if (t.phase != TouchPhase.Began) continue;
                    pressed = true;
                    pressedRow = RowUnder(t.position.x, t.position.y);
                    pressX = t.position.x;
                    break;
                }
            }
            else
            {
                // V2.96 (relecture indépendante de la PR #312) : un appui commencé avant que le menu réponde (pendant l'entrée du titre)
                // n'est pas un clic : son relâchement, menu ouvert, ne valide rien. Revue Codex : y compris un relâchement à la première
                // image où le menu répond (le bouton n'y est déjà plus tenu).
                // V3.01 : appui et relâchement vus par Input ou, entre deux images, par l'IMGUI (OnGui).
                bool inputDown = Input.GetMouseButtonDown(0), inputUp = Input.GetMouseButtonUp(0);
                if (inputDown) _inputDownFrame = Time.frameCount;
                if (inputUp) _inputUpFrame = Time.frameCount;
                bool down = inputDown || _guiDown, up = inputUp || _guiUp;
                _guiDown = _guiUp = false;
                if (!_menuRead) _downSeen = Input.GetMouseButton(0) || up;
                if (mouse.x != _lastMouse.x || mouse.y != _lastMouse.y)
                {
                    int over = RowUnder(mouse.x, mouse.y);
                    if (over >= 0) _menu.Hover(over);
                }
                if (down)
                {
                    pressed = true;
                    pressedRow = RowUnder(mouse.x, mouse.y);
                    pressX = mouse.x;
                    _downSeen = true;
                }
                else if (up && !_downSeen)
                {
                    // V2.96 (essai joué du 2 décembre 2026, défaut 1 : « le premier clic ne fait que surligner le bouton ») : un clic qui rend
                    // la main au jeu (fenêtre inactive, vue Game de l'éditeur) perd son appui ; son relâchement sur une rangée vaut le clic.
                    pressed = true;
                    pressedRow = RowUnder(mouse.x, mouse.y);
                    pressX = mouse.x;
                }
                if (up) _downSeen = false;
            }
            _lastMouse = mouse;
            _menuRead = true;
            if (pressed && pressedRow >= 0)
            {
                _menu.Hover(pressedRow);
                // Réglage de luminosité : la moitié gauche de la rangée diminue, la droite augmente (au doigt, sans flèches de clavier ; revue Codex de la PR #210).
                bool adjustable = _menu.Page == TitlePage.Settings && (_menu.ItemAt(pressedRow) == TitleAction.Brightness || _menu.ItemAt(pressedRow) == TitleAction.Volume || _menu.ItemAt(pressedRow) == TitleAction.Resolution);
                bool left = adjustable && PressedLeftHalf(pressX);
                // Revue Codex de la PR #287 : le volume a trois zones (gauche : moins, centre : canal suivant, droite : plus) ; sinon, sans clavier,
                // rien ne permettait de remonter le volume.
                bool volume = adjustable && _menu.ItemAt(pressedRow) == TitleAction.Volume;
                if (volume) Do(PressedLeftThird(pressX) ? _menu.Adjust(-1) : PressedRightThird(pressX) ? _menu.Adjust(1) : _menu.Activate());
                else Do(left ? _menu.Adjust(-1) : _menu.Activate());
                return;
            }
            if (Input.GetKeyDown(KeyCode.UpArrow)) _menu.Move(-1);
            else if (Input.GetKeyDown(KeyCode.DownArrow)) _menu.Move(1);
            else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)) Do(_menu.Activate());
            else if (Input.GetKeyDown(KeyCode.LeftArrow)) Do(_menu.Adjust(-1));
            else if (Input.GetKeyDown(KeyCode.RightArrow)) Do(_menu.Adjust(1));
            else if (Input.GetKeyDown(KeyCode.Escape)) _menu.Back();
        }

        /// <summary>Rangée sous un point de l'écran (pixels, origine en bas à gauche) ; -1 si aucune.</summary>
        private int RowUnder(float pixelX, float pixelY)
        {
            float x = pixelX / Hud.Scale, y = (Screen.height - pixelY) / Hud.Scale;
            TitleRect first = TitleScreen.MenuRow(0, Hud.Width, Hud.VirtualHeight);
            if (x < first.X || x > first.X + first.Width) return -1;
            return _menu.RowAt(y, first.Y, first.Height);
        }

        /// <summary>L'appui (pixels) est-il sur la moitié gauche des rangées du menu ?</summary>
        private static bool PressedLeftHalf(float pixelX)
        {
            TitleRect first = TitleScreen.MenuRow(0, Hud.Width, Hud.VirtualHeight);
            return pixelX / Hud.Scale < first.X + first.Width * 0.5f;
        }

        private static bool PressedLeftThird(float pixelX)
        {
            TitleRect first = TitleScreen.MenuRow(0, Hud.Width, Hud.VirtualHeight);
            return pixelX / Hud.Scale < first.X + first.Width / 3f;
        }

        private static bool PressedRightThird(float pixelX)
        {
            TitleRect first = TitleScreen.MenuRow(0, Hud.Width, Hud.VirtualHeight);
            return pixelX / Hud.Scale > first.X + first.Width * 2f / 3f;
        }

        private void Do(TitleAction action)
        {
            switch (action)
            {
                case TitleAction.Continue:
                case TitleAction.NewGame:
                    _choice = action;
                    _leaving = 0f;
                    break;
                case TitleAction.Quit:
                    Application.Quit();
                    break;
                case TitleAction.Textures:
                    DeviceQuality.Cycle();
                    RefreshRows();
                    break;
                case TitleAction.Brightness:
                    BrightnessSetting.Step(_menu.Direction);
                    RefreshRows();
                    break;
                case TitleAction.Volume:
                    if (_menu.Adjusted) SoundMixer.Step(_menu.Direction);
                    else SoundMixer.NextBus();   // Entrée ou clic : le canal suivant (musique, ambiance, effets, interface)
                    RefreshRows();
                    break;
                case TitleAction.Fullscreen:
                    DisplaySetting.ToggleFullscreen();
                    RefreshRows();
                    break;
                case TitleAction.Resolution:
                    DisplaySetting.StepResolution(_menu.Adjusted ? _menu.Direction : 1);
                    RefreshRows();
                    break;
            }
        }

        private void RefreshRows()
        {
            _qualityRow = DeviceQuality.Label;   // « Qualité : … » (21 novembre 2026)
            _qualityHint = DeviceQuality.Hint;   // V2.99 (défauts 1 à 3) : ce que fait le réglage, et quand il compte
            _brightnessRow = "‹   " + BrightnessSetting.Label + "   ›";   // V2.67 : Label dit déjà « Luminosité : … » (le mot était en double)
            _volumeRow = "‹   " + SoundMixer.Label + "   ›";   // V2.73
            _fullscreenRow = DisplayRules.FullscreenLabel(Screen.fullScreen);
            _resolutionRow = "‹   " + DisplayRules.ResolutionLabel(DisplaySetting.Current) + "   ›";
            _shownWidth = Screen.width;
            _shownHeight = Screen.height;
            _shownFullscreen = Screen.fullScreen;
        }

        private string RowText(int index)
        {
            TitleAction a = _menu.ItemAt(index);
            if (a == TitleAction.Textures) return _qualityRow;
            if (a == TitleAction.Brightness) return _brightnessRow;
            if (a == TitleAction.Volume) return _volumeRow;
            if (a == TitleAction.Fullscreen) return _fullscreenRow;
            if (a == TitleAction.Resolution) return _resolutionRow;
            if (a == TitleAction.Back && _menu.Page == TitlePage.ConfirmNew) return "Non, garder ma partie";
            return TitleMenu.Label(a);
        }

        // --- Dessin ---------------------------------------------------------------------------------------------------------------

        /// <summary>Dessine l'écran (espace virtuel du HUD, hauteur 1080) au-dessus du jeu, sous le logo d'ouverture.</summary>
        public void Draw()
        {
            if (!_pending) return;
            float width = Hud.Width, height = Hud.VirtualHeight;
            Rect full = new Rect(0f, 0f, width, height);
            // Avant l'apparition : un fond sombre (le logo d'ouverture est dessus).
            if (_shown < 0f)
            {
                Hud.Fill(full, new Color(0.04f, 0.035f, 0.06f, 1f));
                // V3.01 : l'étape de la préparation, en bas de l'écran (le jeu n'est pas figé, il prépare).
                if (!string.IsNullOrEmpty(Preparing))
                    Hud.Centered(new Rect(width / 2f - 400f, height - 110f, 800f, 40f), Preparing, new Color(0.85f, 0.8f, 0.68f, 0.9f));
                return;
            }
            float alpha = TitleScreen.Opacity(_shown, _leaving);
            Hud.Fill(full, new Color(0.04f, 0.035f, 0.06f, alpha));
            Color previous = GUI.color;
            TitleScreen.Cover(width, height, out float scale, out float ox, out float oy);
            float drift = TitleScreen.Drift(_shown);
            float w = TitleScreen.ReferenceWidth * scale * drift, h = TitleScreen.ReferenceHeight * scale * drift;
            Rect back = new Rect(ox + (TitleScreen.ReferenceWidth * scale - w) * 0.5f, oy + (TitleScreen.ReferenceHeight * scale - h) * 0.5f, w, h);
            Texture2D first = UiKit.Texture(PathOf(_mix.Primary));
            // V3.02 (relecture indépendante) : une peinture pas encore lue (lue en arrière-plan pendant le catalogue) laisse la précédente.
            if (first != null) _lastBack = first;
            else first = _lastBack;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            if (first != null) GUI.DrawTexture(back, first);
            if (_mix.Mix > 0f)
            {
                Texture2D second = UiKit.Texture(PathOf(_mix.Secondary));
                if (second != null)
                {
                    GUI.color = new Color(1f, 1f, 1f, alpha * _mix.Mix);
                    GUI.DrawTexture(back, second);
                }
            }
            // Le héros, dans l'enveloppe prévue par la peinture.
            if (_texture != null)
            {
                TitleRect r = TitleScreen.Place(TitleScreen.HeroX, TitleScreen.HeroY, TitleScreen.HeroWidth, TitleScreen.HeroHeight, width, height);
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GUI.DrawTexture(new Rect(r.X, r.Y, r.Width, r.Height), _texture);
            }
            // Le logo avec la devise, en haut à droite (jamais plus étroit que 420 pixels d'écran).
            TitleRect l = TitleScreen.LogoRect(width, height, 420f / Hud.Scale);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            LogoView.DrawStatic(new Rect(l.X, l.Y, l.Width, l.Height), false);
            GUI.color = previous;
            DrawMenu(alpha);
        }

        private void DrawMenu(float alpha)
        {
            if (_menu == null) return;
            float width = Hud.Width, height = Hud.VirtualHeight;
            TitleRect top = TitleScreen.MenuRow(0, width, height);
            float rowH = top.Height;
            // Fond sombre derrière le titre de page et les rangées (lisible sur toutes les peintures).
            Hud.Panel(new Rect(top.X - 24f, top.Y - rowH * 0.95f, top.Width + 48f, rowH * (_menu.Count + 1.1f)), new Color(0.04f, 0.035f, 0.06f, 0.55f * alpha));
            if (_menu.Heading.Length > 0)
                Hud.Centered(new Rect(top.X, top.Y - rowH * 0.9f, top.Width, rowH * 0.8f), _menu.Heading, new Color(HudArt.Gold.r, HudArt.Gold.g, HudArt.Gold.b, alpha));
            for (int i = 0; i < _menu.Count; i++)
            {
                TitleRect row = TitleScreen.MenuRow(i, width, height);
                Rect rect = new Rect(row.X, row.Y + 4f, row.Width, row.Height - 8f);
                bool selected = i == _menu.Selected;
                if (selected) Hud.Fill(rect, new Color(HudArt.Gold.r, HudArt.Gold.g, HudArt.Gold.b, 0.2f * alpha));
                Color c = selected ? HudArt.Gold : HudArt.Parchment;
                Hud.CenteredFit(rect, RowText(i), new Color(c.r, c.g, c.b, alpha));   // V2.99 (défaut 2) : rétrécit au lieu de déborder
            }
            // V2.99 (défauts 2 et 3 de l'essai du 3 décembre 2026) : l'aide de la rangée choisie des réglages, sous le menu.
            string hint = _menu.Page == TitlePage.Settings ? HintOf(_menu.ItemAt(_menu.Selected)) : "";
            if (hint.Length > 0)
            {
                Rect below = new Rect(top.X - 24f, top.Y - rowH * 0.95f + rowH * (_menu.Count + 1.1f) + 8f, top.Width + 48f, 70f);
                Hud.Panel(below, new Color(0.04f, 0.035f, 0.06f, 0.7f * alpha));
                Hud.SmallCentered(new Rect(below.x + 10f, below.y + 4f, below.width - 20f, below.height - 8f), hint,
                    new Color(HudArt.Parchment.r, HudArt.Parchment.g, HudArt.Parchment.b, alpha));
            }
        }

        private string HintOf(TitleAction action) => action == TitleAction.Textures ? _qualityHint : TitleMenu.Hint(action);

        private string PathOf(TitleDecor decor)
        {
            string path = _paths[decor.Number];
            if (path == null) path = _paths[decor.Number] = TitleScreen.ResourcePath(decor, DeviceQuality.Tier);
            return path;
        }

        /// <summary>Libère les peintures, les images du logo et leurs entrées du cache (mémoire rendue en fin d'écran).</summary>
        private void Release()
        {
            _lastBack = null;
            for (int i = 0; i < _paths.Length; i++)
            {
                UiKit.Forget(_paths[i]);
                _paths[i] = null;
            }
            LogoView.ReleaseStatic();
        }

        // --- Héros ----------------------------------------------------------------------------------------------------------------

        private void SetUpHero(Transform hero)
        {
            if (hero == null) return;
            _hero = hero;
            Relayer(0.5f);
            bool light = DeviceQuality.Tier != DeviceTier.Full;
            // Rapport de l'enveloppe (640 × 720) ; un peu moins de pixels sur téléphone et PC modeste.
            _texture = light ? new RenderTexture(320, 360, 16) : new RenderTexture(640, 720, 24);
            _rig = new GameObject("Écran titre : caméra du héros");
            _camera = _rig.AddComponent<Camera>();
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _camera.cullingMask = 1 << HeroLayer;
            _camera.targetTexture = _texture;
            _camera.fieldOfView = 30f;
            _camera.nearClipPlane = 0.3f;
            _camera.farClipPlane = 20f;
            // Trois quarts, de face, à 3,7 m : le héros (1,8 m) remplit l'enveloppe, les pieds en bas.
            // ArenaView.Player est le centre de la capsule, FeetOffset (1 m) au-dessus des pieds (revue Codex de la PR #210) : on cadre depuis les pieds.
            Vector3 feet = hero.position - Vector3.up * ArenaView.FeetOffset;
            Vector3 front = (hero.forward * 0.9f + hero.right * 0.45f).normalized;
            _rig.transform.position = feet + front * 3.7f + Vector3.up * 1.0f;
            _rig.transform.LookAt(feet + Vector3.up * 0.95f);
            // La lumière du décor : elle n'éclaire que la couche du héros (le reste du jeu, caché dessous, ne la reçoit pas).
            _light = _rig.AddComponent<Light>();
            _light.type = LightType.Directional;
            _light.shadows = LightShadows.None;
            _light.cullingMask = 1 << HeroLayer;
            UpdateLight();
        }

        /// <summary>
        /// Met sur la couche du héros toutes les parties du modèle, y compris l'équipement ajouté après la mise en place (relu deux fois par
        /// seconde ; une pièce déjà sur la couche n'est pas touchée). <paramref name="delta"/> : temps écoulé depuis la dernière relecture.
        /// </summary>
        private void Relayer(float delta)
        {
            if (_hero == null) return;
            _rescan += delta;
            if (_rescan < 0.5f) return;
            _rescan = 0f;
            Transform[] all = _hero.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                GameObject part = all[i].gameObject;
                if (part.layer == HeroLayer) continue;
                _parts.Add(all[i]);
                _layers.Add(part.layer);
                part.layer = HeroLayer;
            }
        }

        private void UpdateLight()
        {
            if (_light == null) return;
            TitleScreen.LightFor(_mix, out float r, out float g, out float b, out float intensity);
            _light.color = new Color(r, g, b, 1f);
            _light.intensity = intensity;
        }

        /// <summary>Rend ses couches au héros, détruit la caméra, la lumière et la texture. Appelé à la fin de l'écran et à la désactivation du jeu.</summary>
        public void Hide()
        {
            for (int i = 0; i < _parts.Count; i++)
                if (_parts[i] != null) _parts[i].gameObject.layer = _layers[i];
            _parts.Clear();
            _layers.Clear();
            _hero = null;
            if (_rig != null) Object.Destroy(_rig);
            _rig = null;
            _camera = null;
            _light = null;
            if (_texture != null)
            {
                _texture.Release();
                Object.Destroy(_texture);
            }
            _texture = null;
        }
    }
}
