using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.24.8 (les Échos qui racontent) : la scène d'un Écho-souvenir, à l'écran (<see cref="AdventureSession.EchoScene"/>). Un panneau
    /// sombre bleuté au milieu bas de l'écran : le nom de la scène, le témoin dont on voit le souvenir, puis une page à la fois, en fondu
    /// (<see cref="MemoryEchoLooks.PageAlpha"/>). F, Espace ou le bouton « Suite » passent à la page suivante (pendant le fondu : la page
    /// s'affiche tout de suite) ; à la dernière, ils referment ; Échap ou « Fermer » referment à tout moment. Le monde du solo attend pendant la
    /// scène (comme sous la chronique du Bourg). Les textes viennent du cœur ; ici, l'affichage seulement.
    /// </summary>
    public sealed class EchoSceneView
    {
        private string _sceneId;
        private EchoScene _scene;
        private int _page;
        private float _pageBorn;

        private static readonly Color Ink = new Color(0.86f, 0.9f, 1f), Witness = new Color(0.72f, 0.66f, 0.95f);

        /// <summary>La scène ouverte (nouvelle : depuis sa première page).</summary>
        private EchoScene Current(AdventureSession a)
        {
            EchoScene scene = a != null ? a.EchoScene : null;
            if (scene == null)
            {
                _scene = null;
                _sceneId = null;
                return null;
            }
            if (!ReferenceEquals(scene, _scene) || scene.Id != _sceneId)
            {
                _scene = scene;
                _sceneId = scene.Id;
                _page = 0;
                _pageBorn = Time.unscaledTime;
            }
            return scene;
        }

        /// <summary>F, Espace ou « Suite » : la page en fondu s'affiche en entier, sinon la suivante ; à la dernière, la scène se referme.</summary>
        public void Next(AdventureSession a)
        {
            EchoScene scene = Current(a);
            if (scene == null) return;
            if (Time.unscaledTime - _pageBorn < MemoryEchoLooks.PageFade)
            {
                _pageBorn = Time.unscaledTime - (float)MemoryEchoLooks.PageFade;
                return;
            }
            if (_page >= scene.Pages.Count - 1)
            {
                a.CloseEchoScene();
                UiSounds.Play(UiCue.Close);
                return;
            }
            _page++;
            _pageBorn = Time.unscaledTime;
            UiSounds.Play(UiCue.Confirm);
        }

        /// <summary>Échap ou « Fermer » : la scène se referme (l'Écho reste compté, il se relit au livre des Échos).</summary>
        public void Close(AdventureSession a)
        {
            if (a == null || a.EchoScene == null) return;
            a.CloseEchoScene();
            UiSounds.Play(UiCue.Close);
        }

        /// <summary>Le panneau de la scène (appelé par OnGUI) ; vrai si un bouton l'a refermée à cette image.</summary>
        public bool DrawPanel(AdventureSession a, bool touch)
        {
            EchoScene scene = Current(a);
            if (scene == null || scene.Pages.Count == 0) return false;
            float w = Mathf.Min(1080f, Hud.Width - 80f), h = 300f, x = (Hud.Width - w) / 2f, y = Hud.VirtualHeight - h - 120f;
            Hud.Panel(new Rect(x, y, w, h), new Color(0.04f, 0.05f, 0.1f, 0.9f));
            Hud.Panel(new Rect(x + 10f, y + 10f, w - 20f, h - 20f), new Color(0.55f, 0.6f, 0.95f, 0.08f));
            Hud.Title(new Rect(x + 30f, y + 16f, w - 60f, 44f), Hud.Plain(scene.Name));
            Hud.Centered(new Rect(x + 30f, y + 58f, w - 60f, 26f), string.Format(a.Text("text.ui.v3248.echo.witness"), Hud.Plain(scene.Witness)), Witness);
            int page = Mathf.Clamp(_page, 0, scene.Pages.Count - 1);
            float alpha = (float)MemoryEchoLooks.PageAlpha(Time.unscaledTime - _pageBorn);
            Color before = GUI.color;
            GUI.color = new Color(Ink.r, Ink.g, Ink.b, alpha);
            Hud.Text(new Rect(x + 40f, y + 96f, w - 80f, h - 160f), Hud.Plain(scene.Pages[page]));
            GUI.color = before;
            Hud.Small(new Rect(x + 40f, y + h - 48f, 120f, 30f), (page + 1) + " / " + scene.Pages.Count);
            bool last = page >= scene.Pages.Count - 1;
            if (!touch) Hud.Centered(new Rect(x, y + h + 4f, w, 26f), a.Text(last ? "text.ui.v3248.echo.last" : "text.ui.v3248.echo.next"), new Color(0.85f, 0.9f, 1f, 0.7f));
            bool closed = false;
            if (Hud.Button(new Rect(x + w - 360f, y + h - 60f, 160f, 44f), a.Text("text.ui.v3248.echo.close"), true))
            {
                Close(a);
                closed = true;
            }
            else if (Hud.Button(new Rect(x + w - 190f, y + h - 60f, 160f, 44f), a.Text(last ? "text.ui.v3248.echo.close" : "text.ui.v3248.echo.continue"), true))
            {
                Next(a);
                closed = a.EchoScene == null;
            }
            return closed;
        }
    }
}
