using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace EdS.Game
{
    /// <summary>
    /// V3.19 : le carnet de l'explorateur, sur la page de la carte (L) : un bouton « Carnet » ouvre, par-dessus la carte peinte, le rang
    /// d'explorateur et les découvertes faites par genre, les pistes en cours, les cartes au trésor du sac (leur énigme et, pour une carte à
    /// dessin de la zone où l'on est, le morceau de la carte peinte autour du lieu, sans nom, avec une croix) et le savoir des pierres lues.
    /// Les données viennent du cœur (<see cref="AdventureSession.ExplorerNotes"/>, testées sans Unity) ; ici, l'affichage seulement.
    /// V3.24.8 : « Échos retrouvés : 7 / 13 » parmi les genres, et un onglet « Livre des Échos » à côté du savoir des pierres : les scènes des
    /// Échos-souvenirs regardés, une page à la fois, dans l'ordre du récit.
    /// </summary>
    public sealed partial class AdventureBook
    {
        private const float ExplorerDrawing = 300f;
        private const int ExplorerKinds = 7, ExplorerHunts = 4;   // V3.24.1 : six genres (les cloches des Couronnes) ; V3.24.8 : sept (les Échos)

        private RectTransform _explorer;
        private UiButton _explorerToggle;
        private bool _explorerShown;
        private UiText _explorerTitle, _explorerRank, _explorerNext, _explorerHuntsTitle, _explorerMapsTitle, _explorerMapName, _explorerRiddle,
            _explorerLoreTitle, _explorerLoreName, _explorerLore;
        private readonly List<UiText> _explorerKinds = new List<UiText>(), _explorerHunts = new List<UiText>();
        private RawImage _explorerDrawing;
        private RectTransform _explorerFrame;
        private Image _explorerCross;
        private Pager _explorerMapPager, _explorerLorePager;
        private UiButton _explorerMount;   // V3.24.1 : appeler le cheval ou le Cerf d'Aube
        private UiButton _explorerEchoTab;   // V3.24.8 : passer du savoir des pierres au livre des Échos, et retour
        private bool _explorerEchoes;
        private AdventureSession _explorerSession;

        /// <summary>Le bouton du carnet et son panneau, cachés tant qu'on ne l'ouvre pas (appelé par <see cref="BuildMap"/>).</summary>
        private void BuildExplorer(RectTransform page)
        {
            _explorerToggle = UiKit.Button(page, "Carnet", "bouton_sobre", "", UiFace.Bold, 15f, UiKit.Ink, () => _explorerShown = !_explorerShown);
            UiKit.Place(_explorerToggle.Rect, new Vector2(PanelWidth - 50f, 112f), new Vector2(220f, 36f), new Vector2(1f, 0.5f));

            _explorer = UiKit.Node(page, "Carnet de l'explorateur");
            UiKit.Place(_explorer, new Vector2(MapX + 260f, MapY + 10f), new Vector2(MapW - 270f, MapH - 20f), Vector2.zero);
            UiKit.Fill(UiKit.Image(_explorer, "Dalle", UiKit.WindowSprite(), new Color(1f, 1f, 1f, 0.96f), Image.Type.Sliced).rectTransform);
            _explorerTitle = Text(_explorer, UiFace.Title, 26f, Color.white, TextAnchor.MiddleLeft, 30f, 34f, 520f, 34f, 0f, 0.5f, 2f);
            _explorerTitle.Gold();
            _explorerRank = Text(_explorer, UiFace.Bold, 18f, UiKit.Dawn, TextAnchor.MiddleLeft, 30f, 72f, 520f, 24f, 0f, 0.5f);
            _explorerNext = Text(_explorer, UiFace.Body, 15f, UiKit.Muted, TextAnchor.MiddleLeft, 30f, 98f, 520f, 22f, 0f, 0.5f);
            for (int i = 0; i < ExplorerKinds; i++)
                _explorerKinds.Add(Text(_explorer, UiFace.Body, 17f, UiKit.Ink, TextAnchor.MiddleLeft, 30f, 136f + i * 24f, 420f, 22f, 0f, 0.5f));   // V3.24.8 : sept lignes
            _explorerHuntsTitle = Text(_explorer, UiFace.Bold, 15f, UiKit.Muted, TextAnchor.MiddleLeft, 30f, 304f, 420f, 20f, 0f, 0.5f, 14f, true);   // V3.24.8 : sous la septième ligne (136 + 6 × 24 + 22 = 302)
            for (int i = 0; i < ExplorerHunts; i++)
            {
                UiText line = Text(_explorer, UiFace.Body, 16f, UiKit.Ink, TextAnchor.UpperLeft, 30f, 326f + i * 50f, 420f, 46f, 0f, 0f);
                line.Wrap();
                _explorerHunts.Add(line);
            }

            // Les cartes au trésor du sac : une à la fois (pages), son énigme et son dessin.
            _explorerMapsTitle = Text(_explorer, UiFace.Bold, 15f, UiKit.Muted, TextAnchor.MiddleLeft, 480f, 34f, 300f, 20f, 0f, 0.5f, 14f, true);
            _explorerMapName = Text(_explorer, UiFace.Title, 20f, UiKit.Dawn, TextAnchor.MiddleLeft, 480f, 62f, 330f, 26f, 0f, 0.5f);
            _explorerRiddle = Text(_explorer, UiFace.Body, 16f, UiKit.Ink, TextAnchor.UpperLeft, 480f, 82f, 320f, 210f, 0f, 0f);
            _explorerRiddle.Wrap();
            RectTransform frame = _explorerFrame = UiKit.Mask(_explorer, "Dessin", UiKit.WindowSprite());
            UiKit.Place(frame, new Vector2(820f, 50f), new Vector2(ExplorerDrawing, ExplorerDrawing), Vector2.zero);
            _explorerDrawing = UiKit.Raw(frame, "Morceau de la carte peinte", null, Color.white);
            UiKit.Fill(_explorerDrawing.rectTransform);
            _explorerCross = UiKit.Image(frame, "Croix", null, new Color(0.62f, 0.08f, 0.06f, 0.9f));
            UiKit.Place(_explorerCross.rectTransform, new Vector2(ExplorerDrawing / 2f, ExplorerDrawing / 2f), new Vector2(18f, 18f), new Vector2(0.5f, 0.5f));
            _explorerCross.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            _explorerMapPager = new Pager(_explorer, 1, 640f, 310f, 32f);

            // Le savoir des pierres : une pierre lue à la fois (pages).
            _explorerLoreTitle = Text(_explorer, UiFace.Bold, 15f, UiKit.Muted, TextAnchor.MiddleLeft, 480f, 370f, 300f, 20f, 0f, 0.5f, 14f, true);
            _explorerLoreName = Text(_explorer, UiFace.Title, 19f, UiKit.Dawn, TextAnchor.MiddleLeft, 480f, 398f, 600f, 24f, 0f, 0.5f);
            _explorerLore = Text(_explorer, UiFace.Body, 16f, UiKit.Ink, TextAnchor.UpperLeft, 480f, 418f, 640f, 140f, 0f, 0f);
            _explorerLore.Wrap();
            _explorerLorePager = new Pager(_explorer, 1, 800f, 580f, 32f);
            // V3.24.8 : l'onglet du livre des Échos (le savoir des pierres reste la page par défaut).
            _explorerEchoTab = UiKit.Button(_explorer, "Livre des Échos", "bouton_sobre", "", UiFace.Bold, 14f, UiKit.Ink, () =>
            {
                _explorerEchoes = !_explorerEchoes;
                _explorerLorePager.Reset();
                _explorerPainted = null;
            });
            UiKit.Place(_explorerEchoTab.Rect, new Vector2(860f, 362f), new Vector2(220f, 30f), Vector2.zero);
            // V3.24.1 : avec le Cerf d'Aube (et le cheval), le choix de la monture qui répond au sifflet.
            _explorerMount = UiKit.Button(_explorer, "Monture", "bouton_sobre", "", UiFace.Bold, 15f, UiKit.Ink, () =>
            {
                if (_explorerSession != null && _explorerSession.SwitchMount()) _explorerPainted = null;
            });
            UiKit.Place(_explorerMount.Rect, new Vector2(30f, 562f), new Vector2(280f, 34f), Vector2.zero);
            UiKit.Show(_explorerMount.Rect, false);
            UiKit.Show(_explorer, false);
        }

        // Le carnet peint en dernier et ses pages : rien n'est recalculé ni repeint tant qu'ils ne changent pas.
        private ExplorerJournal _explorerPainted;
        private int _explorerMapPage = -1, _explorerLorePage = -1;

        /// <summary>
        /// Une image du carnet (appelé par <see cref="RefreshMap"/>) : caché sans catalogue de l'exploration. Fermé, rien n'est calculé ; ouvert,
        /// le carnet vient du cœur au plus une fois par tick (<see cref="AdventureSession.ExplorerNotesThisTick"/>) et n'est repeint que s'il change.
        /// </summary>
        private void RefreshExplorer(AdventureSession a)
        {
            bool available = a.Exploration != null;
            UiKit.Show(_explorerToggle.Rect, available);
            if (!available) _explorerShown = false;
            _explorerToggle.Text.Value = a.Text(_explorerShown ? "text.ui.v319.journal.close" : "text.ui.v319.journal.open");
            UiKit.Show(_explorer, _explorerShown);
            if (!_explorerShown)
            {
                _explorerPainted = null;
                return;
            }
            _explorer.SetAsLastSibling();
            _explorerSession = a;
            // V3.24.1 : le bouton de la monture, seulement avec les deux (le cheval et le Cerf d'Aube).
            bool both = a.World.OwnsStag && a.World.OwnsHorse;
            UiKit.Show(_explorerMount.Rect, both);
            if (both)
                _explorerMount.Text.Value = a.Text(a.World.MountId == EdS.Data.Saves.SaveValidator.StagMount ? "text.ui.v3241.mount.to_horse" : "text.ui.v3241.mount.to_stag");
            ExplorerJournal j = a.ExplorerNotesThisTick;
            if (j == null || ReferenceEquals(j, _explorerPainted) && _explorerMapPager.Page == _explorerMapPage && _explorerLorePager.Page == _explorerLorePage)
                return;
            PaintExplorer(a, j);
            _explorerPainted = j;
            _explorerMapPage = _explorerMapPager.Page;
            _explorerLorePage = _explorerLorePager.Page;
        }

        private void PaintExplorer(AdventureSession a, ExplorerJournal j)
        {
            _explorerTitle.Value = a.Text("text.ui.v319.journal.title");
            _explorerRank.Value = string.Format(a.Text("text.ui.v319.journal.rank"), j.Rank, j.Done, j.Total);
            _explorerNext.Value = j.NextRank != null ? string.Format(a.Text("text.ui.v319.journal.next"), j.NextRank, j.NextRankAt) : "";
            for (int i = 0; i < _explorerKinds.Count; i++)
                _explorerKinds[i].Value = i < j.Kinds.Count ? j.Kinds[i].Label + " : " + j.Kinds[i].Done + " / " + j.Kinds[i].Total : "";
            _explorerHuntsTitle.Value = a.Text("text.ui.v319.journal.hunts_title");
            for (int i = 0; i < _explorerHunts.Count; i++)
                _explorerHunts[i].Value = i < j.Hunts.Count ? j.Hunts[i].Name + " : " + j.Hunts[i].Next : i == 0 ? a.Text("text.ui.v319.journal.no_hunt") : "";

            _explorerMapsTitle.Value = a.Text("text.ui.v319.journal.maps_title");
            _explorerMapPager.Refresh(j.Maps.Count);
            MapNote note = _explorerMapPager.First < j.Maps.Count ? j.Maps[_explorerMapPager.First] : null;
            _explorerMapName.Value = note == null ? "" : note.Here ? note.Name : note.Name + " " + a.Text("text.ui.v319.journal.elsewhere");
            _explorerRiddle.Value = note == null ? a.Text("text.ui.v319.journal.no_map") : note.Riddle;
            // Le dessin : un morceau de la carte peinte de la région où l'on est, 90 m autour du lieu, sans nom ni brouillard.
            AdventureMap region = a.RegionMap;
            Texture2D painted = note != null && note.Drawing && note.Here ? PaintedMap.For(region) : null;
            UiKit.Show(_explorerFrame, painted != null);
            if (painted != null)
            {
                _explorerDrawing.texture = painted;
                _explorerDrawing.uvRect = PaintedMap.Window(region, note.X, note.Z, 90.0);
            }

            // V3.24.8 : le savoir des pierres, ou le livre des Échos (onglet), une page à la fois.
            bool echoes = _explorerEchoes && j.EchoesTotal > 0;
            UiKit.Show(_explorerEchoTab.Rect, j.EchoesTotal > 0);
            _explorerEchoTab.Text.Value = a.Text(echoes ? "text.ui.v3248.journal.stones_tab" : "text.ui.v3248.journal.echoes_tab");
            IReadOnlyList<(string Name, string Text)> pages = echoes ? j.Echoes : j.Lore;
            _explorerLoreTitle.Value = echoes
                ? a.Text("text.ui.v3248.journal.echoes_title") + " · " + string.Format(a.Text("text.ui.v3248.journal.echo_count"), j.EchoesSeen, j.EchoesTotal)
                : a.Text("text.ui.v319.journal.lore_title");
            _explorerLorePager.Refresh(pages.Count);
            bool lore = _explorerLorePager.First < pages.Count;
            _explorerLoreName.Value = lore ? pages[_explorerLorePager.First].Name : "";
            _explorerLore.Value = lore ? pages[_explorerLorePager.First].Text : a.Text(echoes ? "text.ui.v3248.journal.no_echo" : "text.ui.v319.journal.no_lore");
        }
    }
}
