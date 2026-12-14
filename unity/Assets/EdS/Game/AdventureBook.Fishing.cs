using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace EdS.Game
{
    /// <summary>
    /// V3.23 : le carnet de pêche, sur la page du journal (J) : un bouton « Pêche » ouvre, par-dessus les quêtes, les lancers et les prises,
    /// chaque espèce (prises, plus belle taille ; « jamais prise »), les postes (ceux de la glace marqués) et le concours du lac (prochain,
    /// en cours, classement). Les données viennent du cœur (<see cref="AdventureSession.FishingNotes"/>, testées sans Unity).
    /// </summary>
    public sealed partial class AdventureBook
    {
        private const int FishingRows = 9, FishingSpotRows = 5, FishingContestRows = 7;

        private RectTransform _fishingPanel;
        private UiButton _fishingToggle;
        private bool _fishingShown;
        private UiText _fishingTitle, _fishingCasts, _fishingSpotsTitle, _fishingContestTitle;
        private readonly List<UiText> _fishingRows = new List<UiText>(), _fishingSpots = new List<UiText>(), _fishingContest = new List<UiText>();
        private float _fishingSince = 1f;

        /// <summary>Le bouton du carnet et son panneau, cachés tant qu'on ne l'ouvre pas (appelé par <see cref="BuildJournal"/>).</summary>
        private void BuildFishingJournal(RectTransform page)
        {
            _fishingToggle = UiKit.Button(page, "Pêche", "bouton_sobre", "", UiFace.Bold, 15f, UiKit.Ink, () =>
            {
                _fishingShown = !_fishingShown;
                // V3.23.4 : la cause du bouton muet n'est pas prouvée ; une ligne par clic reçu confirme en jeu qu'il arrive jusqu'ici.
                Debug.Log("Pêche : clic reçu par le bouton du carnet (carnet " + (_fishingShown ? "ouvert" : "fermé") + ")");
            });
            // V3.23.4 (essai joué du 14 décembre 2026 : le bouton ne réagissait pas à la souris) : il recouvrait la zone de clic « J · fermer »
            // (1270 à 1450 contre 1134 à 1446, mêmes hauteurs) et n'avait que 36 de haut. Il est maintenant à gauche de cette zone, sans la
            // toucher, et de 40 de haut au moins pour le doigt (BookLayout.FishingButton, testé).
            BookLayout.Box box = BookLayout.FishingButton;
            UiKit.Place(_fishingToggle.Rect, new Vector2((float)box.X, (float)box.Y), new Vector2((float)box.Width, (float)box.Height), Vector2.zero);

            _fishingPanel = UiKit.Node(page, "Carnet de pêche");
            UiKit.Place(_fishingPanel, new Vector2(40f, 150f), new Vector2(PanelWidth - 80f, 660f), Vector2.zero);
            UiKit.Fill(UiKit.Image(_fishingPanel, "Dalle", UiKit.WindowSprite(), new Color(1f, 1f, 1f, 0.96f), Image.Type.Sliced).rectTransform);
            _fishingTitle = Text(_fishingPanel, UiFace.Title, 26f, Color.white, TextAnchor.MiddleLeft, 30f, 34f, 600f, 34f, 0f, 0.5f, 2f);
            _fishingTitle.Gold();
            _fishingCasts = Text(_fishingPanel, UiFace.Bold, 18f, UiKit.Dawn, TextAnchor.MiddleLeft, 30f, 72f, 600f, 24f, 0f, 0.5f);
            for (int i = 0; i < FishingRows; i++)
                _fishingRows.Add(Text(_fishingPanel, UiFace.Body, 17f, UiKit.Ink, TextAnchor.MiddleLeft, 30f, 112f + i * 30f, 680f, 26f, 0f, 0.5f));
            _fishingSpotsTitle = Text(_fishingPanel, UiFace.Bold, 15f, UiKit.Muted, TextAnchor.MiddleLeft, 30f, 400f, 600f, 20f, 0f, 0.5f, 14f, true);
            for (int i = 0; i < FishingSpotRows; i++)
                _fishingSpots.Add(Text(_fishingPanel, UiFace.Body, 16f, UiKit.Ink, TextAnchor.MiddleLeft, 30f, 426f + i * 26f, 680f, 24f, 0f, 0.5f));
            _fishingContestTitle = Text(_fishingPanel, UiFace.Bold, 15f, UiKit.Muted, TextAnchor.MiddleLeft, 760f, 34f, 560f, 20f, 0f, 0.5f, 14f, true);
            for (int i = 0; i < FishingContestRows; i++)
            {
                UiText line = Text(_fishingPanel, UiFace.Body, 16f, UiKit.Ink, TextAnchor.UpperLeft, 760f, 62f + i * 44f, 600f, 42f, 0f, 0f);
                line.Wrap();
                _fishingContest.Add(line);
            }
            UiKit.Show(_fishingPanel, false);
        }

        /// <summary>Une image du carnet (appelé par <see cref="RefreshJournal"/>) : caché sans pêche ; ouvert, relu deux fois par seconde au plus.</summary>
        private void RefreshFishingJournal(AdventureSession a)
        {
            bool available = a.World.FishingBook != null;
            UiKit.Show(_fishingToggle.Rect, available);
            if (!available) _fishingShown = false;
            _fishingToggle.Text.Value = a.Text(_fishingShown ? "text.ui.fishing.journal.close" : "text.ui.fishing.journal.open");
            UiKit.Show(_fishingPanel, _fishingShown);
            if (!_fishingShown)
            {
                _fishingSince = 1f;
                return;
            }
            _fishingPanel.SetAsLastSibling();
            _fishingSince += Time.unscaledDeltaTime;
            if (_fishingSince < 0.5f) return;
            _fishingSince = 0f;
            FishingJournal j = a.FishingNotes();
            if (j == null) return;
            _fishingTitle.Value = a.Text("text.ui.fishing.journal.title");
            _fishingCasts.Value = j.Casts == 0 ? a.Text("text.ui.fishing.journal.empty")
                : string.Format(a.Text("text.ui.fishing.journal.casts"), j.Casts, j.Catches);
            for (int i = 0; i < _fishingRows.Count; i++)
            {
                FishingNote n = i < j.Notes.Count ? j.Notes[i] : null;
                _fishingRows[i].Value = n == null ? ""
                    : n.Count > 0 ? string.Format(a.Text("text.ui.fishing.journal.line"), n.Name, n.Count, n.BestCm)
                    : string.Format(a.Text("text.ui.fishing.journal.unknown"), n.Name);
                _fishingRows[i].Color = n != null && n.Count > 0 ? UiKit.Ink : UiKit.Muted;
            }
            _fishingSpotsTitle.Value = a.Text("text.ui.fishing.journal.spots");
            for (int i = 0; i < _fishingSpots.Count; i++) _fishingSpots[i].Value = i < j.Spots.Count ? j.Spots[i] : "";
            _fishingContestTitle.Value = j.Contest.Count > 0 ? a.Text("text.ui.fishing.journal.contest") : "";
            for (int i = 0; i < _fishingContest.Count; i++) _fishingContest[i].Value = i < j.Contest.Count ? j.Contest[i] : "";
        }
    }
}
