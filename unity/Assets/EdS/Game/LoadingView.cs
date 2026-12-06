using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// Sous-lot V2.53 (sujet 13, « L'âme du jeu ») : l'écran de chargement peint. Le choix de l'image et de la phrase est fait par le cœur
    /// (<see cref="LoadingScreens"/>, testé) ; ici, seulement l'affichage : image plein écran recadrée sans déformation (tout ratio), phrase d'Orsédia
    /// en bas, fine barre de temps, fondu d'entrée et de sortie. Un geste après une seconde l'abrège. Sans l'image, un fond sombre et la phrase.
    /// </summary>
    public sealed class LoadingView
    {
        private LoadingScreen _screen;
        private string _text = "";
        private float _elapsed = -1f;
        private Texture2D _image;   // chargée au début de l'écran, libérée à sa fin : aucune peinture gardée en mémoire (pas de cache UiKit)

        /// <summary>L'écran est montré (il couvre le jeu).</summary>
        public bool Active => Holding || (_elapsed >= 0f && _elapsed < LoadingScreens.HoldSeconds) || _quickOut >= 0f;

        /// <summary>
        /// V3.05 (2e partie) : écran noir court d'une porte (pas de peinture ni de phrase) : tenu noir pendant la construction, puis fondu de
        /// sortie de <see cref="QuickFadeSeconds"/> ; une construction longue passe à l'écran peint (<see cref="StartHold"/>).
        /// </summary>
        public bool Quick { get; private set; }

        /// <summary>V3.05 (2e partie) : fondu de sortie de l'écran noir court (s).</summary>
        public const float QuickFadeSeconds = 0.3f;

        private float _quickOut = -1f;

        /// <summary>V3.05 (2e partie) : écran noir tenu pendant la construction d'une petite zone (porte).</summary>
        public void StartQuickHold()
        {
            Release();
            _screen = null;
            _elapsed = -1f;
            _quickOut = -1f;
            Quick = true;
            Holding = true;
        }

        /// <summary>
        /// V2.69 (essai joué du 30 novembre 2026, point 3) : l'écran est tenu, opaque dès la première image, pendant que le jeu construit la
        /// nouvelle zone (jusqu'à 85 s) : sans cela, l'écran de chargement ne paraissait qu'après la construction, et le joueur voyait un
        /// écran figé. Le temps n'avance pas, aucun geste ne l'abrège.
        /// </summary>
        public bool Holding { get; private set; }

        // Revue Codex de la PR #297 : la construction se termine pendant une image dont le delta a été fixé avant elle ; sa durée n'apparaît
        // qu'à l'image suivante. On ignore donc le delta de l'image en cours et de la suivante.
        private int _skipUntilFrame = -1;

        /// <summary>V2.69 : montre l'écran, tenu opaque, jusqu'à <see cref="EndHold"/>.</summary>
        public void StartHold(LoadingScreen screen, string text)
        {
            Start(screen, text);
            Holding = true;
        }

        /// <summary>V2.69 : la zone est construite : l'écran passe aussitôt à son fondu de sortie.</summary>
        public void EndHold()
        {
            if (!Holding) return;
            Holding = false;
            if (Quick)   // V3.05 (2e partie) : l'écran noir court s'efface vite
            {
                Quick = false;
                _quickOut = 0f;
                _skipUntilFrame = Time.frameCount + 1;
                return;
            }
            _elapsed = LoadingScreens.HoldSeconds - LoadingScreens.FadeSeconds;
            _skipUntilFrame = Time.frameCount + 1;   // revues Codex des PR #283 et #297 : le temps de la construction ne compte pas dans le fondu
        }

        /// <summary>Montre l'écran <paramref name="screen"/> avec la phrase <paramref name="text"/>, depuis le début.</summary>
        public void Start(LoadingScreen screen, string text)
        {
            _screen = screen;
            _text = text ?? "";
            _elapsed = 0f;
            Quick = false;   // V3.05 (2e partie) : l'écran peint remplace l'écran noir court
            _quickOut = -1f;
            _skipUntilFrame = -1;
            Release();
            _image = Resources.Load<Texture2D>(LoadingScreens.ResourcePath(screen, DeviceQuality.Tier));
        }

        private void Release()
        {
            if (_image != null) Resources.UnloadAsset(_image);
            _image = null;
        }

        /// <summary>Avance le temps (hors du temps de jeu) ; un geste après une seconde passe au fondu de sortie.</summary>
        public void Tick(float unscaledDelta)
        {
            if (!Active || Holding) return;
            if (Time.frameCount <= _skipUntilFrame) unscaledDelta = 0f;
            if (_quickOut >= 0f)
            {
                _quickOut += unscaledDelta;
                if (_quickOut >= QuickFadeSeconds) _quickOut = -1f;
                return;
            }   // l'image qui a construit la zone a duré des secondes : le fondu repart de zéro
            _elapsed += unscaledDelta;
            if (_elapsed >= LoadingScreens.HoldSeconds)
            {
                Release();
                return;
            }
            bool gesture = Input.anyKeyDown || Input.GetMouseButtonDown(0);
            for (int i = 0; i < Input.touchCount && !gesture; i++)
                gesture = Input.GetTouch(i).phase == TouchPhase.Began;   // un doigt déjà posé (joystick) ne l'abrège pas
            float exit = LoadingScreens.HoldSeconds - LoadingScreens.FadeSeconds;
            if (gesture && _elapsed > 1f && _elapsed < exit) _elapsed = exit;
        }

        /// <summary>Dessine l'écran (dans l'espace virtuel du HUD, hauteur 1080).</summary>
        public void Draw()
        {
            if (!Active) return;
            if (Quick || _quickOut >= 0f)   // V3.05 (2e partie) : noir, sans peinture ni phrase
            {
                float black = Quick ? 1f : 1f - Mathf.Clamp01(_quickOut / QuickFadeSeconds);
                Hud.Fill(new Rect(0f, 0f, Hud.Width, Hud.VirtualHeight), new Color(0f, 0f, 0f, black));
                return;
            }
            if (_screen == null) return;
            float alpha = Holding ? 1f : LoadingScreens.Opacity(_elapsed);
            Rect full = new Rect(0f, 0f, Hud.Width, Hud.VirtualHeight);
            Texture2D image = _image;
            Color previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            if (image != null) GUI.DrawTexture(full, image, ScaleMode.ScaleAndCrop);
            else Hud.Fill(full, new Color(0.05f, 0.04f, 0.07f, alpha));
            GUI.color = previous;
            // Quart inférieur calme : la phrase sur une bande sombre légère, puis la barre.
            Hud.Fill(new Rect(0f, 880f, Hud.Width, 120f), new Color(0f, 0f, 0f, 0.35f * alpha));
            Hud.Centered(new Rect(Hud.Width * 0.1f, 890f, Hud.Width * 0.8f, 100f), Hud.Plain(_text), new Color(0.96f, 0.92f, 0.82f, alpha));
            float width = Mathf.Min(360f, Hud.Width * 0.4f);
            float x = (Hud.Width - width) * 0.5f;
            Hud.Fill(new Rect(x, 1030f, width, 3f), new Color(1f, 1f, 1f, 0.15f * alpha));
            Hud.Fill(new Rect(x, 1030f, width * (Holding ? 0.5f : Mathf.Clamp01(_elapsed / LoadingScreens.HoldSeconds)), 3f), UiKit.Alpha(UiKit.Teal, 0.9f * alpha));
        }
    }
}
