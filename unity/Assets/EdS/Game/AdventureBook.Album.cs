using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace EdS.Game
{
    /// <summary>
    /// V3.24.3 (décision de Damien du 19 décembre 2026, mode photo et cartes postales) : l'album des cartes postales, sur la page de la carte
    /// (L) : un bouton « Album » ouvre, par-dessus la carte peinte, les cartes par pages de six. Une carte trouvée montre son illustration fixe
    /// (une peinture déjà livrée : écran de chargement ou écran titre), son nom, sa légende et, dans un coin, la photo du joueur prise à ce
    /// point de vue ; une carte manquante, son illustration assombrie et un indice. Le bouton « Mode photo » ouvre le mode photo (le seul accès
    /// au toucher). Les données viennent du cœur (<see cref="AdventureSession.Album"/>, testées sans Unity) ; ici, l'affichage seulement.
    /// </summary>
    public sealed partial class AdventureBook
    {
        private const int AlbumCards = 6;
        private const float AlbumCellW = 370f, AlbumCellH = 255f, AlbumPaintW = 340f, AlbumPaintH = 170f;

        private RectTransform _album;
        private UiButton _albumToggle, _albumPhotoButton;
        private bool _albumShown, _explorerSeen, _photoModeAsked;
        private UiText _albumTitle, _albumCount, _albumFolder, _albumCredit;
        private readonly List<(RectTransform Cell, RawImage Painting, RawImage Photo, UiText Name, UiText Text)> _albumCells =
            new List<(RectTransform, RawImage, RawImage, UiText, UiText)>();
        private Pager _albumPager;
        private int _albumPage = -1;
        private EdS.Data.Saves.SavedExploration _albumState;   // état peint en dernier : l'album n'est recalculé qu'au changement

        // Peintures lues pour l'album : rendues à la fermeture (six à la fois au plus, même sur un téléphone).
        private readonly HashSet<string> _albumTextures = new HashSet<string>();

        /// <summary>Le bouton de l'album et son panneau, cachés tant qu'on ne l'ouvre pas (appelé par <see cref="BuildMap"/>).</summary>
        private void BuildAlbum(RectTransform page)
        {
            _albumToggle = UiKit.Button(page, "Album", "bouton_sobre", "", UiFace.Bold, 15f, UiKit.Ink, () =>
            {
                _albumShown = !_albumShown;
                if (_albumShown) _explorerShown = false;   // un seul panneau sur la carte
            });
            UiKit.Place(_albumToggle.Rect, new Vector2(PanelWidth - 290f, 112f), new Vector2(200f, 36f), new Vector2(1f, 0.5f));

            _album = UiKit.Node(page, "Album des cartes postales");
            UiKit.Place(_album, new Vector2(MapX + 260f, MapY + 10f), new Vector2(MapW - 270f, MapH - 20f), Vector2.zero);
            UiKit.Fill(UiKit.Image(_album, "Dalle", UiKit.WindowSprite(), new Color(1f, 1f, 1f, 0.96f), Image.Type.Sliced).rectTransform);
            _albumTitle = Text(_album, UiFace.Title, 26f, Color.white, TextAnchor.MiddleLeft, 30f, 34f, 420f, 34f, 0f, 0.5f, 2f);
            _albumTitle.Gold();
            _albumCount = Text(_album, UiFace.Bold, 18f, UiKit.Dawn, TextAnchor.MiddleLeft, 460f, 34f, 300f, 24f, 0f, 0.5f);
            _albumPhotoButton = UiKit.Button(_album, "Mode photo", "bouton_sobre", "", UiFace.Bold, 15f, UiKit.Ink, () => _photoModeAsked = true);
            UiKit.Place(_albumPhotoButton.Rect, new Vector2(MapW - 300f, 34f), new Vector2(220f, 38f), new Vector2(1f, 0.5f));
            for (int i = 0; i < AlbumCards; i++)
            {
                float x = 20f + (i % 3) * AlbumCellW, y = 66f + (i / 3) * AlbumCellH;
                RectTransform cell = UiKit.Node(_album, "Carte postale");
                UiKit.Place(cell, new Vector2(x, y), new Vector2(AlbumCellW - 20f, AlbumCellH - 10f), Vector2.zero);
                RectTransform frame = UiKit.Mask(cell, "Cadre", null);
                UiKit.Place(frame, new Vector2(5f, 0f), new Vector2(AlbumPaintW, AlbumPaintH), Vector2.zero);
                RawImage painting = UiKit.Raw(frame, "Illustration", null, Color.white);
                UiKit.Fill(painting.rectTransform);
                RawImage photo = UiKit.Raw(frame, "Ta photo", null, Color.white);
                UiKit.Place(photo.rectTransform, new Vector2(AlbumPaintW - 6f, AlbumPaintH - 6f), new Vector2(128f, 72f), new Vector2(1f, 1f));
                UiText name = Text(cell, UiFace.Title, 18f, UiKit.Dawn, TextAnchor.MiddleLeft, 5f, AlbumPaintH + 16f, AlbumPaintW, 24f, 0f, 0.5f);
                UiText text = Text(cell, UiFace.Body, 14f, UiKit.Ink, TextAnchor.UpperLeft, 5f, AlbumPaintH + 30f, AlbumPaintW, 48f, 0f, 0f);
                text.Wrap();
                _albumCells.Add((cell, painting, photo, name, text));
            }
            _albumPager = new Pager(_album, AlbumCards, 560f, 590f, 30f);
            _albumFolder = Text(_album, UiFace.Body, 13f, UiKit.Muted, TextAnchor.MiddleLeft, 30f, 590f, 420f, 20f, 0f, 0.5f);
            _albumCredit = Text(_album, UiFace.Body, 13f, UiKit.Muted, TextAnchor.MiddleRight, MapW - 300f, 590f, 460f, 20f, 1f, 0.5f);
            UiKit.Show(_album, false);
        }

        /// <summary>Le bouton « Mode photo » de l'album a été pressé depuis la dernière lecture (lu une fois par <see cref="EdsGame"/>).</summary>
        public bool TakePhotoModeRequest()
        {
            bool asked = _photoModeAsked;
            _photoModeAsked = false;
            if (asked) _albumShown = false;
            return asked;
        }

        /// <summary>
        /// Une image de l'album (appelé par <see cref="RefreshMap"/>, après le carnet). Fermé, rien n'est calculé ; ouvert, il n'est repeint
        /// qu'au changement de page ou de cartes trouvées. Ouvrir le carnet ferme l'album.
        /// </summary>
        private void RefreshAlbum(AdventureSession a)
        {
            if (_explorerShown && !_explorerSeen) _albumShown = false;   // le carnet vient de s'ouvrir
            _explorerSeen = _explorerShown;
            _albumToggle.Text.Value = a.Text(_albumShown ? "text.ui.v3243.album.close" : "text.ui.v3243.album.open");
            UiKit.Show(_album, _albumShown);
            if (!_albumShown)
            {
                _albumPage = -1;
                _albumState = null;
                ReleaseAlbum();
                return;
            }
            _album.SetAsLastSibling();
            // Relecture indépendante de la PR #402 : rien n'est alloué tant que ni les cartes trouvées (état immuable de la sauvegarde) ni la page
            // ne changent ; l'album n'est recalculé qu'au changement.
            if (ReferenceEquals(a.World.ExplorationState, _albumState) && _albumPager.Page == _albumPage) return;
            _albumState = a.World.ExplorationState;
            PostcardAlbum album = a.Album();
            _albumPage = _albumPager.Page;
            _albumTitle.Value = a.Text("text.ui.v3243.album.title");
            _albumCount.Value = string.Format(a.Text("text.ui.v3243.album.count"), album.Found, album.Total);
            _albumPhotoButton.Text.Value = a.Text("text.ui.v3243.album.photo_mode");
            _albumFolder.Value = a.Text("text.ui.v3243.album.folder");
            _albumCredit.Value = a.Text("text.ui.v3243.album.credit");
            _albumPager.Refresh(album.Total);
            for (int i = 0; i < _albumCells.Count; i++)
            {
                (RectTransform cell, RawImage painting, RawImage photo, UiText name, UiText text) = _albumCells[i];
                int index = _albumPager.First + i;
                bool shown = index < album.Total;
                UiKit.Show(cell, shown);
                if (!shown) continue;
                PostcardEntry card = album.Cards[index];
                // Toujours la petite taille (1 280 × 720) : six cartes à la fois, même sur un PC fort.
                string path = PhotoRules.PaintingPath(card.Painting, DeviceTier.Phone);
                painting.texture = UiKit.Texture(path);
                _albumTextures.Add(path);
                painting.color = card.Found ? Color.white : new Color(0.22f, 0.24f, 0.28f, 1f);
                Texture2D mine = card.Found ? PostcardPhotos.For(card.Id) : null;
                photo.texture = mine;
                UiKit.Show(photo, mine != null);
                name.Value = card.Found ? card.Name : a.Text("text.ui.v3243.album.missing");
                name.Color = card.Found ? UiKit.Dawn : UiKit.Muted;
                text.Value = card.Found ? card.Caption : card.Clue;
            }
        }

        /// <summary>
        /// Revue Codex de la PR #402 : ferme l'album et rend ses images quand on quitte la page de la carte (autre onglet, livre fermé par L
        /// ou Échap) ou que le livre est caché (<see cref="Hide"/>) ; la prochaine ouverture repart d'un état neuf (l'album fermé, repeint en
        /// entier). Sans effet (et sans rien allouer) quand il est déjà fermé et rendu : appelé à chaque image hors de la carte.
        /// </summary>
        private void CloseAlbum()
        {
            if (!_albumShown && _albumState == null && _albumTextures.Count == 0) return;
            _albumShown = false;
            _albumPage = -1;
            _albumState = null;
            if (_album != null) UiKit.Show(_album, false);
            ReleaseAlbum();
        }

        /// <summary>Rend la mémoire des peintures de l'album (elles se relisent à la prochaine ouverture).</summary>
        private void ReleaseAlbum()
        {
            if (_albumTextures.Count == 0) return;
            foreach (var (_, painting, photo, _, _) in _albumCells)
            {
                painting.texture = null;
                photo.texture = null;
            }
            foreach (string path in _albumTextures) UiKit.Forget(path);
            _albumTextures.Clear();
            PostcardPhotos.Clear();   // relecture indépendante de la PR #402 : les photos lues sont détruites à la fermeture
        }
    }
}
