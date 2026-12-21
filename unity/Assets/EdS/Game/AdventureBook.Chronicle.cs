using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.24.9 (décision de Damien du 19 décembre 2026 : un onglet « Chronique » dans le livre de l'aventure) : la chronique du Bourg
    /// (V3.24.2) lisible partout, sans aller au panneau de la place. Elle reprend ce qui existe : les lignes de
    /// <see cref="AdventureSession.ChronicleTabLines"/> (les mêmes que la fenêtre du panneau : jour du monde, texte, ligne qui résume les
    /// plus anciennes), le titre du panneau, la page vide de la fenêtre. Touche Z (<see cref="KeyBindings.ChronicleKey"/>) ou l'onglet au
    /// doigt. Affichage seulement : rien ne change dans le monde ni dans la sauvegarde ; le panneau de la place et sa fenêtre (F) restent.
    /// </summary>
    public sealed partial class AdventureBook
    {
        /// <summary>Lignes par page, corps et largeur d'une ligne (deux lignes de texte au plus, sans rétrécir : testé), pas et début des lignes.</summary>
        internal const int ChronicleRows = 9;

        internal const float ChronicleFont = 18f, ChronicleWidth = 1360f, ChronicleStep = 66f, ChronicleTop = 222f;

        private UiText _chronicleCount, _chronicleEmpty;
        private readonly List<UiText> _chronicleLines = new List<UiText>();
        private Pager _chroniclePager;

        private void BuildChronicle(RectTransform page)
        {
            _chronicleCount = Text(page, UiFace.Title, 30f, Color.white, TextAnchor.MiddleLeft, 62f, 170f, 700f, 36f, 0f, 0.5f, 3f);
            _chronicleCount.Gold();
            _chronicleEmpty = Text(page, UiFace.Body, 20f, UiKit.Muted, TextAnchor.UpperLeft, 62f, 232f, ChronicleWidth, 80f, 0f, 0f);
            _chronicleEmpty.Wrap();
            for (int i = 0; i < ChronicleRows; i++)
            {
                UiText line = Text(page, UiFace.Body, ChronicleFont, UiKit.Ink, TextAnchor.UpperLeft, 62f, ChronicleTop + i * ChronicleStep, ChronicleWidth, ChronicleStep - 8f, 0f, 0f);
                line.Wrap();
                _chronicleLines.Add(line);
            }
            _chroniclePager = new Pager(page, ChronicleRows, 750f, 842f, 30f);
        }

        /// <summary>Une image de l'onglet Chronique.</summary>
        private void RefreshChronicle(AdventureSession a)
        {
            _title.Value = a.Text("text.v3242.chronique.panneau");
            _subtitle.Value = a.Text("text.ui.v3249.chronique.subtitle");
            IReadOnlyList<ChronicleLine> lines = a.ChronicleTabLines();   // gardées dans la session tant que la chronique ne change pas
            _chronicleCount.Value = string.Format(System.Globalization.CultureInfo.InvariantCulture, a.Text("text.ui.v3249.chronique.compte"), a.ChronicleEntryCount);
            _chronicleEmpty.Value = lines.Count == 0 ? a.Text("text.v3242.chronique.vide") : "";
            _chroniclePager.Refresh(lines.Count);
            for (int i = 0; i < _chronicleLines.Count; i++)
            {
                int at = _chroniclePager.First + i;
                bool used = at < lines.Count;
                UiKit.Show(_chronicleLines[i].Rect, used);
                if (!used) continue;
                _chronicleLines[i].Value = Hud.Plain(lines[at].Text);
                _chronicleLines[i].Color = lines[at].Summary ? UiKit.Muted : UiKit.Ink;
            }
        }
    }
}
