using System.Collections.Generic;
using System.Linq;
using EdS.Data.Items;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.Domain.Builds;
using EdS.Domain.Stats;
using EdS.Data.Zones;
using EdS.Runtime;
using EdS.World;
using UnityEngine;
using UnityEngine.UI;

namespace EdS.Game
{
    /// <summary>
    /// Essai réaliste 6, étape 2 (essai de Damien du 27 octobre 2026 : « l'interface est mieux mais c'est pas ce que je préfère pareil pour
    /// l'inventaire, l'aide tout ces petits détails ») : les écrans de l'aventure en uGUI, dans le style « Fragments du Seuil ». Un grand
    /// panneau à onglets : **Personnage** (I : équipement autour du sceau du Bastion, statut, sac, expérience, métiers), **Arbre des
    /// Éclats** (ouvre l'arbre des talents), **Journal** (J : quêtes et découvertes), **Atelier** (K : recettes et métiers), **Carte**
    /// (L : la carte peinte en grand, lieux et repères) ; et le dialogue avec un PNJ, en bas de l'écran. Sous-lot V1.5 : l'onglet
    /// **Compétences** (B, <c>AdventureBook.Skills.cs</c>). Toute action passe par <see cref="AdventureSession"/>, donc par le cœur : un
    /// refus ne change rien et sa raison s'affiche (messages du jeu).
    /// </summary>
    public sealed partial class AdventureBook
    {
        /// <summary>Ce que le panneau demande au jeu : rien, fermer, ou ouvrir l'arbre des Éclats.</summary>
        public enum Request { None, Close, Talents }

        private const float PanelWidth = 1500f, PanelHeight = 880f;

        /// <summary>
        /// Onglets, de gauche à droite : écran ouvert (<see cref="AdventureScreens.Panel.None"/> : l'arbre des Éclats, qui s'ouvre à part),
        /// clé du texte, largeur. Sous-lot V1.5 : les compétences à côté du personnage.
        /// </summary>
        internal static readonly (AdventureScreens.Panel Panel, string Key, float Width)[] Tabs =
        {
            (AdventureScreens.Panel.Inventory, "text.ui.tab.character", 150f), (AdventureScreens.Panel.Skills, "text.ui.tab.skills", 165f),
            (AdventureScreens.Panel.Troop, "text.ui.tab.troop", 110f),   // V3.23.22 : la troupe, qui suit le héros (AdventureBook.Troop.cs)
            (AdventureScreens.Panel.None, "text.ui.tab.talents", 210f), (AdventureScreens.Panel.Journal, "text.ui.tab.journal", 130f),
            (AdventureScreens.Panel.Chronicle, "text.v3242.chronique.livre", 140f),   // V3.24.9 : la chronique du Bourg (AdventureBook.Chronicle.cs)
            (AdventureScreens.Panel.Crafting, "text.ui.tab.crafting", 130f), (AdventureScreens.Panel.Map, "text.ui.tab.map", 120f),
        };

        private sealed class Cell
        {
            public RectTransform Rect;
            public Image Slab, Icon, Edge;
            public UiText Count, Label, Name;
        }

        private readonly Canvas _canvas;
        private readonly CanvasGroup _fade;
        private readonly RectTransform _book, _panel;
        private bool _bookShown;
        private RawImage _table;
        private readonly UiText _title, _subtitle, _close;
        private readonly List<UiText> _tabs = new List<UiText>();
        private readonly Dictionary<AdventureScreens.Panel, RectTransform> _pages = new Dictionary<AdventureScreens.Panel, RectTransform>();
        private AdventureSession _session;
        private Request _request;
        private float _time;

        // Personnage.
        private readonly Dictionary<string, Cell> _slots = new Dictionary<string, Cell>();
        private readonly List<Cell> _bag = new List<Cell>();
        private UiText _bagTitle, _xpValue, _xpNote, _health, _endurance, _points;

        /// <summary>
        /// V3.13 (défaut 3 de l'essai joué du 9 décembre 2026, soir : des clics dans le sac sans effet ni message visible) : le résultat du
        /// dernier objet porté depuis le sac, lu dans la fiche (le message du jeu reste caché derrière elle).
        /// </summary>
        private UiText _bagStatus;
        private SavedCharacter _pointsFor;
        private Image _xpBar;
        private readonly List<UiText> _attributes = new List<UiText>();
        private readonly List<(RectTransform Card, Image Icon, UiText Name, UiText Level)> _professions = new List<(RectTransform, Image, UiText, UiText)>();
        private RectTransform _tip;
        private Image _tipIcon;
        private UiText _tipName, _tipKind, _tipLines, _tipAction;
        private string _tipItem;
        private RectTransform _tipAnchor;

        // Journal (sous-lot V1.6 : deux onglets, suivi d'une quête, récompenses au choix).
        private sealed class QuestBlock
        {
            public RectTransform Block;
            public UiText Name, Step, Progress;
            public Image Bar, Edge;
            public UiButton Track;
            public readonly List<UiButton> Rewards = new List<UiButton>();
            public string Quest;
        }

        private readonly List<QuestBlock> _quests = new List<QuestBlock>();
        private readonly List<UiText> _discoveries = new List<UiText>();
        private UiText _journalEmpty, _discoveriesTitle;
        private UiText _mainTab, _sideTab;
        private QuestCategory _journalTab = QuestCategory.Main;

        // Atelier.
        private readonly List<(RectTransform Card, Image Icon, UiText Name, UiText Kind, UiText Recipe, UiText State, UiButton Craft)> _recipes =
            new List<(RectTransform, Image, UiText, UiText, UiText, UiText, UiButton)>();
        private UiText _craftProfessions;
        private IReadOnlyList<RecipeEntry> _recipeData = new RecipeEntry[0];

        // Revue Codex de la PR #183 : plus de recettes que de cartes (cuisine) : l'atelier se feuillette, huit recettes par page.
        private int _recipeOffset;
        private UiButton _recipesPrevious, _recipesNext;

        // Carte.
        private RawImage _map;
        private RawImage _mapFog;   // sous-lot V2.29 (2) : brouillard des cases jamais vues
        private Texture2D _fogTexture;
        private int _fogCount = -1;
        private ExploredCells _fogCells;

        /// <summary>Relecture de la PR #185 : détruit la texture du brouillard (fin d'une aventure).</summary>
        public void ForgetFog()
        {
            if (_fogTexture != null) UnityEngine.Object.Destroy(_fogTexture);
            _fogTexture = null;
            _fogCells = null;
            _fogCount = -1;
        }
        private RectTransform _mapMarkers;
        private Image _mapYou;
        private readonly List<Image> _markerPool = new List<Image>();
        private readonly List<UiText> _namePool = new List<UiText>();
        private int _markerCount, _nameCount;
        private UiText _legend;

        // Dialogue.
        private readonly RectTransform _dialogue;
        private readonly UiText _npc, _speech;
        private readonly List<UiButton> _answers = new List<UiButton>();
        private readonly UiButton _leave;
        private string _shownDialogue;

        private AdventureBook()
        {
            UiKit.EnsureEvents();
            _canvas = UiKit.CreateCanvas("Écrans de l'aventure", 15);
            Transform root = _canvas.transform;
            _book = UiKit.Fill(UiKit.Node(root, "Livre"));
            _fade = _book.gameObject.AddComponent<CanvasGroup>();
            // Interface V2.1 (remarque du catalogue : « bandes sombres vides de part et d'autre du livre ») : le livre est posé sur une table
            // de cuir qui couvre tout l'écran, assombrie vers les bords, au lieu d'un voile noir qui laissait deux bandes vides.
            RawImage table = UiKit.Raw(_book, "Table", UiV21Art.TableTexture, Color.white);
            UiKit.Fill(table.rectTransform);
            table.raycastTarget = true;
            _table = table;
            RawImage shade = UiKit.Raw(_book, "Pénombre des bords", UiV21Art.VignetteTexture, Color.white);
            UiKit.Fill(shade.rectTransform);
            _panel = UiKit.Node(_book, "Panneau");
            _panel.anchorMin = new Vector2(0.5f, 0.5f);
            _panel.anchorMax = new Vector2(0.5f, 0.5f);
            _panel.pivot = new Vector2(0.5f, 0.5f);
            _panel.sizeDelta = new Vector2(PanelWidth, PanelHeight);
            _panel.anchoredPosition = new Vector2(0f, -10f);
            UiKit.Fill(UiKit.Image(_panel, "Dalle", UiKit.WindowSprite(), Color.white, Image.Type.Sliced).rectTransform);
            // V3.14.3 (essai joué du 10 décembre 2026 : « MATHURIN L'AUBERGISTE » passait sous les onglets) : le titre s'arrête avant le
            // premier onglet (x = 540) et rétrécit pour y tenir.
            _title = Text(_panel, UiFace.Title, 40f, Color.white, TextAnchor.MiddleLeft, 60f, 62f, 468f, 50f, 0f, 0.5f, 3f);
            _title.ShrinksToFit = true;
            _title.Gold();
            _subtitle = Text(_panel, UiFace.Bold, 20f, UiKit.Muted, TextAnchor.MiddleLeft, 62f, 104f, 900f, 22f, 0f, 0.5f, 12f, true);
            _subtitle.ShrinksToFit = true;   // V3.23.24 : la phrase d'un clic perdu tient sur la ligne
            float tx = 540f;
            for (int i = 0; i < Tabs.Length; i++)
            {
                int index = i;
                UiText tab = Text(_panel, UiFace.Bold, HudTextsV21.TabFont, UiKit.Muted, TextAnchor.MiddleLeft, tx, 72f, Tabs[i].Width - 12f, 30f, 0f, 0.5f, 12f, true);
                Image hit = UiKit.Image(tab.Rect, "Zone", null, new Color(1f, 1f, 1f, 0f));
                UiKit.Fill(hit.rectTransform, -6f);
                UiKit.Pointer(hit).Left = () => Tab(index);
                _tabs.Add(tab);
                tx += Tabs[i].Width;
            }
            _close = Text(_panel, UiFace.Bold, 20f, UiKit.Muted, TextAnchor.MiddleRight, 1440f, 106f, 300f, 24f, 1f, 0.5f, 12f, true);
            Image closeHit = UiKit.Image(_close.Rect, "Zone", null, new Color(1f, 1f, 1f, 0f));
            UiKit.Fill(closeHit.rectTransform, -6f);
            UiKit.Pointer(closeHit).Left = () => _request = Request.Close;
            Image rule = UiKit.Image(_panel, "Filet", null, UiKit.Alpha(UiKit.Dawn, 0.55f));
            UiKit.Place(rule.rectTransform, new Vector2(40f, 132f), new Vector2(PanelWidth - 80f, 2f), Vector2.zero);
            BuildMerchant(Page(AdventureScreens.Panel.Merchant));   // sous-lot V1.1 : la boutique (AdventureBook.Merchant.cs)
            BuildGuild(Page(AdventureScreens.Panel.Guild));   // sous-lot V1.7 : le tableau de la guilde (AdventureBook.Guild.cs)
            BuildFeast(Page(AdventureScreens.Panel.Feast));   // sous-lot F4 : l'étal de fête du forain (AdventureBook.Feast.cs)
            BuildHome(Page(AdventureScreens.Panel.Home));   // V2.53.3 : le panneau de la maison (AdventureBook.Home.cs)
            BuildUpgrades(Page(AdventureScreens.Panel.Forge));   // V3.20 : la forge poussée (AdventureBook.Upgrades.cs)
            BuildArena(Page(AdventureScreens.Panel.Arena));   // V3.22 : l'arène du camp (AdventureBook.Arena.cs)

            BuildCharacter(Page(AdventureScreens.Panel.Inventory));
            BuildJournal(Page(AdventureScreens.Panel.Journal));
            BuildCrafting(Page(AdventureScreens.Panel.Crafting));
            BuildMap(Page(AdventureScreens.Panel.Map));
            BuildSkills(Page(AdventureScreens.Panel.Skills));   // sous-lot V1.5
            BuildTroop(Page(AdventureScreens.Panel.Troop));   // V3.23.22 : la troupe (AdventureBook.Troop.cs)
            BuildChronicle(Page(AdventureScreens.Panel.Chronicle));   // V3.24.9 : la chronique du Bourg (AdventureBook.Chronicle.cs)
            BuildTip();

            // Dialogue : en bas de l'écran, hors du panneau.
            _dialogue = UiKit.Node(root, "Dialogue");
            _dialogue.anchorMin = new Vector2(0.5f, 0f);
            _dialogue.anchorMax = new Vector2(0.5f, 0f);
            _dialogue.pivot = new Vector2(0.5f, 0f);
            _dialogue.sizeDelta = new Vector2(1300f, 300f);
            _dialogue.anchoredPosition = new Vector2(0f, 28f);
            UiKit.Fill(UiKit.Image(_dialogue, "Dalle", UiKit.WindowSprite(), Color.white, Image.Type.Sliced).rectTransform);
            _npc = Text(_dialogue, UiFace.Title, 28f, Color.white, TextAnchor.MiddleLeft, 40f, 44f, 900f, 36f, 0f, 0.5f, 2f);
            _npc.Gold();
            _speech = Text(_dialogue, UiFace.Body, 21f, UiKit.Ink, TextAnchor.UpperLeft, 40f, 70f, 1220f, 80f, 0f, 0f);
            _speech.Wrap();
            _leave = UiKit.Button(_dialogue, "Fermer", "bouton_sobre", "", UiFace.Bold, 15f, UiKit.Muted, () => _session?.CloseDialogue());
            UiKit.Place(_leave.Rect, new Vector2(1260f, 24f), new Vector2(220f, 40f), new Vector2(1f, 0f));
            BuildCards(root);   // sous-lot V2.32 : la table des Trois Feux (AdventureBook.Cards.cs)
            UiKit.Show(_canvas, false);
        }

        public static AdventureBook Create() => new AdventureBook();

        /// <summary>V3.23.24 : combien de secondes la phrase d'un clic perdu (autre fenêtre posée sur le jeu) reste écrite.</summary>
        private const float LostNoteSeconds = 8f;

        private string _lostNote;
        private float _lostAt = -99f;

        /// <summary>
        /// V3.23.24 (essai du 19 décembre 2026, 14 h 30 : « Entrer dans la Fosse » cliqué trois fois sans rien) : un appui est parti vers la
        /// fenêtre d'un autre programme, posée sur le jeu (<see cref="WindowsClicks"/>) ; le livre le dit à la place du sous-titre, 8 s.
        /// </summary>
        public void ClickLost(string note)
        {
            if (string.IsNullOrEmpty(note)) return;
            _lostNote = note;
            _lostAt = Time.unscaledTime;
        }

        private static UiText Text(Transform parent, UiFace face, float size, Color color, TextAnchor anchor, float x, float y, float w, float h, float px, float py,
            float spacing = 0f, bool upper = false)
        {
            UiText text = UiText.Create(parent, "Texte", face, size, color, anchor, spacing, upper);
            UiKit.Place(text.Rect, new Vector2(x, y), new Vector2(w, h), new Vector2(px, py));
            return text;
        }

        /// <summary>
        /// Relecture indépendante de la PR #161 : chaque onglet prend la largeur de son texte (police de 21, espacement de 12) au lieu d'une
        /// largeur fixe ; refait seulement quand un libellé change. La place totale est vérifiée par InterfaceV21Tests.
        /// </summary>
        private void LayTabs()
        {
            float tx = HudTextsV21.TabStart;
            for (int i = 0; i < _tabs.Count; i++)
            {
                float w = HudTextsV21.EstimateWidth(_tabs[i].Value, HudTextsV21.TabFont, HudTextsV21.TabSpacing) + 12f;
                UiKit.Place(_tabs[i].Rect, new Vector2(tx, 72f), new Vector2(w, 30f), new Vector2(0f, 0.5f));
                tx += w + HudTextsV21.TabPadding;
            }
        }

        private RectTransform Page(AdventureScreens.Panel panel)
        {
            RectTransform page = UiKit.Fill(UiKit.Node(_panel, panel.ToString()));
            _pages[panel] = page;
            return page;
        }

        private static Cell MakeCell(Transform parent, float x, float y, float size, bool labels)
        {
            var cell = new Cell { Rect = UiKit.Node(parent, "Case") };
            UiKit.Place(cell.Rect, new Vector2(x, y), new Vector2(size, size), Vector2.zero);
            cell.Slab = UiKit.Image(cell.Rect, "Fond", UiKit.Sprite("noeud_fond"), new Color(0.75f, 0.8f, 0.9f, 1f));
            UiKit.Fill(cell.Slab.rectTransform);
            cell.Icon = UiKit.Image(cell.Rect, "Icône", null, Color.white);
            UiKit.Fill(cell.Icon.rectTransform, size * 0.08f);
            cell.Edge = UiKit.Image(cell.Rect, "Bord", UiKit.Sprite("bouton_sobre", 12f), Color.white, Image.Type.Sliced);
            cell.Edge.fillCenter = false;   // relecture : le centre opaque du dessin cachait l'icône
            UiKit.Fill(cell.Edge.rectTransform, -2f);
            cell.Count = UiText.Create(cell.Rect, "Nombre", UiFace.Bold, 17f, Color.white, TextAnchor.LowerRight);
            UiKit.Place(cell.Count.Rect, new Vector2(size - 6f, size - 4f), new Vector2(60f, 22f), new Vector2(1f, 1f));
            if (labels)
            {
                cell.Label = UiText.Create(cell.Rect, "Emplacement", UiFace.Bold, 13f, UiKit.Muted, TextAnchor.MiddleCenter, 12f, true);
                UiKit.Place(cell.Label.Rect, new Vector2(size / 2f, size + 16f), new Vector2(220f, 18f), new Vector2(0.5f, 0.5f));
                cell.Name = UiText.Create(cell.Rect, "Objet", UiFace.Bold, 17f, UiKit.Ink, TextAnchor.MiddleCenter);
                UiKit.Place(cell.Name.Rect, new Vector2(size / 2f, size + 38f), new Vector2(240f, 22f), new Vector2(0.5f, 0.5f));
            }
            return cell;
        }

        // --- Personnage ------------------------------------------------------------------------------------------------------------

        private void BuildCharacter(RectTransform page)
        {
            // Sceau du Bastion au milieu de l'équipement.
            RectTransform emblem = UiKit.Node(page, "Sceau");
            UiKit.Place(emblem, new Vector2(345f, 310f), new Vector2(290f, 320f), new Vector2(0.5f, 0.5f));
            emblem.localScale = new Vector3(0.8f, 0.8f, 1f);
            foreach (string part in new[] { "sceau_fond", "sceau_fissure", "sceau_contour" })
                UiKit.Fill(UiKit.Image(emblem, part, UiKit.Sprite(part), Color.white).rectTransform);
            UiText caption = Text(page, UiFace.Title, 18f, Color.white, TextAnchor.MiddleCenter, 345f, 150f, 300f, 26f, 0.5f, 0.5f, 3f);
            caption.Gold();
            caption.Value = "Sceau du Bastion";
            BuildSlots(page);   // sous-lot V1.2 : les 18 places (AdventureBook.Equipment.cs)

            Text(page, UiFace.Bold, 15f, UiKit.Muted, TextAnchor.MiddleLeft, 60f, 546f, 300f, 20f, 0f, 0.5f, 14f, true).Value = "Statut";   // V2.86 : sous le nom de la place « Mains »
            for (int i = 0; i < 6; i++)
            {
                float x = 60f + (i % 3) * 210f, y = 572f + (i / 3) * 40f;
                UiText label = Text(page, UiFace.Body, 19f, UiKit.Ink, TextAnchor.MiddleLeft, x, y, 150f, 28f, 0f, 0.5f);
                label.Value = new[] { "Force", "Dextérité", "Intelligence", "Vitalité", "Volonté", "Endurance" }[i];
                UiText value = Text(page, UiFace.Number, 26f, Color.white, TextAnchor.MiddleRight, x + 185f, y, 60f, 30f, 1f, 0.5f);
                _attributes.Add(value);
                Image line = UiKit.Image(page, "Filet", null, UiKit.Alpha(UiKit.Muted, 0.2f));
                UiKit.Place(line.rectTransform, new Vector2(x, y + 18f), new Vector2(185f, 1f), Vector2.zero);
            }
            string[] big = { "Points de vie", "Endurance", "Points d'Éclat" };
            var values = new UiText[3];
            for (int i = 0; i < 3; i++)
            {
                float x = 60f + i * 210f;
                Text(page, UiFace.Bold, 13f, UiKit.Muted, TextAnchor.MiddleLeft, x, 676f, 200f, 18f, 0f, 0.5f, 12f, true).Value = big[i];
                values[i] = Text(page, UiFace.Number, 34f, i == 2 ? UiKit.Dawn : Color.white, TextAnchor.MiddleLeft, x, 710f, 200f, 40f, 0f, 0.5f);
            }
            (_health, _endurance, _points) = (values[0], values[1], values[2]);

            _bagTitle = Text(page, UiFace.Bold, 15f, UiKit.Muted, TextAnchor.MiddleLeft, 730f, 168f, 400f, 20f, 0f, 0.5f, 14f, true);
            BuildPurse(page);   // sous-lot V1.1 : la bourse à droite du sac
            for (int i = 0; i < 24; i++)
            {
                int place = i;
                Cell cell = MakeCell(page, 730f + (i % 8) * 90f, 192f + (i / 8) * 90f, 82f, false);
                UiPointer pointer = UiKit.Pointer(cell.Slab);
                // Sous-lot V1.2 : la case montre une place selon le filtre. Relecture de la PR #75 : la place est recalculée au clic (le sac a
                // pu changer depuis le dernier rafraîchissement : un objet porté, rangé ou vendu).
                pointer.Left = () => UseBag(CurrentBagPlace(place));
                pointer.Enter = () =>
                {
                    int real = BagPlace(place);
                    ShowTip(_session != null && real >= 0 && real < _session.World.Inventory.Stacks.Count ? _session.World.Inventory.Stacks[real].Item : null, cell.Rect, false,
                        null, real);   // sous-lot V1.3 : la place, pour l'instance et ses propriétés tirées
                };
                pointer.Exit = () => HideTip(cell.Rect);
                _bag.Add(cell);
            }
            BuildBagTools(page, 460f);   // sous-lot V1.2 : filtres et rangement
            BuildBagSlots(page);   // V3.17 : places de sacs et pages de l'inventaire agrandi (AdventureBook.Collections.cs)
            Text(page, UiFace.Bold, 15f, UiKit.Muted, TextAnchor.MiddleLeft, 730f, 506f, 300f, 20f, 0f, 0.5f, 14f, true).Value = "Expérience";
            _xpValue = Text(page, UiFace.Bold, 17f, UiKit.Ink, TextAnchor.MiddleRight, 1442f, 506f, 300f, 22f, 1f, 0.5f, 6f);
            Image track = UiKit.Image(page, "Fond de l'expérience", UiKit.Sprite("cible_remplissage"), new Color(0.06f, 0.08f, 0.11f, 1f));
            UiKit.Place(track.rectTransform, new Vector2(730f, 522f), new Vector2(712f, 14f), Vector2.zero);
            _xpBar = UiKit.Image(page, "Expérience", UiKit.Sprite("cible_remplissage"), UiKit.Rose, Image.Type.Filled);
            UiKit.Place(_xpBar.rectTransform, new Vector2(730f, 522f), new Vector2(712f, 14f), Vector2.zero);
            _xpBar.fillMethod = Image.FillMethod.Horizontal;
            _xpNote = Text(page, UiFace.Body, 16f, UiKit.Muted, TextAnchor.MiddleLeft, 730f, 552f, 712f, 22f, 0f, 0.5f);
            _bagStatus = Text(page, UiFace.Bold, 15f, UiKit.Dawn, TextAnchor.MiddleLeft, 730f, 576f, 712f, 20f, 0f, 0.5f);   // V3.13

            Text(page, UiFace.Bold, 15f, UiKit.Muted, TextAnchor.MiddleLeft, 730f, 600f, 300f, 20f, 0f, 0.5f, 14f, true).Value = "Métiers";
            for (int i = 0; i < 3; i++)
            {
                RectTransform card = UiKit.Node(page, "Métier");
                UiKit.Place(card, new Vector2(730f + i * 240f, 622f), new Vector2(228f, 66f), Vector2.zero);
                UiKit.Fill(UiKit.Image(card, "Fond", UiKit.Sprite("bouton_sobre", 12f), Color.white, Image.Type.Sliced).rectTransform);
                Image edge = UiKit.Image(card, "Liseré", null, UiKit.Dawn);
                UiKit.Place(edge.rectTransform, new Vector2(4f, 6f), new Vector2(3f, 54f), Vector2.zero);
                Image icon = UiKit.Image(card, "Icône", null, Color.white);
                UiKit.Place(icon.rectTransform, new Vector2(16f, 9f), new Vector2(48f, 48f), Vector2.zero);
                UiText name = Text(card, UiFace.Bold, 18f, UiKit.Ink, TextAnchor.MiddleLeft, 74f, 24f, 150f, 24f, 0f, 0.5f);
                UiText level = Text(card, UiFace.Bold, 13f, UiKit.Muted, TextAnchor.MiddleLeft, 74f, 46f, 150f, 18f, 0f, 0.5f, 10f, true);
                _professions.Add((card, icon, name, level));
            }
            // V2.78 (essai joué du 30 novembre 2026, point 15) : deux lignes courtes, dans la largeur du panneau.
            Text(page, UiFace.Body, 14f, UiKit.Muted, TextAnchor.MiddleLeft, 730f, 708f, 712f, 44f, 0f, 0.5f).Value =
                "Sac : clic pour porter ou consommer · objet porté : clic pour le retirer · hors combat, effet à ta prochaine halte\n"
                + "Anneau, relique : clic droit pour l'échanger · survol : comparaison (vert : mieux, rouge : moins bien)";
        }

        private void UseBag(int place)
        {
            if (_session == null || place < 0 || place >= _session.World.Inventory.Stacks.Count) return;
            ItemDefinition item = _session.Item(_session.World.Inventory.Stacks[place].Item);
            if (item.Type == ItemType.Equipment)
            {
                // V3.13 (défaut 3 de l'essai joué du 9 décembre 2026, soir) : le résultat se lit dans la fiche, et dans le journal du jeu.
                InventoryRefusal refusal = _session.Equip(place);
                string said = _session.Text(refusal == InventoryRefusal.None ? "text.ui.equipped" : "text.ui.inventory." + refusal.ToString().ToLowerInvariant());
                if (_bagStatus != null) _bagStatus.Value = item.Name + " : " + said;
                // V3.14 (essai joué du 10 décembre 2026) : en plein combat, le journal dit qui le tient (ennemi, état, écart).
                Debug.Log("Sac : porter " + item.Id + " (place " + place + ") : " + refusal
                    + (refusal == InventoryRefusal.InCombat ? " : " + (_session.World.GearCombatHolder ?? "plus personne") : string.Empty));
            }
            else if (item.Type == ItemType.Boon) _session.UseBoon(place);   // sous-lot V1.8c : plat, élixir, huile ou pierre d'arme
            else if (_session.IsBag(item.Id)) UseBagItem(place, item.Id);   // V3.17 : un sac se porte (ses places s'ajoutent), ou en remplace un
            else if (_session.IsBook(item.Id)) _session.ReadBook(item.Id);   // V3.17 : un livre se lit et rejoint la bibliothèque
        }

        private void RefreshCharacter(AdventureSession a)
        {
            WorldSession w = a.World;
            CharacterBuild build = w.Build;
            Attributes at = build.Attributes;
            int[] numbers = { at.Force, at.Dexterite, at.Intelligence, at.Vitalite, at.Volonte, at.Endurance };
            for (int i = 0; i < 6; i++) _attributes[i].Value = numbers[i].ToString();
            (long health, long endurance) = a.Maxima;
            _health.Value = health.ToString();
            _endurance.Value = endurance.ToString();
            // Points d'Éclat à placer : recalculés quand le personnage change (le validateur ne tourne pas à chaque image).
            if (!ReferenceEquals(_pointsFor, w.Character))
            {
                _pointsFor = w.Character;
                try
                {
                    _points.Value = a.CreateTalentEditor().PointsRemaining.ToString();
                }
                catch (System.ArgumentException)
                {
                    _points.Value = "–";
                }
            }
            foreach (KeyValuePair<string, Cell> entry in _slots)
            {
                Cell cell = entry.Value;
                cell.Label.Value = a.Text("text.ui.slot." + entry.Key);
                bool worn = w.Inventory.Equipped.TryGetValue(entry.Key, out string id);
                ItemDefinition item = worn ? a.Item(id) : null;
                cell.Icon.sprite = item != null ? UiKit.ItemIcon(item.Id, item.Icon) : null;
                UiKit.Show(cell.Icon, cell.Icon.sprite != null);
                cell.Name.Value = item != null ? item.Name : a.Text("text.ui.empty_slot");
                cell.Name.Color = item != null ? RarityColor(item.Rarity) : UiKit.Muted;
                cell.Edge.color = item != null ? RarityColor(item.Rarity) : UiKit.Alpha(Color.white, 0.5f);
                // Sous-lot V1.4 : une pièce usée à zéro ne donne plus ses bonus : bord rouge et icône éteinte, jusqu'à la réparation.
                ItemStack instance = worn ? w.Inventory.WornInstanceAt(entry.Key) : null;
                bool wornOut = instance != null && w.Inventory.Catalog.IsWornOut(instance);
                if (wornOut) cell.Edge.color = UiKit.Danger;
                cell.Icon.color = wornOut ? new Color(0.55f, 0.4f, 0.4f) : Color.white;
                cell.Count.Value = "";
            }
            IReadOnlyList<ItemStack> stacks = w.Inventory.Stacks;
            _bagTitle.Value = $"Sac · {stacks.Count} / {w.Inventory.Capacity}";   // V3.17 : avec les places des sacs portés
            RefreshPurse(a);
            RefreshBagTools(a);   // sous-lot V1.2 : filtre du sac
            RefreshBagSlots(a);   // V3.17 : sacs portés, pages de l'inventaire
            for (int c = 0; c < _bag.Count; c++)
            {
                Cell cell = _bag[c];
                int i = BagPlace(c);
                bool used = i >= 0 && i < stacks.Count && i < w.Inventory.Capacity;
                UiKit.Show(cell.Rect, BagOffset + c < w.Inventory.Capacity);   // V3.17 : 24 cases par page
                ItemDefinition item = used ? a.Item(stacks[i].Item) : null;
                // Pâtisseries de Firmin : l'icône du niveau de réussite de la pièce (sa qualité et sa marque).
                cell.Icon.sprite = item != null ? UiKit.ItemIcon(item.Id, FirminPastries.Icon(item.Id, item.Icon, stacks[i].Quality, stacks[i].SignedBy != null)) : null;
                UiKit.Show(cell.Icon, cell.Icon.sprite != null);
                cell.Count.Value = used && stacks[i].Count > 1 ? stacks[i].Count.ToString() : "";
                bool wearable = item != null && item.Type == ItemType.Equipment;
                cell.Edge.color = item == null ? UiKit.Alpha(Color.white, 0.35f) : wearable ? RarityColor(item.Rarity) : UiKit.Alpha(Color.white, 0.6f);
                cell.Icon.color = item != null && wearable && w.Level < item.RequiredLevel ? new Color(0.55f, 0.45f, 0.45f) : Color.white;
            }
            long xp = w.Character.Xp;
            (long from, long? to) = a.LevelXp;
            _xpValue.Value = to is long next ? $"{xp} / {next}" : xp.ToString();
            _xpBar.fillAmount = to is long top && top > from ? Mathf.Clamp01((xp - from) / (float)(top - from)) : 1f;
            _xpNote.Value = w.Level > w.EnteredLevel ? $"Niveau {w.Level} à ta prochaine halte (en combat : niveau {w.EnteredLevel})."
                : to != null ? $"Niveau {w.Level} · niveau {w.Level + 1} à {to} points d'expérience." : $"Niveau {w.Level} (maximal).";
            IReadOnlyList<(string Name, int Level, long Xp)> jobs = a.Professions();
            for (int i = 0; i < _professions.Count; i++)
            {
                bool used = i < jobs.Count;
                UiKit.Show(_professions[i].Card, used);
                if (!used) continue;
                _professions[i].Name.Value = jobs[i].Name;
                _professions[i].Level.Value = $"Niveau {jobs[i].Level} · {jobs[i].Xp} pts";
                _professions[i].Icon.sprite = UiKit.Icon(ProfessionIcon(jobs[i].Name));
            }
            RefreshTip(a);
        }

        private static string ProfessionIcon(string name)
        {
            string n = (name ?? "").ToLowerInvariant();
            if (n.Contains("forge")) return "marteau_du_carrier";
            if (n.Contains("herb")) return "herbe_de_l_aube";
            if (n.Contains("extract") || n.Contains("min")) return "minerai_de_fer";
            return "coffre";
        }

        public static Color RarityColor(ItemRarity rarity)
        {
            switch (rarity)
            {
                case ItemRarity.Rare: return new Color(0.56f, 0.76f, 1f);
                case ItemRarity.VeryRare: return UiKit.Dawn;
                case ItemRarity.Epic: return new Color(0.89f, 0.71f, 1f);
                case ItemRarity.Legendary: return new Color(1f, 0.62f, 0.36f);
                default: return new Color(0.78f, 0.82f, 0.87f);
            }
        }

        private static string RarityName(ItemRarity rarity)
        {
            switch (rarity)
            {
                case ItemRarity.Rare: return "rare";
                case ItemRarity.VeryRare: return "très rare";
                case ItemRarity.Epic: return "épique";
                case ItemRarity.Legendary: return "légendaire";
                default: return "commun";
            }
        }

        private static string ShortId(string id) => string.IsNullOrEmpty(id) ? id : id.Substring(id.LastIndexOf('.') + 1);

        // --- Fiche d'un objet ------------------------------------------------------------------------------------------------------

        private void BuildTip()
        {
            _tip = UiKit.Node(_panel, "Fiche de l'objet");
            UiKit.Place(_tip, Vector2.zero, new Vector2(TipWidth, 210f), Vector2.zero);
            UiKit.Fill(UiKit.Image(_tip, "Dalle", UiKit.Sprite("dalle", 40f), Color.white, Image.Type.Sliced).rectTransform);
            _tipIcon = UiKit.Image(_tip, "Icône", null, Color.white);
            UiKit.Place(_tipIcon.rectTransform, new Vector2(22f, 22f), new Vector2(56f, 56f), Vector2.zero);
            _tipName = Text(_tip, UiFace.Title, 20f, Color.white, TextAnchor.MiddleLeft, 90f, 36f, 270f, 26f, 0f, 0.5f, 2f);
            _tipKind = Text(_tip, UiFace.Bold, 13f, UiKit.Muted, TextAnchor.MiddleLeft, 90f, 62f, 270f, 18f, 0f, 0.5f, 10f, true);
            _tipLines = Text(_tip, UiFace.Body, 17f, UiKit.Ink, TextAnchor.UpperLeft, 24f, 92f, 330f, 80f, 0f, 0f);
            _tipLines.Wrap();
            _tipAction = Text(_tip, UiFace.Bold, 14f, UiKit.Teal, TextAnchor.MiddleLeft, 24f, 186f, 330f, 20f, 0f, 0.5f, 8f, true);
            BuildCompare();   // sous-lot V1.2 : comparaison
            UiKit.Show(_tip, false);
        }

        /// <summary>Sous-lot V1.2 : fiche élargie pour la comparaison.</summary>
        private const float TipWidth = 470f;

        private void ShowTip(string item, RectTransform anchor, bool worn, string wornPlace = null, int bagPlace = -1)
        {
            _tipItem = item;
            _tipAnchor = anchor;
            _tipWorn = worn;
            _tipPlace = worn ? wornPlace : null;
            _tipBag = worn ? -1 : bagPlace;
            if (_session != null) RefreshTip(_session);
        }

        private bool _tipWorn;
        private string _tipPlace;

        /// <summary>Sous-lot V1.3 : place du sac de l'objet survolé (−1 : porté, offre ou rachat), pour comparer l'instance elle-même.</summary>
        private int _tipBag = -1;

        private void HideTip(RectTransform anchor)
        {
            if (_tipAnchor != anchor) return;
            _tipItem = null;
            _tipAnchor = null;
            UiKit.Show(_tip, false);
        }

        private void RefreshTip(AdventureSession a)
        {
            if (_tipItem == null || _tipAnchor == null)
            {
                UiKit.Show(_tip, false);
                return;
            }
            ItemDefinition item = a.Item(_tipItem);
            UiKit.Show(_tip, true);
            _tip.SetAsLastSibling();
            _tipIcon.sprite = UiKit.ItemIcon(item.Id, item.Icon);
            _tipName.Value = item.Name;
            _tipName.Color = RarityColor(item.Rarity);
            string kind = item.Type == ItemType.Equipment ? a.Text("text.ui.slot." + item.Slot) : item.Heal > 0 ? "Soin"
                : item.Boon == BoonKind.Meal ? "Plat" : item.Boon == BoonKind.Elixir ? "Élixir" : item.Boon == BoonKind.Weapon ? "Huile ou pierre d'arme" : "Matériau";
            _tipKind.Value = kind + " · " + RarityName(item.Rarity);
            var lines = new List<string>();
            // Sous-lot V1.2 : un équipement montre sa comparaison avec ce qui est porté à sa place (vert ou rouge, avec les chiffres).
            float compared = RefreshCompare(a, item.Type == ItemType.Equipment ? item.Id : null, _tipPlace, _tipBag, 92f);
            GearBonus b = compared >= 0f ? GearBonus.None : item.Bonus;
            void Add(int value, string label)
            {
                if (value != 0) lines.Add((value > 0 ? "+" : "") + value + " " + label);
            }
            Add(b.PhysicalPower, "puissance physique");
            Add(b.AgilePower, "puissance agile");
            Add(b.MagicPower, "puissance magique");
            Add(b.Armor, "armure");
            Add(b.MagicResistance, "résistance magique");
            Add(b.MaxHealth, "PV maximaux");
            Add(b.MaxEndurance, "endurance maximale");
            Add(b.StatusResistance, "résistance aux altérations");
            if (item.Heal > 0) lines.Add($"Rend {item.Heal} PV (P en combat)");
            if (item.Type == ItemType.Boon) lines.Add($"Bonus pendant {a.World.Inventory.Catalog.BoonTicks(item) / BoonKinds.TicksPerMinute} minutes de jeu");
            if (item.Type == ItemType.Material && a.MaterialUse(item.Id) is string use) lines.Add(use);   // V2.99 (défaut 26) : à quoi sert-il ?
            _tipLines.Value = string.Join("\n", lines);
            _tipLines.Color = item.Type == ItemType.Equipment && a.World.Level < item.RequiredLevel ? UiKit.Endurance : UiKit.Ink;
            _tipAction.Value = item.Type == ItemType.Boon ? "Clic : consommer" : item.Type != ItemType.Equipment ? "" : _tipWorn ? "Clic : retirer" : "Clic : porter";
            float height = compared >= 0f ? 92f + compared + 44f : 210f;
            UiKit.Place(_tipAction.Rect, new Vector2(24f, height - 24f), new Vector2(TipWidth - 48f, 20f), new Vector2(0f, 0.5f));
            // À droite de la case, ou à sa gauche près du bord du panneau.
            Vector2 p = _tipAnchor.anchoredPosition;   // coin haut gauche de la case (origine en haut à gauche du panneau)
            float x = p.x + _tipAnchor.sizeDelta.x + 12f;
            if (x + TipWidth > PanelWidth - 20f) x = p.x - TipWidth - 12f;
            float y = Mathf.Min(-p.y, PanelHeight - height - 20f);
            UiKit.Place(_tip, new Vector2(x, y), new Vector2(TipWidth, height), Vector2.zero);
        }

        // --- Journal ---------------------------------------------------------------------------------------------------------------

        private void BuildJournal(RectTransform page)
        {
            // Sous-lot V1.6 : deux onglets, principales et secondaires (clic ou toucher ; aucune touche de plus que J).
            BuildFishingJournal(page);   // V3.23 : carnet de pêche (AdventureBook.Fishing.cs)
            _mainTab = JournalTab(page, 60f, QuestCategory.Main);
            _sideTab = JournalTab(page, 260f, QuestCategory.Side);
            _journalEmpty = Text(page, UiFace.Body, 19f, UiKit.Muted, TextAnchor.UpperLeft, 60f, 196f, 800f, 60f, 0f, 0f);
            _journalEmpty.Wrap();
            for (int i = 0; i < 6; i++)
            {
                var q = new QuestBlock();
                RectTransform block = UiKit.Node(page, "Quête");
                UiKit.Place(block, new Vector2(60f, 196f + i * 108f), new Vector2(840f, 100f), Vector2.zero);
                Image edge = UiKit.Image(block, "Liseré", null, UiKit.Alpha(UiKit.Dawn, 0.8f));
                UiKit.Place(edge.rectTransform, new Vector2(0f, 4f), new Vector2(3f, 86f), Vector2.zero);
                UiText name = Text(block, UiFace.Title, 22f, Color.white, TextAnchor.MiddleLeft, 18f, 16f, 800f, 28f, 0f, 0.5f, 2f);
                name.Gold();
                UiText step = Text(block, UiFace.Body, 18f, UiKit.Ink, TextAnchor.UpperLeft, 18f, 34f, 640f, 48f, 0f, 0f);
                step.Wrap();
                Image track = UiKit.Image(block, "Fond", UiKit.Sprite("cible_remplissage"), new Color(0.06f, 0.08f, 0.11f, 1f));
                UiKit.Place(track.rectTransform, new Vector2(680f, 44f), new Vector2(150f, 10f), Vector2.zero);
                Image bar = UiKit.Image(block, "Avancée", UiKit.Sprite("cible_remplissage"), UiKit.Teal, Image.Type.Filled);
                UiKit.Place(bar.rectTransform, new Vector2(680f, 44f), new Vector2(150f, 10f), Vector2.zero);
                bar.fillMethod = Image.FillMethod.Horizontal;
                UiText progress = Text(block, UiFace.Bold, 17f, UiKit.Dawn, TextAnchor.MiddleRight, 830f, 28f, 120f, 22f, 1f, 0.5f);
                // Suivre cette quête (son objectif sur la carte).
                UiButton follow = UiKit.Button(block, "Suivre", "bouton_sobre", "", UiFace.Bold, 14f, UiKit.Muted, () => FollowQuest(q));
                UiKit.Place(follow.Rect, new Vector2(830f, 92f), new Vector2(130f, 32f), new Vector2(1f, 1f));
                // Récompenses au choix : un bouton par objet proposé (au plus trois).
                for (int r = 0; r < 3; r++)
                {
                    int reward = r;
                    UiButton pick = UiKit.Button(block, "Récompense", "bouton", "", UiFace.Bold, 14f, new Color(0.1f, 0.05f, 0.02f), () => PickReward(q, reward));
                    UiKit.Place(pick.Rect, new Vector2(18f + r * 214f, 96f), new Vector2(206f, 34f), new Vector2(0f, 1f));
                    q.Rewards.Add(pick);
                }
                q.Block = block;
                q.Edge = edge;
                q.Name = name;
                q.Step = step;
                q.Bar = bar;
                q.Progress = progress;
                q.Track = follow;
                _quests.Add(q);
            }
            BuildDiscoveries(page);   // V3.23.4 : colonne « Découvertes » à hauteur mesurée, par pages (AdventureBook.Discoveries.cs)
            BuildCard(page);   // sous-lot V1.7 : troisième onglet, la carte d'aventurier (AdventureBook.Guild.cs)
            BuildCollections(page);   // V3.17 : quatrième onglet, les collections (AdventureBook.Collections.cs)
        }

        private UiText JournalTab(RectTransform page, float x, QuestCategory category)
        {
            UiText tab = Text(page, UiFace.Bold, 16f, UiKit.Muted, TextAnchor.MiddleLeft, x, 168f, 190f, 24f, 0f, 0.5f, 14f, true);
            Image hit = UiKit.Image(tab.Rect, "Zone", null, new Color(1f, 1f, 1f, 0f));
            UiKit.Fill(hit.rectTransform, -6f);
            UiKit.Pointer(hit).Left = () =>
            {
                _journalTab = category;
                _cardShown = false;   // sous-lot V1.7 : on quitte la carte d'aventurier
                _collectionsShown = false;   // V3.17 : et les collections
            };
            return tab;
        }

        private void FollowQuest(QuestBlock q)
        {
            if (_session == null || q.Quest == null) return;
            // Une quête déjà suivie ne l'est plus (la carte montre alors la première principale en cours).
            bool tracked = _session.World.Narrative != null && _session.World.Narrative.Tracked == q.Quest;
            _session.Track(tracked ? null : q.Quest);
        }

        private void PickReward(QuestBlock q, int index)
        {
            if (_session != null && q.Quest != null) _session.ChooseReward(q.Quest, index);
        }

        private void RefreshJournal(AdventureSession a)
        {
            // Relecture de la PR #76 : un repère sur l'onglet où une quête attend le choix de sa récompense (visible depuis l'autre onglet).
            _mainTab.Value = a.Text("text.ui.journal.main") + (a.RewardWaiting(QuestCategory.Main) ? " •" : "");
            _sideTab.Value = a.Text("text.ui.journal.side") + (a.RewardWaiting(QuestCategory.Side) ? " •" : "");
            _mainTab.Color = _journalTab == QuestCategory.Main && !_cardShown && !_collectionsShown ? UiKit.Dawn : UiKit.Muted;
            _sideTab.Color = _journalTab == QuestCategory.Side && !_cardShown && !_collectionsShown ? UiKit.Dawn : UiKit.Muted;
            RefreshFishingJournal(a);   // V3.23 : carnet de pêche
            // Sous-lot V1.7 : l'onglet « Carte d'aventurier » remplace les quêtes et les découvertes. V3.17 : l'onglet « Collections » aussi.
            RefreshCard(a);
            RefreshCollections(a);
            if (_cardShown || _collectionsShown)
            {
                _journalEmpty.Value = "";
                foreach (QuestBlock hidden in _quests) UiKit.Show(hidden.Block, false);
                HideDiscoveries();
                return;
            }
            IReadOnlyList<JournalEntry> quests = a.Journal(_journalTab);
            float top = 196f;   // V3.07 : chaque quête prend la place de son texte (JournalLayout)
            _journalEmpty.Value = quests.Count > 0 ? "" : a.Journal().Count == 0 ? a.Text("text.ui.journal_empty") : a.Text("text.ui.journal.empty_tab");
            for (int i = 0; i < _quests.Count; i++)
            {
                QuestBlock block = _quests[i];
                bool used = i < quests.Count;
                UiKit.Show(block.Block, used);
                if (!used) continue;
                JournalEntry q = quests[i];
                block.Quest = q.Id;
                block.Name.Value = q.Name + (q.Done ? " · " + a.Text(q.Skipped ? "text.ui.quest_skipped_mark" : "text.ui.quest_done_mark") : "");
                // V3.11 (essai joué du 9 décembre 2026, défaut 7) : ce qu'il faut réunir pour l'étape, compté dans le sac.
                string needs = q.Done ? null : a.StepNeeds(q.Id);
                block.Step.Value = (q.Step ?? "") + (needs != null ? "\n" + a.Text("text.ui.journal.needs") + " " + needs : "");
                // V3.07 (aperçu du jeu construit du 8 décembre 2026 : le texte de l'étape de la porte, sur cinq lignes, passait sous le titre
                // de la quête suivante) : la quête grandit avec son texte, les suivantes descendent d'autant.
                float extra = (float)JournalLayout.StepHeight(block.Step.Value) - (float)JournalLayout.MinStepHeight;
                UiKit.Place(block.Block, new Vector2(60f, top), new Vector2(840f, 100f + extra), Vector2.zero);
                UiKit.Place(block.Edge.rectTransform, new Vector2(0f, 4f), new Vector2(3f, 86f + extra), Vector2.zero);
                UiKit.Place(block.Step.Rect, new Vector2(18f, 34f), new Vector2(640f, 48f + extra), Vector2.zero);
                for (int r = 0; r < block.Rewards.Count; r++)
                    UiKit.Place(block.Rewards[r].Rect, new Vector2(18f + r * 214f, 96f + extra), new Vector2(206f, 34f), new Vector2(0f, 1f));
                top += 108f + extra;
                block.Progress.Value = q.Progress ?? (q.Done ? "fait" : "");
                block.Bar.fillAmount = q.Done ? 1f : HudView.Progress(q.Progress);
                UiKit.Show(block.Bar, q.Progress != null || q.Done);
                UiKit.Show(block.Track.Rect, !q.Done);
                block.Track.Text.Value = a.Text(q.Tracked ? "text.ui.journal.tracked" : "text.ui.journal.track");
                block.Track.Text.Color = q.Tracked ? UiKit.Dawn : UiKit.Muted;
                for (int r = 0; r < block.Rewards.Count; r++)
                {
                    bool offered = r < q.RewardChoices.Count;
                    UiKit.Show(block.Rewards[r].Rect, offered);
                    if (offered) block.Rewards[r].Text.Value = q.RewardChoices[r];
                }
            }
            RefreshDiscoveries(a);   // V3.23.4
        }

        // --- Atelier ---------------------------------------------------------------------------------------------------------------

        private void BuildCrafting(RectTransform page)
        {
            for (int i = 0; i < 8; i++)
            {
                int index = i;
                RectTransform card = UiKit.Node(page, "Recette");
                UiKit.Place(card, new Vector2(60f + (i % 2) * 700f, 160f + (i / 2) * 160f), new Vector2(680f, 148f), Vector2.zero);
                UiKit.Fill(UiKit.Image(card, "Fond", UiKit.Sprite("bouton_sobre", 12f), Color.white, Image.Type.Sliced).rectTransform);
                Image icon = UiKit.Image(card, "Icône", null, Color.white);
                UiKit.Place(icon.rectTransform, new Vector2(18f, 18f), new Vector2(64f, 64f), Vector2.zero);
                UiText name = Text(card, UiFace.Title, 21f, Color.white, TextAnchor.MiddleLeft, 98f, 30f, 560f, 26f, 0f, 0.5f, 2f);
                name.Gold();
                UiText kind = Text(card, UiFace.Bold, 13f, UiKit.Muted, TextAnchor.MiddleLeft, 98f, 56f, 560f, 18f, 0f, 0.5f, 10f, true);
                UiText recipe = Text(card, UiFace.Body, 17f, UiKit.Ink, TextAnchor.UpperLeft, 98f, 68f, 380f, 44f, 0f, 0f);
                recipe.Wrap();
                // V2.86 (essai du 1er décembre 2026 : « Pas ici : approche-toi de l'atelier… » sortait de la carte et passait sous « Fabriquer ») :
                // l'état tient sur deux lignes, à gauche du bouton.
                UiText state = Text(card, UiFace.Body, 13f, UiKit.Teal, TextAnchor.UpperLeft, 98f, 112f, 380f, 34f, 0f, 0f);
                state.Wrap();
                state.ShrinksToFit = true;   // V2.99 (défaut 27) : refus et risque d'échec ensemble
                UiButton craft = UiKit.Button(card, "Fabriquer", "bouton", "", UiFace.Bold, 16f, new Color(0.1f, 0.05f, 0.02f), () => Craft(index));
                UiKit.Place(craft.Rect, new Vector2(660f, 132f), new Vector2(170f, 42f), new Vector2(1f, 1f));
                _recipes.Add((card, icon, name, kind, recipe, state, craft));
            }
            _craftProfessions = Text(page, UiFace.Bold, 15f, UiKit.Muted, TextAnchor.MiddleLeft, 220f, 812f, 1180f, 40f, 0f, 0.5f, 6f);
            _craftProfessions.Wrap();   // essai joué en direct : huit métiers dépassaient le panneau ; deux lignes au besoin   // V2.78 : dans le panneau (point 14)
            _recipesPrevious = UiKit.Button(page, "Précédentes", "bouton_sobre", "‹", UiFace.Bold, 22f, UiKit.Ink, () => TurnRecipes(-1));
            UiKit.Place(_recipesPrevious.Rect, new Vector2(60f, 815f), new Vector2(70f, 42f), Vector2.zero);   // revue Codex de la PR #183 (2e tour) : à gauche, loin du bouton « Réparer » (x 1140 à 1440)
            _recipesNext = UiKit.Button(page, "Suivantes", "bouton_sobre", "›", UiFace.Bold, 22f, UiKit.Ink, () => TurnRecipes(1));
            UiKit.Place(_recipesNext.Rect, new Vector2(140f, 815f), new Vector2(70f, 42f), Vector2.zero);
            BuildForge(page);   // sous-lot V1.4 : le petit jeu de forge et la réparation (AdventureBook.Forge.cs)
            BuildCraftForgeButton(page);   // V3.20 : l'entrée de la forge poussée (AdventureBook.Upgrades.cs)
        }

        private void TurnRecipes(int step)
        {
            int next = _recipeOffset + step * _recipes.Count;
            if (next < 0 || next >= _recipeData.Count) return;
            _recipeOffset = next;
            if (_session != null) RefreshCrafting(_session);
        }

        private void Craft(int index)
        {
            index += _recipeOffset;
            if (_session == null || index >= _recipeData.Count) return;
            // Sous-lot V1.4 : une recette à qualité se forge par le petit jeu (trois frappes) ; les autres se fabriquent tout de suite.
            if (_recipeData[index].Quality) OpenForge(_recipeData[index].Id);
            else _session.Craft(_recipeData[index].Id);
        }

        private void RefreshCrafting(AdventureSession a)
        {
            _recipeData = a.Recipes();
            if (_recipeOffset >= _recipeData.Count) _recipeOffset = 0;
            _recipesPrevious.Enable(_recipeOffset > 0);
            _recipesNext.Enable(_recipeOffset + _recipes.Count < _recipeData.Count);
            for (int i = 0; i < _recipes.Count; i++)
            {
                bool used = _recipeOffset + i < _recipeData.Count;
                UiKit.Show(_recipes[i].Card, used);
                if (!used) continue;
                RecipeEntry r = _recipeData[_recipeOffset + i];
                bool possible = r.Refusal == CraftRefusal.None;
                var card = _recipes[i];
                card.Name.Value = r.Name;
                card.Kind.Value = r.Profession + " · " + string.Format(a.Text("text.ui.level_required"), r.RequiredLevel);
                card.Recipe.Value = r.Inputs + "  »  " + r.Output;
                // Sous-lot V1.4 : au-dessus de son niveau, la recette peut rater ; le risque se dit avant. V2.99 (défaut 27) : aussi quand il manque
                // des matériaux (AdventureSession.RecipeState).
                card.State.Value = a.RecipeState(r);
                card.State.Color = possible ? (r.LevelGap > 0 ? UiKit.Dawn : UiKit.Teal) : UiKit.Endurance;
                card.Craft.Text.Value = a.Text("text.ui.craft");
                card.Craft.Enable(possible);
                // V3.14.5 (essai complet, défaut 13) : l'icône du produit (pack d'icônes, sinon celle du jeu), puis celle du métier.
                Sprite product = r.OutputItem.Length > 0 ? UiKit.ItemIcon(r.OutputItem, r.OutputIcon) : null;
                card.Icon.sprite = product != null ? product : UiKit.Icon(ProfessionIcon(r.Profession));
            }
            _craftProfessions.Value = a.Text("text.ui.title.professions") + " : "
                + string.Join("  ·  ", a.Professions().Select(p => $"{p.Name} niv. {p.Level}"));
        }

        // --- Carte -----------------------------------------------------------------------------------------------------------------

        private const float MapX = 40f, MapY = 156f, MapW = 1420f, MapH = 640f;

        private const string MapLegend = "Flèche : toi  ·  losange : ennemi en vue  ·  rond blanc : PNJ  ·  turquoise : point sûr  ·  or : atelier  ·  vert : récolte  ·  "
            + "losange doré : objectif  ·  molette : zoom";

        private const string MapPainting = "  ·  la carte se dessine…", MapUnavailable = "  ·  carte indisponible (voir le journal)";

        private void BuildMap(RectTransform page)
        {
            RectTransform area = UiKit.Node(page, "Carte");
            UiKit.Place(area, new Vector2(MapX, MapY), new Vector2(MapW, MapH), Vector2.zero);
            area.gameObject.AddComponent<RectMask2D>();   // V2.99 (défaut 23) : grossie, la carte reste dans son cadre
            _map = UiKit.Raw(area, "Carte peinte", null, Color.white);
            _mapFog = UiKit.Raw(area, "Brouillard", null, Color.white);
            _mapMarkers = UiKit.Node(area, "Repères");
            UiKit.Place(_mapMarkers, Vector2.zero, new Vector2(MapW, MapH), Vector2.zero);
            _mapYou = UiKit.Image(area, "Toi", UiKit.Sprite("repere_joueur"), Color.white);
            _legend = Text(page, UiFace.Body, 16f, UiKit.Muted, TextAnchor.MiddleCenter, PanelWidth / 2f, 830f, 1400f, 22f, 0.5f, 0.5f);
            BuildTravel(page);   // sous-lot V1.1 : voyage rapide (AdventureBook.Travel.cs)
            BuildExplorer(page);   // V3.19 : carnet de l'explorateur (AdventureBook.Explorer.cs)
            BuildAlbum(page);   // V3.24.3 : album des cartes postales (AdventureBook.Album.cs)
        }

        /// <summary>
        /// Sous-lot V2.29 (2) : brouillard de la grande carte, une texel par case de la région (filtrée : bords doux), posé sur le rectangle
        /// de la région ; caché sans région (intérieur, petite zone). La texture n'est refaite que si des cases ont été vues.
        /// </summary>
        private void RefreshFog(AdventureSession a, AdventureMap map, float x0, float y0, float w, float h)
        {
            ExploredCells cells = a.World.Explored;
            if (cells == null)
            {
                _mapFog.gameObject.SetActive(false);
                return;
            }
            _mapFog.gameObject.SetActive(true);
            // Relecture de la PR #185 : la texture suit l'objet des cases (nouvelle session, autre grille) et leur nombre ; une texture
            // d'une autre taille est détruite et refaite.
            if (_fogTexture != null && (_fogTexture.width != cells.Grid.Columns || _fogTexture.height != cells.Grid.Rows))
            {
                UnityEngine.Object.Destroy(_fogTexture);
                _fogTexture = null;
            }
            if (_fogTexture == null || !ReferenceEquals(_fogCells, cells) || _fogCount != cells.Count)
            {
                if (_fogTexture == null)
                {
                    _fogTexture = new Texture2D(cells.Grid.Columns, cells.Grid.Rows, TextureFormat.RGBA32, false);
                    _fogTexture.filterMode = FilterMode.Bilinear;
                    _fogTexture.wrapMode = TextureWrapMode.Clamp;
                }
                _fogTexture.LoadRawTextureData(MapFog.Rgba(cells));
                _fogTexture.Apply(false);
                _fogCount = cells.Count;
                _fogCells = cells;
            }
            _mapFog.texture = _fogTexture;
            double minX = cells.Grid.OriginX, maxZ = cells.Grid.OriginZ + cells.Grid.Rows * RegionGrid.CellMeters;
            double maxX = minX + cells.Grid.Columns * RegionGrid.CellMeters, minZ = cells.Grid.OriginZ;
            (double u0, double v0) = map.ToMap(minX, maxZ);
            (double u1, double v1) = map.ToMap(maxX, minZ);
            // V2.99 (défaut 23) : à travers le zoom de la carte.
            (u0, v0) = _mapZoom.ToView(u0, v0);
            (u1, v1) = _mapZoom.ToView(u1, v1);
            // Relecture indépendante de la PR #316 : grossi, le brouillard ne déborde plus de l'image dans les marges du cadre ; seule la part
            // dans l'image se dessine (la texture a sa rangée 0 au sud, en bas).
            float fx = x0 + (float)u0 * w, fy = y0 + (float)v0 * h, fw = (float)(u1 - u0) * w, fh = (float)(v1 - v0) * h;
            float cx0 = Mathf.Max(fx, x0), cy0 = Mathf.Max(fy, y0), cx1 = Mathf.Min(fx + fw, x0 + w), cy1 = Mathf.Min(fy + fh, y0 + h);
            if (fw <= 0f || fh <= 0f || cx1 <= cx0 || cy1 <= cy0)
            {
                _mapFog.gameObject.SetActive(false);
                return;
            }
            UiKit.Place(_mapFog.rectTransform, new Vector2(cx0, cy0), new Vector2(cx1 - cx0, cy1 - cy0), Vector2.zero);
            _mapFog.uvRect = new Rect((cx0 - fx) / fw, 1f - (cy1 - fy) / fh, (cx1 - cx0) / fw, (cy1 - cy0) / fh);
        }

        /// <summary>V2.99 (défaut 23 de l'essai du 3 décembre 2026) : zoom de la grande carte, entourant la zone découverte à l'ouverture.</summary>
        private readonly MapZoom _mapZoom = new MapZoom();
        private bool _mapZoomFitted;

        /// <summary>
        /// V2.99 (défaut 23) : la molette sur la carte grossit ou éloigne, autour du point sous la souris ; à l'ouverture de la carte, la vue
        /// entoure la zone découverte (en début de partie, le village au lieu d'une petite tache où les noms s'empilent).
        /// </summary>
        private void ZoomMap(AdventureSession a, AdventureMap map, float x0, float y0, float w, float h)
        {
            if (!_mapZoomFitted)
            {
                _mapZoomFitted = true;
                (double minU, double minV, double maxU, double maxV) = MapZoom.Explored(a.World.Explored, map);
                // Relecture indépendante de la PR #316 (défaut 22) : la vue d'ouverture montre aussi le joueur, l'objectif et le lieu à trouver
                // (le Bourg d'Aube, à un kilomètre du village).
                foreach (MapMarker m in a.MapMarkers())
                {
                    if (m.Kind != MapMarkerKind.Player && m.Kind != MapMarkerKind.Objective && m.Kind != MapMarkerKind.Destination) continue;
                    (double mu, double mv) = map.ToMap(m.X, m.Z);
                    (minU, minV, maxU, maxV) = MapZoom.Include(minU, minV, maxU, maxV, mu, mv);
                }
                _mapZoom.Fit(minU, minV, maxU, maxV);
            }
            float wheel = Input.mouseScrollDelta.y;
            if (Mathf.Abs(wheel) < 0.01f || Input.touchCount > 0) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_mapMarkers, new Vector2(Input.mousePosition.x, Input.mousePosition.y), null, out Vector2 local)) return;
            float px = (local.x - x0) / w, py = (-local.y - y0) / h;
            if (px < 0f || px > 1f || py < 0f || py > 1f) return;
            (double u, double v) = _mapZoom.FromView(px, py);
            _mapZoom.Step(wheel > 0f ? 1 : -1, u, v);
        }

        private void RefreshMap(AdventureSession a, IReadOnlyList<MapEnemy> enemies)
        {
            AdventureMap map = a.RegionMap;   // sous-lot V2.28c : la grande carte montre l'aire entière (la petite, la fenêtre du secteur)
            Texture2D painted = PaintedMap.For(map);
            float ratio = (float)(map.Width / map.Depth), w = MapW, h = w / ratio;
            if (h > MapH)
            {
                h = MapH;
                w = h * ratio;
            }
            float x0 = (MapW - w) / 2f, y0 = (MapH - h) / 2f;
            UiKit.Place(_map.rectTransform, new Vector2(x0, y0), new Vector2(w, h), Vector2.zero);
            _map.texture = painted;
            _map.color = painted != null ? Color.white : new Color(0.52f, 0.47f, 0.38f);   // V2.80 : pas de noir tant que la carte se peint (point 16), un terrain de parchemin
            ZoomMap(a, map, x0, y0, w, h);
            Rect area = PaintedMap.Area(map);
            float view = (float)_mapZoom.Size;
            _map.uvRect = new Rect(area.x + (float)_mapZoom.U0 * area.width, area.y + (1f - (float)_mapZoom.V0 - view) * area.height, view * area.width, view * area.height);
            RefreshFog(a, map, x0, y0, w, h);
            _markerCount = 0;
            _nameCount = 0;
            // V3.27.1 : de loin, moins de noms et de plus petits points ; une pièce ou un dessous se lit entier (MapNames).
            int level = _mapZoom.Level;
            bool small = System.Math.Max(map.Width, map.Depth) <= MapNames.SmallArea;
            float dot = small ? 1f : MapNames.MarkerScale(level);
            Vector2 At(double x, double z)
            {
                (double u, double v) = map.ToMap(x, z);
                (u, v) = _mapZoom.ToView(u, v);   // V2.99 (défaut 23)
                return new Vector2(x0 + (float)u * w, y0 + (float)v * h);
            }
            // Relecture indépendante de la PR #316 : grossie, la carte ne dessine pas dans les marges ce qui sort de la vue.
            bool InView(double x, double z)
            {
                (double u, double v) = map.ToMap(x, z);
                return _mapZoom.Shows(u, v);
            }
            // Sous-lot V2.12.6 (essai du 9 novembre 2026 : les noms du bourg se chevauchaient au point d'être illisibles) : les noms passent
            // par LabelLayout (testé dans le cœur) : l'objectif, puis les lieux, puis les repères ; un nom qui en recouvre un autre est
            // caché, sauf celui du repère sous la souris, montré en premier.
            _mapNames.Clear();
            _mapLayout.Clear();
            Vector2 pointer = new Vector2(float.NaN, float.NaN);
            if (Input.touchCount == 0 && RectTransformUtility.ScreenPointToLocalPointInRectangle(_mapMarkers,
                new Vector2(Input.mousePosition.x, Input.mousePosition.y), null, out Vector2 local))
                pointer = new Vector2(local.x, -local.y);
            // Décision de Damien du 15 novembre 2026 (vers 21 h 15) : sous le brouillard, tout est caché (lieux, créatures, PNJ, points sûrs,
            // portes) ; le joueur et l'objectif de la quête suivie restent.
            ExploredCells seen = a.World.Explored;
            foreach (MapPlace place in map.Places)
                if (MapFog.Visible(seen, place.CenterX, place.CenterZ) && InView(place.CenterX, place.CenterZ))
                    MapName(At(place.CenterX, place.CenterZ), PlaceLevels.Label(a.Text("text.ui.place_level_short"), place.Name, place.Level), 18f,
                        UiKit.Alpha(Color.white, 0.7f), 0f, 2.0, null);   // V3.16 : avec le niveau de départ du lieu (« Ruines · 6+ »)
            foreach (MapEnemy e in enemies)
                if (MapFog.Visible(seen, e.X, e.Z) && InView(e.X, e.Z)) Marker("repere_ennemi", At(e.X, e.Z), e.Boss ? 20f : 14f, e.Boss ? new Color(0.78f, 0.45f, 1f) : Color.white);
            MapMarker me = null;
            IReadOnlyList<MapMarker> markers = a.MapMarkers();
            // V2.96 (essai joué du 2 décembre 2026, défaut 29 : « l'étiquette Objectif recouvre la flèche du joueur ») : place de la flèche,
            // pour écarter le nom de l'objectif quand ils sont proches.
            Vector2? youAt = null;
            foreach (MapMarker m in markers)
                if (m.Kind == MapMarkerKind.Player) youAt = At(m.X, m.Z);
            foreach (MapMarker m in markers)
            {
                // V2.99 (défaut 22) : le lieu à trouver (le Bourg d'Aube) se voit aussi à travers le brouillard.
                // V3.23.12 : le Grand Solitaire présent aussi (il s'annonce dans toute la région).
                if (m.Kind != MapMarkerKind.Player && m.Kind != MapMarkerKind.Objective && m.Kind != MapMarkerKind.WorldBoss
                    && m.Kind != MapMarkerKind.Destination && !MapFog.Visible(seen, m.X, m.Z)) continue;
                if (m.Kind != MapMarkerKind.Player && !InView(m.X, m.Z)) continue;
                Vector2 p = At(m.X, m.Z);
                switch (m.Kind)
                {
                    case MapMarkerKind.Player: me = m; continue;
                    case MapMarkerKind.Npc: Marker("repere_rond", p, 14f * dot, Color.white); break;
                    case MapMarkerKind.SafePoint: Marker("repere_rond", p, 16f * dot, UiKit.Teal); break;
                    case MapMarkerKind.Workshop: Marker("repere_rond", p, 15f * dot, UiKit.Dawn); break;
                    case MapMarkerKind.Node: Marker("repere_rond", p, 9f * dot, new Color(0.65f, 0.95f, 0.55f)); continue;
                    case MapMarkerKind.Door: Marker("repere_rond", p, 13f * dot, new Color(0.95f, 0.66f, 0.28f)); break;   // intérieurs : une porte
                    case MapMarkerKind.Objective:
                        Marker("repere_objectif", p, 30f, Color.white);
                        MapName(p, m.Name, 16f, UiKit.Dawn, ObjectiveNameOffset(p, youAt), 5.0, null);
                        continue;
                    case MapMarkerKind.Destination:
                        Marker("repere_objectif", p, 26f, UiV21Art.BrightGold);
                        MapName(p, m.Name, 17f, UiV21Art.BrightGold, ObjectiveNameOffset(p, youAt), 4.5, null);
                        continue;
                    case MapMarkerKind.WorldBoss:   // V3.23.12 (essai du 15 décembre 2026)
                        Marker("repere_ennemi", p, 26f, HudView.WorldBossColor);
                        MapName(p, m.Name, 16f, HudView.WorldBossColor, ObjectiveNameOffset(p, youAt), 4.0, null);
                        continue;
                }
                float hx = pointer.x - p.x, hy = pointer.y - p.y;
                bool hovered = hx * hx + hy * hy <= MapHoverRadius * MapHoverRadius;   // NaN (pas de souris) : jamais
                if (!MapNames.Named(m.Kind, level, hovered, small)) continue;   // V3.27.1
                // Relecture de la PR #128 : deux repères de même nom à des endroits différents gardent chacun leur nom.
                MapName(p, m.Name, 15f, UiKit.Ink, 18f, hovered ? 10.0 : m.Kind == MapMarkerKind.Npc ? 1.0 : 1.5, m.Kind + ":" + m.Name + "@" + m.X + "," + m.Z,
                    m.X, m.Z);
            }
            _mapLayout.Solve(MapNames.Shift, small ? MapNames.Shifts(MapZoom.MaxLevel) : MapNames.Shifts(level));   // V2.86 : décalé avant d'être caché ; V3.27.1 : selon le grossissement
            for (int i = 0; i < _mapNames.Count; i++)
                if (_mapLayout.Shown(i))
                {
                    (Vector2 at, string text, float size, Color color, float dy) = _mapNames[i];
                    Name(new Vector2(at.x, at.y + (float)_mapLayout.OffsetY(i)), text, size, color, dy);
                }
            for (int i = _markerCount; i < _markerPool.Count; i++) UiKit.Show(_markerPool[i], false);
            for (int i = _nameCount; i < _namePool.Count; i++) _namePool[i].Show(false);
            if (me != null && !InView(me.X, me.Z)) me = null;   // hors de la vue grossie : pas de flèche dans la marge
            UiKit.Show(_mapYou, me != null);
            if (me != null)
            {
                Vector2 p = At(me.X, me.Z);
                UiKit.Place(_mapYou.rectTransform, p, new Vector2(22f, 26f), new Vector2(0.5f, 0.5f));
                _mapYou.rectTransform.SetAsLastSibling();
            }
            _legend.Value = painted != null ? MapLegend : PaintedMap.Failed(map) ? MapLegend + MapUnavailable : MapLegend + MapPainting;   // V2.80 : constantes, sans allocation par image
            RefreshTravel(a);
            RefreshExplorer(a);   // V3.19 : carnet de l'explorateur
            RefreshAlbum(a);   // V3.24.3 : album des cartes postales
        }

        /// <summary>
        /// V2.96 (défaut 29) : décalage vertical du nom de l'objectif : au-dessus de son repère, ou au-dessous quand la flèche du joueur est
        /// à moins de 50 unités au-dessus (ou au même niveau) : le nom ne passe plus sur la flèche.
        /// </summary>
        internal static float ObjectiveNameOffset(Vector2 objective, Vector2? you) =>
            you is Vector2 y && (y - objective).sqrMagnitude < 50f * 50f && y.y <= objective.y + 4f ? 30f : -26f;

        private void Marker(string sprite, Vector2 p, float size, Color color)
        {
            if (_markerCount == _markerPool.Count) _markerPool.Add(UiKit.Image(_mapMarkers, "Repère", null, Color.white));
            Image marker = _markerPool[_markerCount++];
            UiKit.Show(marker, true);
            marker.sprite = UiKit.Sprite(sprite);
            marker.color = color;
            UiKit.Place(marker.rectTransform, p, new Vector2(size, size), new Vector2(0.5f, 0.5f));
        }

        /// <summary>Sous-lot V2.12.6 : rayon (unités de la carte) autour d'un repère où la souris montre son nom.</summary>
        private const float MapHoverRadius = 14f;

        private readonly LabelLayout _mapLayout = new LabelLayout();
        private readonly List<(Vector2 At, string Text, float Size, Color Color, float Dy)> _mapNames = new List<(Vector2, string, float, Color, float)>();

        /// <summary>Sous-lot V2.12.6 : un nom de la carte à poser (rectangle centré sur sa place, décalage compris), avec sa priorité.</summary>
        private void MapName(Vector2 p, string text, float size, Color color, float dy, double priority, string key, double worldX = double.NaN,
            double worldZ = double.NaN)
        {
            _mapNames.Add((p, text, size, color, dy));
            // V2.86 (essai du 1er décembre 2026 : « Moulin à foulon » sur « Cabane du pêcheur », « Bourg d'Aube » sur « Église du Bourg ») : la
            // police grasse et son contour sont plus larges que l'estimation ; chaque nom garde une marge autour de lui.
            _mapLayout.Add(key, text, p.x, p.y + dy, LabelLayout.TextWidth(text, size) * 1.12 + 14.0, size + 10f + MapNames.Air, priority, worldX, worldZ);
        }

        private void Name(Vector2 p, string text, float size, Color color, float dy)
        {
            if (_nameCount == _namePool.Count) _namePool.Add(UiText.Create(_mapMarkers, "Nom", UiFace.Bold, size, color, TextAnchor.MiddleCenter, 4f));
            UiText name = _namePool[_nameCount++];
            name.Show(true);
            name.Size = size;
            name.Color = color;
            name.Value = text;
            UiKit.Place(name.Rect, new Vector2(p.x, p.y + dy), new Vector2(280f, 24f), new Vector2(0.5f, 0.5f));
        }

        // --- Mise à jour -----------------------------------------------------------------------------------------------------------

        /// <summary>Cache les écrans (menus, entraînement, arbre des Éclats).</summary>
        public void Hide()
        {
            LeaveSkills();
            ReleaseCards();   // sous-lot V2.32.1 : les images de la table ne survivent pas à l'écran
            CloseAlbum();   // V3.24.3 (revue Codex de la PR #402) : ni l'album ni ses images
            UiKit.Show(_canvas, false);
        }

        /// <summary>Essai réaliste 7 : panneau montré à l'image précédente (son d'onglet quand il change).</summary>
        private AdventureScreens.Panel _shownPanel;

        /// <summary>
        /// Une image : l'écran ouvert (<paramref name="screens"/>) et le dialogue ; rend ce que le joueur demande (fermer, ouvrir l'arbre
        /// des Éclats).
        /// </summary>
        public Request Update(AdventureSession a, AdventureScreens screens, IReadOnlyList<MapEnemy> enemies, float deltaTime)
        {
            _session = a;
            _time += deltaTime;
            bool book = a != null && screens.Open != AdventureScreens.Panel.None;
            bool cards = RefreshCards(a, deltaTime);   // sous-lot V2.32 : la table des Trois Feux, par-dessus le reste
            bool talk = a != null && a.Dialogue != null && !cards;
            UiKit.Show(_canvas, book || talk || cards);
            UiKit.Show(_book, book);
            // Étape 3 : le panneau apparaît en fondu, légèrement grossi. Essai réaliste 7 : il s'ouvre et se ferme en sonnant, et un
            // changement d'onglet aussi.
            if (book && !_bookShown) _fade.alpha = 0f;
            if (book != _bookShown) UiSounds.Play(book ? UiCue.Open : UiCue.Close);
            else if (book && screens.Open != _shownPanel) UiSounds.Play(UiCue.Tab);
            _shownPanel = book ? screens.Open : AdventureScreens.Panel.None;
            _bookShown = book;
            _fade.alpha = Mathf.MoveTowards(_fade.alpha, 1f, deltaTime * 6f);
            // Interface V2.1 (« texte encore petit ») : le livre grandit jusqu'à remplir la hauteur de l'écran (marges de 32), sans dépasser sa
            // largeur ; la table de cuir garde son grain à taille fixe quel que soit le format.
            float width = UiKit.Width, fit = Mathf.Min((width - 64f) / PanelWidth, (UiKit.ReferenceHeight - 64f) / (PanelHeight + 20f));
            float zoom = Mathf.Max(0.5f, fit) * Mathf.Lerp(0.97f, 1f, _fade.alpha);
            if (book) _table.uvRect = new Rect(0f, 0f, width / 256f, UiKit.ReferenceHeight / 256f);
            _panel.localScale = new Vector3(zoom, zoom, 1f);
            UiKit.Show(_dialogue, talk);
            if (talk) RefreshDialogue(a);
            if (!book || screens.Open != AdventureScreens.Panel.Crafting) CloseForge();   // sous-lot V1.4 : le petit jeu ne survit pas à l'atelier
            if (!book || screens.Open != AdventureScreens.Panel.Skills) LeaveSkills();   // sous-lot V1.5 : glissé, choix et message ne survivent pas à l'écran
            if (!book || screens.Open != AdventureScreens.Panel.Map) _travelNotice = null;   // revue Codex #284 : un refus de voyage ne survit pas à la carte
            if (!book || screens.Open != AdventureScreens.Panel.Map) _mapZoomFitted = false;
            if (!book || screens.Open != AdventureScreens.Panel.Map) CloseAlbum();   // V3.24.3 (revue Codex de la PR #402) : l'album et ses images ne survivent pas à la carte
            if (!book || screens.Open != AdventureScreens.Panel.Arena) ForgetArenaNote();   // V3.23.24 : un refus de la Fosse ne survit pas au panneau   // V2.99 : la carte rouverte entoure de nouveau la zone découverte
            if (book)
            {
                _title.Value = "Le Bastion";
                // Sous-lot V1.7 : le titre affiché (Guilde des aventuriers) sous le nom.
                _subtitle.Value = $"Chevalier gardien · niveau {a.World.Level} · {a.PlaceName}" + (a.ShownTitle != null ? " · " + a.ShownTitle : "");
                _close.Value = KeyOf(screens.Open) + " · " + a.Text("text.ui.close");
                bool relayout = false;
                for (int i = 0; i < _tabs.Count; i++)
                {
                    string label = a.Text(Tabs[i].Key);
                    if (label != _tabs[i].Value) relayout = true;
                    _tabs[i].Value = label;
                    bool active = Tabs[i].Panel == screens.Open && Tabs[i].Panel != AdventureScreens.Panel.None;
                    _tabs[i].Color = active ? UiKit.Dawn : UiKit.Muted;
                }
                if (relayout) LayTabs();
                foreach (KeyValuePair<AdventureScreens.Panel, RectTransform> page in _pages) UiKit.Show(page.Value, page.Key == screens.Open);
                if (screens.Open != AdventureScreens.Panel.Inventory && screens.Open != AdventureScreens.Panel.Merchant) UiKit.Show(_tip, false);
                if (screens.Open == AdventureScreens.Panel.Merchant) RefreshMerchant(a);   // sous-lot V1.1
                if (screens.Open == AdventureScreens.Panel.Guild) RefreshGuild(a);   // sous-lot V1.7
                if (screens.Open == AdventureScreens.Panel.Feast) RefreshFeast(a);   // sous-lot F4
                if (screens.Open == AdventureScreens.Panel.Home) RefreshHome(a);   // V2.53.3
                if (screens.Open == AdventureScreens.Panel.Forge) RefreshUpgrades(a);   // V3.20 : la forge poussée
                if (screens.Open == AdventureScreens.Panel.Arena) RefreshArena(a);   // V3.22 : l'arène du camp
                switch (screens.Open)
                {
                    case AdventureScreens.Panel.Inventory: RefreshCharacter(a); break;
                    case AdventureScreens.Panel.Journal: RefreshJournal(a); break;
                    case AdventureScreens.Panel.Crafting:
                        RefreshCrafting(a);
                        RefreshForge(a, deltaTime);   // sous-lot V1.4
                        RefreshCraftForgeButton(a);   // V3.20
                        break;
                    case AdventureScreens.Panel.Map: RefreshMap(a, enemies); break;
                    case AdventureScreens.Panel.Skills: RefreshSkills(a); break;
                    case AdventureScreens.Panel.Troop: RefreshTroop(a); break;   // V3.23.22
                    case AdventureScreens.Panel.Chronicle: RefreshChronicle(a); break;   // V3.24.9
                }
                // V3.23.24 : un clic parti vers une autre fenêtre posée sur le jeu se dit à la place du sous-titre, quelques secondes.
                bool lost = _lostNote != null && Time.unscaledTime - _lostAt < LostNoteSeconds;
                if (lost) _subtitle.Value = _lostNote;
                _subtitle.Color = lost ? UiKit.Rose : UiKit.Muted;
            }
            if (_pendingTab >= 0)
            {
                int tab = _pendingTab;
                _pendingTab = -1;
                if (Tabs[tab].Panel == AdventureScreens.Panel.None) _request = Request.Talents;
                else screens.Show(Tabs[tab].Panel);
            }
            Request request = _request;
            _request = Request.None;
            return request;
        }

        private int _pendingTab = -1;

        private void Tab(int index) => _pendingTab = index;

        private static string KeyOf(AdventureScreens.Panel panel)
        {
            switch (panel)
            {
                case AdventureScreens.Panel.Inventory: return "I";
                case AdventureScreens.Panel.Journal: return "J";
                case AdventureScreens.Panel.Crafting: return "K";
                case AdventureScreens.Panel.Map: return "L";
                case AdventureScreens.Panel.Skills: return "B";
                case AdventureScreens.Panel.Troop: return KeyBindings.TroopKey;   // V3.23.22
                case AdventureScreens.Panel.Chronicle: return KeyBindings.ChronicleKey;   // V3.24.9
                default: return "Échap";
            }
        }

        private void RefreshDialogue(AdventureSession a)
        {
            IReadOnlyList<string> answers = a.DialogueAnswers;
            string key = a.DialogueNpc + "|" + a.DialogueText + "|" + string.Join("|", answers);
            if (key == _shownDialogue) return;
            _shownDialogue = key;
            _npc.Value = a.DialogueNpc;
            _speech.Value = a.DialogueText;
            _leave.Text.Value = a.Text("text.ui.close");
            while (_answers.Count < answers.Count)
            {
                int index = _answers.Count;
                UiButton answer = UiKit.Button(_dialogue, "Réponse", "bouton_sobre", "", UiFace.Body, 19f, UiKit.Ink, () => _session?.Choose(index));
                answer.Text.ShrinksToFit = true;   // V3.24.6d : une longue réponse (commande croisée) tient dans son bouton
                _answers.Add(answer);
            }
            float above = a.DialogueTextTaller ? 56f : 0f;   // la phrase de la Nuit Rouge au-dessus du texte : deux lignes de plus
            _speech.Rect.sizeDelta = new Vector2(1220f, 80f + above);
            float height = 170f + above + answers.Count * 50f + 50f;
            _dialogue.sizeDelta = new Vector2(1300f, height);
            for (int i = 0; i < _answers.Count; i++)
            {
                bool used = i < answers.Count;
                UiKit.Show(_answers[i].Rect, used);
                if (!used) continue;
                _answers[i].Text.Value = string.Format(a.Text("text.ui.answer"), i + 1, answers[i]);
                UiKit.Place(_answers[i].Rect, new Vector2(650f, 160f + above + i * 50f), new Vector2(1220f, 44f), new Vector2(0.5f, 0f));
            }
            UiKit.Place(_leave.Rect, new Vector2(1260f, height - 54f), new Vector2(220f, 40f), new Vector2(1f, 0f));
        }
    }
}
