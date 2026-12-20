using System.Collections.Generic;
using EdS.Runtime;
using EdS.World;
using UnityEngine;
using UnityEngine.UI;

namespace EdS.Game
{
    /// <summary>
    /// V3.17 (chantier « Collections » des Vallons) : quatrième onglet du journal (J, pas de touche de plus) : le livre des exploits (score,
    /// prochain palier, hauts faits avec leur avancement, les cachés en « ??? » avec leur indice), le bestiaire (fiches, victoires, points
    /// faibles et butin révélés aux paliers, petit bonus), les titres (afficher sous le nom), la bibliothèque (livres lus, pages, « Lire » pour un
    /// livre du sac) et les trophées de boss (à exposer dans la maison). Tout passe par <see cref="AdventureSession"/> : un refus ne change rien
    /// et sa raison s'affiche dans les messages du jeu.
    /// </summary>
    public sealed partial class AdventureBook
    {
        private enum CollectionsSection { Exploits = 0, Bestiary = 1, Titles = 2, Library = 3, Trophies = 4 }

        private const int ExploitRows = 7, SpeciesRows = 18, CollectionTitleRows = 12, BookRows = 14, TrophyRows = 12;

        /// <summary>V3.24.4 : lignes des apparences héroïques (à droite des titres).</summary>
        private const int HeroicLookRows = 9;

        private static readonly string[] SectionKeys =
        {
            "text.ui.collections.tab.exploits", "text.ui.collections.tab.bestiary", "text.ui.collections.tab.titles", "text.ui.collections.tab.library",
            "text.ui.collections.tab.trophies",
        };

        private sealed class ExploitRow
        {
            public RectTransform Row;
            public UiText Category, Name, Text, Points, Progress;
            public Image Bar, Track;
        }

        private UiText _collectionsTab;
        private RectTransform _collections;
        private bool _collectionsShown;
        private CollectionsSection _section;
        private readonly List<UiText> _sectionTabs = new List<UiText>();
        private readonly Dictionary<CollectionsSection, RectTransform> _sections = new Dictionary<CollectionsSection, RectTransform>();

        // Livre des exploits.
        private UiText _exploitScore, _exploitNext, _exploitRewards;
        private readonly List<ExploitRow> _exploitRows = new List<ExploitRow>();
        private Pager _exploitPager;

        // Bestiaire.
        private readonly List<UiText> _speciesNames = new List<UiText>();
        private UiText _speciesCount, _speciesName, _speciesGroup, _speciesWins, _speciesHabitat, _speciesLore, _speciesWeakness, _speciesLoot, _speciesBonus;
        private int _speciesSelected;
        private Pager _speciesPager;

        // Titres.
        private UiText _titlesHeader;
        private readonly List<(UiText Name, UiButton Show)> _titleRows = new List<(UiText, UiButton)>();
        private readonly string[] _collectionTitleIds = new string[CollectionTitleRows];
        private Pager _titlePager;

        // V3.24.4 : apparences héroïques gagnées (à porter ou ôter), à droite des titres.
        private UiText _heroicLooksHeader;
        private readonly List<(UiText Name, UiButton Wear)> _heroicLookRows = new List<(UiText, UiButton)>();
        private readonly string[] _heroicLookIds = new string[HeroicLookRows];
        private readonly bool[] _heroicLookWorn = new bool[HeroicLookRows];
        private Pager _heroicLookPager;

        // Bibliothèque.
        private UiText _booksCount, _bookTitle, _bookAuthor, _bookPage, _bookPageNumber;
        private readonly List<UiText> _bookNames = new List<UiText>();
        private UiButton _bookPrevious, _bookNext, _bookRead;
        private int _bookSelected, _bookPageIndex;
        private Pager _bookPager;

        // Trophées.
        private UiText _trophiesCount, _trophiesHint;
        private readonly List<UiText> _trophyRows = new List<UiText>();
        private Pager _trophyPager;

        private void BuildCollections(RectTransform page)
        {
            _collectionsTab = Text(page, UiFace.Bold, 16f, UiKit.Muted, TextAnchor.MiddleLeft, 760f, 168f, 260f, 24f, 0f, 0.5f, 14f, true);
            Image hit = UiKit.Image(_collectionsTab.Rect, "Zone", null, new Color(1f, 1f, 1f, 0f));
            UiKit.Fill(hit.rectTransform, -6f);
            UiKit.Pointer(hit).Left = () =>
            {
                _collectionsShown = true;
                _cardShown = false;
            };
            _collections = UiKit.Node(page, "Collections");
            UiKit.Place(_collections, Vector2.zero, new Vector2(PanelWidth, PanelHeight), Vector2.zero);
            for (int i = 0; i < SectionKeys.Length; i++)
            {
                var section = (CollectionsSection)i;
                UiText tab = Text(_collections, UiFace.Bold, 15f, UiKit.Muted, TextAnchor.MiddleLeft, 60f + i * 230f, 206f, 220f, 22f, 0f, 0.5f, 10f, true);
                Image zone = UiKit.Image(tab.Rect, "Zone", null, new Color(1f, 1f, 1f, 0f));
                UiKit.Fill(zone.rectTransform, -6f);
                UiKit.Pointer(zone).Left = () => _section = section;
                _sectionTabs.Add(tab);
                RectTransform root = UiKit.Node(_collections, section.ToString());
                UiKit.Place(root, Vector2.zero, new Vector2(PanelWidth, PanelHeight), Vector2.zero);
                _sections[section] = root;
            }
            Image rule = UiKit.Image(_collections, "Filet", null, UiKit.Alpha(UiKit.Dawn, 0.35f));
            UiKit.Place(rule.rectTransform, new Vector2(60f, 226f), new Vector2(1380f, 1f), Vector2.zero);
            BuildExploits(_sections[CollectionsSection.Exploits]);
            BuildBestiary(_sections[CollectionsSection.Bestiary]);
            BuildTitles(_sections[CollectionsSection.Titles]);
            BuildLibrary(_sections[CollectionsSection.Library]);
            BuildTrophies(_sections[CollectionsSection.Trophies]);
        }

        private void BuildExploits(RectTransform root)
        {
            _exploitScore = Text(root, UiFace.Title, 30f, Color.white, TextAnchor.MiddleLeft, 60f, 256f, 700f, 36f, 0f, 0.5f, 2f);
            _exploitScore.Gold();
            _exploitNext = Text(root, UiFace.Bold, 16f, UiKit.Teal, TextAnchor.MiddleLeft, 60f, 286f, 700f, 22f, 0f, 0.5f);
            _exploitRewards = Text(root, UiFace.Body, 15f, UiKit.Muted, TextAnchor.UpperLeft, 800f, 248f, 640f, 60f, 0f, 0f);
            _exploitRewards.Wrap();
            _exploitPager = new Pager(root, ExploitRows, 1360f, 300f, 26f);
            for (int i = 0; i < ExploitRows; i++)
            {
                var row = new ExploitRow { Row = UiKit.Node(root, "Haut fait") };
                UiKit.Place(row.Row, new Vector2(60f, 320f + i * 74f), new Vector2(1380f, 68f), Vector2.zero);
                Image back = UiKit.Image(row.Row, "Fond", UiKit.Sprite("bouton_sobre", 12f), new Color(1f, 1f, 1f, 0.45f), Image.Type.Sliced);
                UiKit.Fill(back.rectTransform);
                row.Category = Text(row.Row, UiFace.Bold, 12f, UiKit.Teal, TextAnchor.MiddleLeft, 14f, 14f, 300f, 16f, 0f, 0.5f, 10f, true);
                row.Name = Text(row.Row, UiFace.Bold, 19f, UiKit.Ink, TextAnchor.MiddleLeft, 14f, 34f, 900f, 24f, 0f, 0.5f);
                row.Text = Text(row.Row, UiFace.Body, 15f, UiKit.Muted, TextAnchor.MiddleLeft, 14f, 54f, 1000f, 20f, 0f, 0.5f);
                row.Points = Text(row.Row, UiFace.Number, 24f, UiKit.Dawn, TextAnchor.MiddleRight, 1366f, 26f, 120f, 30f, 1f, 0.5f);
                row.Progress = Text(row.Row, UiFace.Bold, 14f, UiKit.Muted, TextAnchor.MiddleRight, 1366f, 54f, 200f, 18f, 1f, 0.5f);
                row.Track = UiKit.Image(row.Row, "Fond", UiKit.Sprite("cible_remplissage"), new Color(0.06f, 0.08f, 0.11f, 1f));
                UiKit.Place(row.Track.rectTransform, new Vector2(1060f, 50f), new Vector2(150f, 8f), Vector2.zero);
                row.Bar = UiKit.Image(row.Row, "Avancée", UiKit.Sprite("cible_remplissage"), UiKit.Teal, Image.Type.Filled);
                UiKit.Place(row.Bar.rectTransform, new Vector2(1060f, 50f), new Vector2(150f, 8f), Vector2.zero);
                row.Bar.fillMethod = Image.FillMethod.Horizontal;
                _exploitRows.Add(row);
            }
        }

        private void BuildBestiary(RectTransform root)
        {
            _speciesCount = Text(root, UiFace.Bold, 15f, UiKit.Muted, TextAnchor.MiddleLeft, 60f, 246f, 240f, 20f, 0f, 0.5f, 10f, true);
            // Revue Codex de la PR #363 : 37 espèces depuis le V3.18 pour 18 lignes : la liste se feuillette (rang de la page + ligne).
            _speciesPager = new Pager(root, SpeciesRows, 380f, 246f, 22f);
            for (int i = 0; i < SpeciesRows; i++)
            {
                int index = i;
                UiText name = Text(root, UiFace.Body, 17f, UiKit.Ink, TextAnchor.MiddleLeft, 60f, 272f + i * 30f, 380f, 26f, 0f, 0.5f);
                Image zone = UiKit.Image(name.Rect, "Zone", null, new Color(1f, 1f, 1f, 0f));
                UiKit.Fill(zone.rectTransform, -2f);
                UiKit.Pointer(zone).Left = () => _speciesSelected = _speciesPager.First + index;
                _speciesNames.Add(name);
            }
            _speciesName = Text(root, UiFace.Title, 30f, Color.white, TextAnchor.MiddleLeft, 480f, 262f, 900f, 36f, 0f, 0.5f, 2f);
            _speciesName.Gold();
            _speciesGroup = Text(root, UiFace.Bold, 14f, UiKit.Teal, TextAnchor.MiddleLeft, 480f, 292f, 600f, 18f, 0f, 0.5f, 10f, true);
            _speciesWins = Text(root, UiFace.Bold, 17f, UiKit.Dawn, TextAnchor.MiddleLeft, 480f, 318f, 900f, 22f, 0f, 0.5f);
            _speciesHabitat = Text(root, UiFace.Body, 17f, UiKit.Ink, TextAnchor.UpperLeft, 480f, 344f, 940f, 52f, 0f, 0f);
            _speciesHabitat.Wrap();
            _speciesLore = Text(root, UiFace.Body, 17f, UiKit.Ink, TextAnchor.UpperLeft, 480f, 404f, 940f, 110f, 0f, 0f);
            _speciesLore.Wrap();
            _speciesWeakness = Text(root, UiFace.Body, 17f, UiKit.Ink, TextAnchor.UpperLeft, 480f, 522f, 940f, 76f, 0f, 0f);
            _speciesWeakness.Wrap();
            _speciesLoot = Text(root, UiFace.Body, 17f, UiKit.Ink, TextAnchor.UpperLeft, 480f, 604f, 940f, 52f, 0f, 0f);
            _speciesLoot.Wrap();
            _speciesBonus = Text(root, UiFace.Bold, 16f, UiKit.Teal, TextAnchor.UpperLeft, 480f, 664f, 940f, 44f, 0f, 0f);
            _speciesBonus.Wrap();
        }

        private void BuildTitles(RectTransform root)
        {
            _titlesHeader = Text(root, UiFace.Bold, 16f, UiKit.Muted, TextAnchor.MiddleLeft, 60f, 250f, 900f, 22f, 0f, 0.5f, 10f, true);
            _titlePager = new Pager(root, CollectionTitleRows, 1000f, 250f, 26f);
            for (int i = 0; i < CollectionTitleRows; i++)
            {
                int index = i;
                UiText name = Text(root, UiFace.Body, 19f, UiKit.Ink, TextAnchor.MiddleLeft, 60f, 290f + i * 42f, 640f, 32f, 0f, 0.5f);
                UiButton show = UiKit.Button(root, "Afficher", "bouton_sobre", "", UiFace.Bold, 14f, UiKit.Muted, () => ToggleCollectionTitle(index));
                UiKit.Place(show.Rect, new Vector2(720f, 290f + i * 42f), new Vector2(180f, 32f), new Vector2(0f, 0.5f));
                _titleRows.Add((name, show));
            }
            // V3.24.4 : les apparences héroïques gagnées, à porter ou ôter (couleurs sur l'arme, le bouclier, la cape ; jamais de statistiques).
            _heroicLooksHeader = Text(root, UiFace.Bold, 16f, UiKit.Muted, TextAnchor.MiddleLeft, 1100f, 290f, 340f, 22f, 0f, 0.5f, 10f, true);
            _heroicLookPager = new Pager(root, HeroicLookRows, 1340f, 250f, 26f);
            for (int i = 0; i < HeroicLookRows; i++)
            {
                int index = i;
                UiText name = Text(root, UiFace.Body, 17f, UiKit.Ink, TextAnchor.MiddleLeft, 1100f, 332f + i * 42f, 230f, 32f, 0f, 0.5f);
                UiButton wear = UiKit.Button(root, "Porter", "bouton_sobre", "", UiFace.Bold, 14f, UiKit.Muted, () => ToggleHeroicLook(index));
                UiKit.Place(wear.Rect, new Vector2(1340f, 332f + i * 42f), new Vector2(100f, 32f), new Vector2(0f, 0.5f));
                _heroicLookRows.Add((name, wear));
            }
        }

        /// <summary>V3.24.4 : porte ou ôte l'apparence héroïque de la ligne <paramref name="index"/>.</summary>
        private void ToggleHeroicLook(int index)
        {
            if (_session == null || _heroicLookIds[index] == null) return;
            _session.WearHeroicLook(_heroicLookIds[index], !_heroicLookWorn[index]);
        }

        private void ToggleCollectionTitle(int index)
        {
            if (_session == null || _collectionTitleIds[index] == null) return;
            bool shown = _session.World.ActiveTitle == _collectionTitleIds[index];
            _session.ShowTitle(shown ? null : _collectionTitleIds[index]);
        }

        private void BuildLibrary(RectTransform root)
        {
            _booksCount = Text(root, UiFace.Bold, 15f, UiKit.Muted, TextAnchor.MiddleLeft, 60f, 246f, 240f, 20f, 0f, 0.5f, 10f, true);
            _bookPager = new Pager(root, BookRows, 390f, 246f, 22f);   // revue Codex de la PR #363 : aucune liste tronquée
            for (int i = 0; i < BookRows; i++)
            {
                int index = i;
                UiText name = Text(root, UiFace.Body, 17f, UiKit.Ink, TextAnchor.MiddleLeft, 60f, 272f + i * 36f, 400f, 30f, 0f, 0.5f);
                Image zone = UiKit.Image(name.Rect, "Zone", null, new Color(1f, 1f, 1f, 0f));
                UiKit.Fill(zone.rectTransform, -2f);
                UiKit.Pointer(zone).Left = () =>
                {
                    _bookSelected = _bookPager.First + index;
                    _bookPageIndex = 0;
                };
                _bookNames.Add(name);
            }
            _bookTitle = Text(root, UiFace.Title, 28f, Color.white, TextAnchor.MiddleLeft, 500f, 262f, 940f, 34f, 0f, 0.5f, 2f);
            _bookTitle.Gold();
            _bookAuthor = Text(root, UiFace.Bold, 15f, UiKit.Teal, TextAnchor.MiddleLeft, 500f, 292f, 940f, 20f, 0f, 0.5f);
            _bookPage = Text(root, UiFace.Body, 20f, UiKit.Ink, TextAnchor.UpperLeft, 500f, 320f, 920f, 400f, 0f, 0f);
            _bookPage.Wrap();
            _bookPrevious = UiKit.Button(root, "Page précédente", "bouton_sobre", "<", UiFace.Bold, 16f, UiKit.Ink, () => _bookPageIndex = Mathf.Max(0, _bookPageIndex - 1));
            UiKit.Place(_bookPrevious.Rect, new Vector2(500f, 744f), new Vector2(54f, 32f), Vector2.zero);
            _bookPageNumber = Text(root, UiFace.Bold, 15f, UiKit.Muted, TextAnchor.MiddleCenter, 620f, 760f, 120f, 24f, 0.5f, 0.5f);
            _bookNext = UiKit.Button(root, "Page suivante", "bouton_sobre", ">", UiFace.Bold, 16f, UiKit.Ink, () => _bookPageIndex++);
            UiKit.Place(_bookNext.Rect, new Vector2(686f, 744f), new Vector2(54f, 32f), Vector2.zero);
            _bookRead = UiKit.Button(root, "Lire", "bouton", "", UiFace.Bold, 15f, new Color(0.1f, 0.05f, 0.02f), ReadSelectedBook);
            UiKit.Place(_bookRead.Rect, new Vector2(1200f, 744f), new Vector2(220f, 36f), Vector2.zero);
        }

        private void ReadSelectedBook()
        {
            if (_session == null) return;
            IReadOnlyList<BookEntry> books = _session.Library();
            if (_bookSelected < books.Count) _session.ReadBook(books[_bookSelected].Item);
        }

        private void BuildTrophies(RectTransform root)
        {
            _trophiesCount = Text(root, UiFace.Bold, 15f, UiKit.Muted, TextAnchor.MiddleLeft, 60f, 246f, 600f, 20f, 0f, 0.5f, 10f, true);
            _trophiesHint = Text(root, UiFace.Body, 15f, UiKit.Muted, TextAnchor.MiddleLeft, 60f, 790f, 900f, 20f, 0f, 0.5f);
            _trophyPager = new Pager(root, 2 * TrophyRows, 1360f, 246f, 22f);   // revue Codex de la PR #363 : aucune liste tronquée
            for (int i = 0; i < 2 * TrophyRows; i++)
                _trophyRows.Add(Text(root, UiFace.Body, 18f, UiKit.Ink, TextAnchor.MiddleLeft, 60f + (i / TrophyRows) * 700f, 280f + (i % TrophyRows) * 40f, 660f, 32f, 0f, 0.5f));
        }

        // --- Une image de l'onglet ---------------------------------------------------------------------------------------------

        /// <summary>Une image de l'onglet « Collections » du journal (les quêtes et la carte cachées).</summary>
        private void RefreshCollections(AdventureSession a)
        {
            _collectionsTab.Value = a.Text("text.ui.journal.collections") + (a.ExploitsAnnounced > _exploitsSeen ? " •" : "");
            _collectionsTab.Color = _collectionsShown ? UiKit.Dawn : UiKit.Muted;
            UiKit.Show(_collections, _collectionsShown);
            if (!_collectionsShown) return;
            _exploitsSeen = a.ExploitsAnnounced;
            for (int i = 0; i < _sectionTabs.Count; i++)
            {
                _sectionTabs[i].Value = a.Text(SectionKeys[i]);
                _sectionTabs[i].Color = (int)_section == i ? UiKit.Dawn : UiKit.Muted;
                UiKit.Show(_sections[(CollectionsSection)i], (int)_section == i);
            }
            switch (_section)
            {
                case CollectionsSection.Exploits: RefreshExploits(a); break;
                case CollectionsSection.Bestiary: RefreshBestiary(a); break;
                case CollectionsSection.Titles: RefreshCollectionTitles(a); break;
                case CollectionsSection.Library: RefreshLibrary(a); break;
                case CollectionsSection.Trophies: RefreshTrophies(a); break;
            }
        }

        private int _exploitsSeen;

        private void RefreshExploits(AdventureSession a)
        {
            var score = a.ExploitScore();
            _exploitScore.Value = string.Format(a.Text("text.ui.collections.points"), score.Points, score.Done, score.Total);
            _exploitNext.Value = score.NextTier is int next ? string.Format(a.Text("text.ui.collections.next_tier"), next) : a.Text("text.ui.collections.all_tiers");
            var rewards = a.CollectionRewards();
            _exploitRewards.Value = string.Format(a.Text("text.ui.collections.looks"), rewards.Looks.Count) + (rewards.Looks.Count > 0 ? " : " + string.Join(", ", rewards.Looks) : "")
                + (rewards.Slots > 0 ? "\n" + string.Format(a.Text("text.ui.collections.slots"), rewards.Slots) : "");
            IReadOnlyList<ExploitEntry> list = a.Exploits();
            _exploitPager.Refresh(list.Count);
            for (int i = 0; i < _exploitRows.Count; i++)
            {
                ExploitRow row = _exploitRows[i];
                int index = _exploitPager.First + i;
                bool used = index < list.Count;
                UiKit.Show(row.Row, used);
                if (!used) continue;
                ExploitEntry e = list[index];
                row.Category.Value = e.Category + (e.Done ? " · " + a.Text("text.ui.collections.done") : "");
                row.Name.Value = e.Name + (e.Reward != null ? " — " + e.Reward : "");
                row.Name.Color = e.Done ? UiKit.Dawn : UiKit.Ink;
                row.Text.Value = e.Text;
                row.Points.Value = e.Points.ToString();
                row.Progress.Value = e.Progress ?? "";
                UiKit.Show(row.Track, e.Progress != null);
                UiKit.Show(row.Bar, e.Progress != null);
                row.Bar.fillAmount = (float)e.Fraction;
            }
        }

        private void RefreshBestiary(AdventureSession a)
        {
            IReadOnlyList<SpeciesEntry> list = a.Bestiary();
            int known = 0;
            foreach (SpeciesEntry s in list) if (s.Known) known++;
            _speciesCount.Value = string.Format(a.Text("text.ui.collections.species_count"), known, list.Count);
            if (_speciesSelected >= list.Count) _speciesSelected = 0;
            _speciesPager.Refresh(list.Count);
            for (int i = 0; i < _speciesNames.Count; i++)
            {
                int index = _speciesPager.First + i;
                bool used = index < list.Count;
                UiKit.Show(_speciesNames[i].Rect, used);
                if (!used) continue;
                _speciesNames[i].Value = list[index].Known ? list[index].Name + " · " + list[index].Wins : a.Text("text.ui.collections.hidden");
                _speciesNames[i].Color = index == _speciesSelected ? UiKit.Dawn : list[index].Known ? UiKit.Ink : UiKit.Muted;
            }
            SpeciesEntry e = list.Count > 0 ? list[_speciesSelected] : null;
            _speciesName.Value = e == null ? "" : e.Known ? e.Name : a.Text("text.ui.collections.unknown_species");
            _speciesGroup.Value = e != null ? e.Group : "";
            _speciesWins.Value = e != null && e.Known ? string.Format(a.Text("text.ui.collections.wins"), e.Wins) : "";
            _speciesHabitat.Value = e != null ? e.Habitat : "";
            _speciesLore.Value = e != null ? e.Lore : "";
            _speciesWeakness.Value = e != null ? e.Weakness : "";
            _speciesLoot.Value = e != null ? e.Loot : "";
            _speciesBonus.Value = e != null ? e.Bonus : "";
        }

        private void RefreshCollectionTitles(AdventureSession a)
        {
            IReadOnlyList<TitleEntry> titles = a.AllTitles();
            string shown = a.ShownTitle;
            _titlesHeader.Value = string.Format(a.Text("text.ui.collections.titles_count"), titles.Count) + " · "
                + (shown != null ? string.Format(a.Text("text.ui.collections.shown_title"), shown) : a.Text("text.ui.collections.no_title"));
            _titlePager.Refresh(titles.Count);
            for (int i = 0; i < _titleRows.Count; i++)
            {
                int index = _titlePager.First + i;
                bool used = index < titles.Count;
                UiKit.Show(_titleRows[i].Name.Rect, used);
                UiKit.Show(_titleRows[i].Show.Rect, used);
                _collectionTitleIds[i] = used ? titles[index].Id : null;
                if (!used) continue;
                _titleRows[i].Name.Value = titles[index].Name;
                _titleRows[i].Name.Color = titles[index].Shown ? UiKit.Dawn : UiKit.Ink;
                _titleRows[i].Show.Text.Value = a.Text(titles[index].Shown ? "text.ui.collections.hide" : "text.ui.collections.show");
            }
            RefreshHeroicLooks(a);
        }

        /// <summary>V3.24.4 : les apparences héroïques gagnées, portées ou non (une par pièce : arme, bouclier, cape).</summary>
        private void RefreshHeroicLooks(AdventureSession a)
        {
            IReadOnlyList<HeroicLookEntry> looks = a.HeroicLookEntries();
            _heroicLooksHeader.Value = looks.Count == 0 ? a.Text("text.ui.v3244.looks.none") : string.Format(a.Text("text.ui.v3244.looks.title"), looks.Count);
            _heroicLookPager.Refresh(looks.Count);
            for (int i = 0; i < _heroicLookRows.Count; i++)
            {
                int index = _heroicLookPager.First + i;
                bool used = index < looks.Count;
                UiKit.Show(_heroicLookRows[i].Name.Rect, used);
                UiKit.Show(_heroicLookRows[i].Wear.Rect, used);
                _heroicLookIds[i] = used ? looks[index].Id : null;
                _heroicLookWorn[i] = used && looks[index].Worn;
                if (!used) continue;
                _heroicLookRows[i].Name.Value = looks[index].Name + " · " + a.Text("text.ui.v3244.looks.piece." + looks[index].Piece);
                _heroicLookRows[i].Name.Color = looks[index].Worn ? UiKit.Dawn : UiKit.Ink;
                _heroicLookRows[i].Wear.Text.Value = a.Text(looks[index].Worn ? "text.ui.v3244.looks.remove" : "text.ui.v3244.looks.wear");
            }
        }

        private void RefreshLibrary(AdventureSession a)
        {
            IReadOnlyList<BookEntry> books = a.Library();
            int read = 0;
            foreach (BookEntry b in books) if (b.Read) read++;
            _booksCount.Value = string.Format(a.Text("text.ui.collections.books_count"), read, books.Count);
            if (_bookSelected >= books.Count) _bookSelected = 0;
            _bookPager.Refresh(books.Count);
            for (int i = 0; i < _bookNames.Count; i++)
            {
                int index = _bookPager.First + i;
                bool used = index < books.Count;
                UiKit.Show(_bookNames[i].Rect, used);
                if (!used) continue;
                _bookNames[i].Value = books[index].Title + " · " + books[index].Category;
                _bookNames[i].Color = index == _bookSelected ? UiKit.Dawn : books[index].Read ? UiKit.Ink : UiKit.Muted;
            }
            BookEntry e = books.Count > 0 ? books[_bookSelected] : null;
            bool open = e != null && e.Read && e.Pages.Count > 0;
            if (open && _bookPageIndex >= e.Pages.Count) _bookPageIndex = e.Pages.Count - 1;
            _bookTitle.Value = e != null ? e.Title : "";
            _bookAuthor.Value = e != null ? e.Author : "";
            _bookPage.Value = open ? e.Pages[_bookPageIndex] : "";
            _bookPageNumber.Value = open ? string.Format(a.Text("text.ui.collections.page"), _bookPageIndex + 1, e.Pages.Count) : "";
            UiKit.Show(_bookPrevious.Rect, open);
            UiKit.Show(_bookNext.Rect, open);
            if (open)
            {
                _bookPrevious.Enable(_bookPageIndex > 0);
                _bookNext.Enable(_bookPageIndex + 1 < e.Pages.Count);
            }
            // « Lire » : un livre pas encore lu, que le personnage a sur lui (dans le sac ou porté, comme le livre de contes).
            bool readable = e != null && !e.Read && a.World.CanReadBook(e.Item) == CollectionRefusal.None;
            UiKit.Show(_bookRead.Rect, readable);
            _bookRead.Text.Value = a.Text("text.ui.collections.read");
        }

        private void RefreshTrophies(AdventureSession a)
        {
            IReadOnlyList<TrophyEntry> list = a.Trophies();
            int won = 0;
            foreach (TrophyEntry t in list) if (t.Won) won++;
            _trophiesCount.Value = string.Format(a.Text("text.ui.collections.trophies_count"), won, list.Count);
            _trophiesHint.Value = a.Text("text.ui.collections.trophy_hint");
            _trophyPager.Refresh(list.Count);
            for (int i = 0; i < _trophyRows.Count; i++)
            {
                int index = _trophyPager.First + i;
                bool used = index < list.Count;
                UiKit.Show(_trophyRows[i].Rect, used);
                if (!used) continue;
                _trophyRows[i].Value = list[index].Won ? "• " + list[index].Name : "– " + a.Text("text.ui.collections.trophy_missing");
                _trophyRows[i].Color = list[index].Won ? UiKit.Dawn : UiKit.Muted;
            }
        }

        // --- Sacs portés (onglet Personnage) -------------------------------------------------------------------------------------

        private readonly List<UiButton> _bagSlots = new List<UiButton>();
        private UiText _bagSlotsTitle;
        private Pager _bagPager;

        // Revue Codex de la PR #363 : sac choisi dans l'inventaire quand les places de sacs sont toutes prises ; le clic suivant sur une place
        // de sac portée l'échange (EquipBag(place, slot), atomique, refusé en combat) au lieu d'ôter ce sac.
        private int _bagSwapPlace = -1;
        private string _bagSwapItem;

        /// <summary>Clic sur un sac de l'inventaire : il se porte ; places de sacs toutes prises : il attend la place de sac à remplacer.</summary>
        private void UseBagItem(int place, string item)
        {
            InventoryRefusal refusal = _session.EquipBag(place);
            if (refusal == InventoryRefusal.BagSlotsFull)
            {
                _bagSwapPlace = place;
                _bagSwapItem = item;
            }
            else ClearBagSwap();
        }

        private void ClearBagSwap()
        {
            _bagSwapPlace = -1;
            _bagSwapItem = null;
        }

        /// <summary>Place dans l'inventaire du sac qui attend son échange, s'il y est toujours (sinon l'attente s'efface).</summary>
        private int PendingBagSwap()
        {
            if (_session == null || _bagSwapPlace < 0) return -1;
            var stacks = _session.World.Inventory.Stacks;
            if (_bagSwapPlace < stacks.Count && stacks[_bagSwapPlace].Item == _bagSwapItem) return _bagSwapPlace;
            ClearBagSwap();
            return -1;
        }

        /// <summary>Clic sur la place de sac <paramref name="slot"/> : échange avec le sac en attente, sinon ôte le sac porté.</summary>
        private void ClickBagSlot(int slot)
        {
            if (_session == null) return;
            int place = PendingBagSwap();
            if (place >= 0)
            {
                _session.EquipBag(place, slot);   // échange : le sac choisi prend la place, l'ancien revient dans l'inventaire (refus : rien ne change)
                ClearBagSwap();
            }
            else if (slot < _session.World.Inventory.Bags.Count) _session.UnequipBag(slot);
        }

        /// <summary>V3.17 : les places de sacs sous l'inventaire (clic : ôter le sac, ou l'échanger avec le sac choisi), et les pages de
        /// l'inventaire agrandi.</summary>
        private void BuildBagSlots(RectTransform page)
        {
            _bagSlotsTitle = Text(page, UiFace.Bold, 12f, UiKit.Muted, TextAnchor.MiddleLeft, 730f, 489f, 90f, 18f, 0f, 0.5f, 8f, true);
            for (int i = 0; i < 4; i++)
            {
                int slot = i;
                UiButton b = UiKit.Button(page, "Place de sac", "bouton_sobre", "", UiFace.Bold, 11f, UiKit.Muted, () => ClickBagSlot(slot));
                UiKit.Place(b.Rect, new Vector2(820f + i * 156f, 480f), new Vector2(150f, 20f), Vector2.zero);
                _bagSlots.Add(b);
            }
            _bagPager = new Pager(page, 24, 1000f, 168f, 22f);
        }

        private void RefreshBagSlots(AdventureSession a)
        {
            Inventory inv = a.World.Inventory;
            int slots = inv.Catalog.BagSlots;
            bool swapping = PendingBagSwap() >= 0;   // un sac attend : les places portées se proposent à l'échange
            _bagSlotsTitle.Value = string.Format(a.Text("text.ui.bag.slots"), inv.Bags.Count, slots);
            UiKit.Show(_bagSlotsTitle.Rect, slots > 0);
            for (int i = 0; i < _bagSlots.Count; i++)
            {
                bool shown = i < slots;
                UiKit.Show(_bagSlots[i].Rect, shown);
                if (!shown) continue;
                bool worn = i < inv.Bags.Count;
                _bagSlots[i].Text.Value = (worn && swapping ? "» " : "") + (worn ? a.Item(inv.Bags[i]).Name + " +" + a.Item(inv.Bags[i]).Bag : a.Text("text.ui.bag.empty_slot"));
                _bagSlots[i].Text.Color = worn && swapping ? UiKit.Teal : worn ? UiKit.Dawn : UiKit.Muted;
            }
            _bagPager.Refresh(_filter == InventoryFilter.All ? inv.Capacity : _visible.Count);   // un filtre feuillette ses seules places
        }

        /// <summary>V3.17 : rang de la première case de la page de l'inventaire montrée (24 cases par page).</summary>
        private int BagOffset => _bagPager != null ? _bagPager.First : 0;
    }
}
