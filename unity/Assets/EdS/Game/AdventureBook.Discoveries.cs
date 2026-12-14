using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.23.4 (défaut vu en jeu le 14 décembre 2026 : les entrées longues de la colonne « Découvertes » du journal se chevauchaient, chacune
    /// ayant la même hauteur fixe de 64) : chaque entrée prend la hauteur de son texte (mesurée par TextMeshPro, ou estimée par
    /// <see cref="BookLayout"/>), la colonne est coupée en pages quand elle ne tient pas (boutons « &lt; 1 / 2 &gt; » à droite du titre ; au doigt comme à la souris).
    /// Rien n'est recalculé à chaque image : la liste est relue deux fois par seconde au plus, la mise en page seulement quand elle change.
    /// </summary>
    public sealed partial class AdventureBook
    {
        private const int DiscoveryRows = 16;
        private const float DiscoveryX = 960f, DiscoveryRefresh = 0.5f;

        private Pager _discoveryPager;
        private readonly List<string> _discoverySource = new List<string>(), _discoveryTexts = new List<string>();
        private readonly List<double> _discoveryHeights = new List<double>();
        private List<int> _discoveryStarts = new List<int> { 0 };
        private string _discoveryTitleText = "", _discoveryLabel = "";
        private float _discoveryRead = -10f;
        private int _discoveryAppliedPage = -1;
        private bool _discoveryDirty = true, _discoveryVisible, _discoveryLoaded;

        /// <summary>Titre, lignes de texte et pages de la colonne (appelé par <see cref="BuildJournal"/>).</summary>
        private void BuildDiscoveries(RectTransform page)
        {
            _discoveriesTitle = Text(page, UiFace.Bold, 15f, UiKit.Muted, TextAnchor.MiddleLeft, DiscoveryX, 168f, 300f, 20f, 0f, 0.5f, 14f, true);
            _discoveryPager = new Pager(page, 1, 1390f, 168f, (float)BookLayout.TouchHeight);   // 40 de haut : au doigt
            for (int i = 0; i < DiscoveryRows; i++)
            {
                UiText line = Text(page, UiFace.Body, (float)BookLayout.DiscoveryFont, UiKit.Ink, TextAnchor.UpperLeft, DiscoveryX, (float)BookLayout.DiscoveryTop,
                    (float)BookLayout.DiscoveryWidth, (float)BookLayout.DiscoveryLine, 0f, 0f);
                line.Wrap();
                _discoveries.Add(line);
            }
        }

        /// <summary>Cache la colonne (onglet « Carte » ou « Collections » ouvert).</summary>
        private void HideDiscoveries()
        {
            _discoveriesTitle.Value = "";
            foreach (UiText line in _discoveries) line.Value = "";
            if (_discoveryVisible) _discoveryPager.Refresh(0);
            _discoveryVisible = false;
            _discoveryAppliedPage = -1;
        }

        /// <summary>Une image de la colonne : relit la liste au plus deux fois par seconde, ne pose les lignes que si la liste ou la page change.</summary>
        private void RefreshDiscoveries(AdventureSession a)
        {
            if (Time.unscaledTime - _discoveryRead >= DiscoveryRefresh)
            {
                _discoveryRead = Time.unscaledTime;
                IReadOnlyList<string> found = a.Discoveries();
                bool same = found.Count == _discoverySource.Count;
                for (int i = 0; same && i < found.Count; i++) same = found[i] == _discoverySource[i];
                // Le titre suit aussi la langue (son libellé change sans que la liste change).
                string label = a.Text("text.ui.title.discoveries");
                if (!same || !_discoveryLoaded || label != _discoveryLabel) LoadDiscoveries(a, found, label);
            }
            if (!_discoveryDirty && _discoveryPager.Page == _discoveryAppliedPage && _discoveryVisible) return;
            _discoveryDirty = false;
            _discoveryVisible = true;
            _discoveriesTitle.Value = _discoveryTitleText;
            _discoveryPager.Refresh(_discoveryStarts.Count);
            _discoveryAppliedPage = _discoveryPager.Page;
            int first = _discoveryStarts[_discoveryAppliedPage];
            int end = _discoveryAppliedPage + 1 < _discoveryStarts.Count ? _discoveryStarts[_discoveryAppliedPage + 1] : _discoveryTexts.Count;
            double top = BookLayout.DiscoveryTop;
            for (int i = 0; i < _discoveries.Count; i++)
            {
                int index = first + i;
                bool used = index < end;
                _discoveries[i].Value = used ? _discoveryTexts[index] : "";
                if (!used) continue;
                double height = _discoveryHeights[index];
                UiKit.Place(_discoveries[i].Rect, new Vector2(DiscoveryX, (float)top), new Vector2((float)BookLayout.DiscoveryWidth, (float)height), Vector2.zero);
                top = BookLayout.NextTop(top, height, BookLayout.DiscoveryGap);
            }
        }

        /// <summary>La liste a changé : textes, hauteurs mesurées, pages.</summary>
        private void LoadDiscoveries(AdventureSession a, IReadOnlyList<string> found, string label)
        {
            _discoverySource.Clear();
            _discoveryTexts.Clear();
            _discoveryHeights.Clear();
            UiText ruler = _discoveries[0];   // même police, même largeur : sert à mesurer
            for (int i = 0; i < found.Count; i++)
            {
                _discoverySource.Add(found[i]);
                string text = "– " + found[i];
                _discoveryTexts.Add(text);
                _discoveryHeights.Add(BookLayout.EntryHeight(text, ruler.PreferredHeight((float)BookLayout.DiscoveryWidth, text)));
            }
            _discoveryStarts = BookLayout.Pages(_discoveryHeights, BookLayout.DiscoveryAvailable, BookLayout.DiscoveryGap, DiscoveryRows);
            _discoveryLabel = label;
            _discoveryTitleText = label + " · " + found.Count;
            _discoveryPager.Reset();   // la liste a changé : retour à la première page
            _discoveryDirty = true;
            _discoveryLoaded = true;
        }
    }
}
