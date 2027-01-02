using System.Collections.Generic;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.Simulation.Engine;
using UnityEngine;
using UnityEngine.UI;

namespace EdS.Game
{
    /// <summary>
    /// L'interface en jeu, en uGUI, dans le style de l'<b>interface V2.1</b> (dossier du 12 novembre 2026, qui fait foi ; page 20 « HUD &amp;
    /// commandes de combat » : « survie, cible, action ; garder le centre de l'écran libre »). Elle remplace le sceau et les éclats de
    /// l'essai réaliste 6 (« Fragments du Seuil ») :
    /// <list type="bullet">
    /// <item>en haut à gauche : la vie et l'endurance en barres chiffrées, la Résonance dans sa case (« éclat au poignet »), les Charges de
    /// Rempart dessous, puis la garde et les altérations ;</item>
    /// <item>en haut au milieu : la cible (nom, vie, coup annoncé, altérations), la boussole (aventure : directions, heure) et l'état du monde
    /// (événement, cicatrice) ou le minuteur de l'entraînement ; les annonces dessous, trois au plus ;</item>
    /// <item>en haut à droite : la mini-carte peinte et le lieu, puis la quête suivie ;</item>
    /// <item>en bas : les compétences en cases carrées (PC : barre au milieu ; téléphone : aux rectangles mêmes des boutons tactiles) et
    /// l'indication d'action.</item>
    /// </list>
    /// Les places viennent de <see cref="HudLayoutV21"/> (sans Unity, testé) et ne sont refaites que quand la disposition change ; les textes
    /// fixes viennent des données (<see cref="UiTexts"/>) ; les matières sont dessinées par le code (<see cref="UiV21Art"/>). Les chiffres ne
    /// sont réécrits que quand ils changent (pas d'allocation à chaque image pour eux). Rien ne revient vers le moteur : l'interface montre
    /// l'état que le cœur donne.
    /// </summary>
    public sealed class HudView
    {
        private const float MapSize = 290f;
        private const float MapRadius = 20f;   // mètres montrés de chaque côté du joueur sur la petite carte
        private const int MaxToasts = 3;       // charte, page 56 : « file de 3 »

        private sealed class Shard
        {
            public RectTransform Node;
            public Image Icon, Cooldown, Flash, Ready, Dim;
            public UiText Key, Cost, Timer;
            public string SkillId;
            public double LastRemaining;
            public float FlashAlpha, ReadyAlpha;
            public long ShownCost = -1;
            public int ShownTenths = -1;
        }

        private sealed class Plate
        {
            public RectTransform Node;
            public CanvasGroup Fade;   // V3.26.1
            public UiText Name;
            public Image Fill, Telegraph;
            public string Id;
            public bool IsTarget;
        }

        private readonly Image _veil;

        /// <summary>V3.25.7 : le noir d'un changement de plan (0 : rien), sur l'image du jeu ; le dialogue et l'interface restent devant.</summary>
        public void Veil(float black)
        {
            bool shown = black > 0.001f;
            if (!shown && !_veil.gameObject.activeSelf) return;
            UiKit.Show(_veil, shown);
            _veil.color = new Color(0f, 0f, 0f, Mathf.Clamp01(black));
        }

        /// <summary>
        /// Tout nom posé au-dessus d'une tête ou d'un lieu à cette image, d'où qu'il vienne. À la fin de l'image, <see cref="NameBoard"/> (V3.26.4) choisit
        /// lesquels se dessinent et où : jamais deux qui se touchent, un nom entier ou absent.
        /// </summary>
        private struct NameTag
        {
            public float X, Y;
            public string Text;
            public Color Color;
            public OtherState Other;
            public WorldLabelRole Role;
        }

        private readonly List<NameTag> _tags = new List<NameTag>();
        private readonly NameBoard _names = new NameBoard();
        private System.Func<int, double, bool> _nameBlocked;

        /// <summary>Marges (unités de l'interface) autour d'un nom.</summary>
        private const float NameGapX = 8f, NameGapY = 2f;

        /// <summary>Haut d'une étiquette de combattant qui porte quelque chose (nom, vie, coup annoncé), sur les 60 de son cadre.</summary>
        private const float PlateInk = 46f;

        /// <summary>V3.26.4 : à qui la touche d'action parlerait maintenant, ou null : en promenade, c'est son nom qui se montre.</summary>
        public string TalkTo { get; set; }

        private void Names(float deltaTime)
        {
            if (_nameBlocked == null) _nameBlocked = (i, dy) => NameBlocked(_tags[i], (float)dy);
            _names.Reserve(_compassShown && _layout != null ? _layout.TopReserve : default);   // V3.27.1
            _names.Solve(NameBoard.ModeOf(Presence.Staged, Speaker, Presence[HudElement.Names]), TalkTo, Speaker, deltaTime, _nameBlocked);
            for (int i = 0; i < _tags.Count; i++)
            {
                float opacity = _names.Opacity(i);
                if (opacity < HudPresence.NameFloor) continue;
                NameTag tag = _tags[i];
                float y = tag.Y + (float)_names.OffsetY(i);
                if (tag.Other != null) DrawPlate(tag.X, y, tag.Other, tag.Role == WorldLabelRole.Target, opacity);
                else DrawLabel(tag.X, y, tag.Text, UiKit.Alpha(tag.Color, tag.Color.a * opacity));
            }
        }

        /// <summary>Ce nom, décalé de <paramref name="dy"/>, passerait-il sur un panneau, une ligne du haut, la barre de compétences ou une annonce ?</summary>
        private bool NameBlocked(in NameTag tag, float dy) => tag.Other != null
            ? PlateCovered(tag.X, tag.Y + dy, tag.Role, tag.Other.IsEnemy)
            : LabelCovered(tag.X, tag.Y + dy, Mathf.Min(400f, (float)LabelLayout.TextWidth(tag.Text, LabelFont)), tag.Role);

        private readonly Canvas _canvas;
        private readonly RectTransform _screen, _plates, _floats, _center;
        private HudLayoutV21 _layout;
        private int _placedVersion = -1;

        // Bandeau (pause), annonce au centre (défaite), indication d'action.
        private UiText _banner, _noticeText, _hint;
        private RectTransform _notice;
        private string _noticeShown;
        private Image _noticeSlab, _hintPlate;
        private string _hintShown;   // l'indication demandée (le texte affiché peut être coupé)

        // Essai du 21 décembre 2026 : ce qui est affiché au-dessus du jeu, et la course héroïque.
        private UiBox _promptBox, _toastBox;
        private RectTransform _heroic;
        private UiText _heroicTitle, _heroicGoal, _heroicRules;
        private bool _heroicShown;
        private static readonly Color ToastBack = new Color(0.02f, 0.03f, 0.04f, HudPlates.BackAlpha);
        private readonly Image[] _toastBacks = new Image[MaxToasts];
        private readonly string[] _toastBackText = new string[MaxToasts];
        private float _toastSize = 24f;

        // Vie, endurance, Résonance, Charges, garde et altérations.
        private RectTransform _vitals, _signal;
        private Image _objectivePin, _destinationPin;   // V2.99 : repères sur la boussole
        private UiText _destinationText;
        private string _destinationShown;
        private Image _healthTrack, _healthFill, _enduranceTrack, _enduranceFill, _resonanceFill;
        private UiText _healthText, _enduranceText, _resonanceText, _effects;
        private long _shownHealth = -1, _shownMaxHealth = -1, _shownEndurance = -1, _shownMaxEndurance = -1;

        // V3.16 : repos hors combat (les PV remontent) : « repos » sur la barre de vie, qui luit doucement.
        private bool _shownResting;
        private float _restGlow;
        private int _shownResonance = -1, _effectsKey = int.MinValue;
        private readonly List<Image> _charges = new List<Image>();

        /// <summary>Essai réaliste 7 : les Charges de Rempart sont montrées (au moins une détenue).</summary>
        public bool ChargesShown { get; private set; }
        private int _shownCharges = -1;
        private readonly List<Shard> _shards = new List<Shard>();

        // Cible.
        private RectTransform _target;
        private Image _targetTrack, _targetFill, _targetChunk, _targetFlash, _chip;
        private UiText _targetName, _targetHealth, _chipText, _targetStates;
        private float _chunk = 1f, _chunkHold;
        private string _targetId;
        private long _shownTargetHealth = -2, _shownTargetMax = -2;
        private int _chipKey = int.MinValue, _targetStatesKey = int.MinValue;

        // Boussole, état du monde ou minuteur.
        private RectTransform _compass;
        private UiText _signalLabel;   // légende « Résonance » au-dessus du cadre (V2.78)
        private readonly UiText[] _marks = new UiText[8];
        private UiText _compassSub, _clock;
        private float _clockSize = 16f;
        private float _placeSubSize = 14f, _placeSubWidth;   // revue Codex de la PR #279 : la ligne zone · fête · marché sous la carte   // V2.66 : taille normale de l'état du monde (le texte long rétrécit ou passe sur deux lignes)
        private bool _compassShown;
        private bool _targetShown, _announceShown, _clockShown;   // V3.23.20 : cadre de la cible, coup annoncé, texte de l'état du monde

        // Carte, lieu, quête.
        private RectTransform _map, _markers, _quest;
        private RawImage _mapImage;
        private Image _you, _placePlate;
        private UiText _place, _placeSub, _questTitle, _questStep, _questProgress;
        private Image _questBar;
        private readonly List<Image> _markerPool = new List<Image>();
        private int _markerCount;
        private readonly List<Image> _starPool = new List<Image>();   // V3.26.1 : objectif, lieu à trouver, boss du monde
        private int _starCount;
        private string _subZone, _subTime, _subFestival, _subMarket, _shownProgress;
        private IReadOnlyList<MapMarker> _mapMarkers;
        private AdventureSession _markersSession;
        private float _markersAt;
        private const float MarkersPeriod = 0.25f;

        // Aide, étiquettes, textes flottants, annonces.
        private RectTransform _help;
        private UiText _helpTitle, _helpContext;
        private IReadOnlyList<HelpKey> _helpRows;
        private readonly List<UiText> _helpKeys = new List<UiText>(), _helpLabels = new List<UiText>();
        private readonly List<Image> _helpPlates = new List<Image>();
        private readonly List<Plate> _platePool = new List<Plate>();
        private int _plateCount;
        private readonly List<UiText> _floatPool = new List<UiText>();
        private int _floatCount;
        private RectTransform _messages;
        private Vector3 _messagesHome;   // V3.14.5 : place des annonces hors de la bannière « Niveau N »
        private bool _messagesPushed;
        private readonly UiText[] _toasts = new UiText[MaxToasts];
        private readonly string[] _toastValues = new string[MaxToasts];
        private int _toastCount;
        private readonly List<UiText> _labelPool = new List<UiText>();
        private int _labelCount;

        private float _time;
        private float _worldScale = 1f;

        // Essai réaliste 6, étape 3 : niveau gagné, vie basse, coup reçu par la cible.
        private RectTransform _levelUp;
        private UiText _levelUpTitle, _levelUpSub;
        private readonly List<Image> _levelUpRays = new List<Image>();
        private float _levelUpAge = 99f;
        private Image _dangerTop, _dangerBottom;

        /// <summary>V3.27.0 : les quatre bords qui réagissent aux coups reçus (haut : devant ; droite ; bas : derrière ; gauche).</summary>
        private readonly Image[] _hurt = new Image[HurtEdges.Count];
        private float _danger;
        private float _targetFlashAlpha;
        private float _lastTargetFraction = -1f;

        private HudView()
        {
            _canvas = UiKit.CreateCanvas("Interface (V2.1)", 10);
            Transform root = _canvas.transform;
            _veil = UiKit.Image(root, "Noir d'un plan", null, new Color(0f, 0f, 0f, 0f));   // V3.25.7 : sur le monde, sous toute l'interface
            UiKit.Fill(_veil.rectTransform);
            UiKit.Show(_veil, false);
            _plates = UiKit.Fill(UiKit.Node(root, "Étiquettes"));
            _floats = UiKit.Fill(UiKit.Node(root, "Textes flottants"));
            _screen = UiKit.Fill(UiKit.Node(root, "HUD"));
            _center = Anchored(root, "Centre", new Vector2(0.5f, 1f), new Vector2(900f, 1080f));
            BuildVitals();
            BuildTarget();
            BuildCompass();
            BuildMap();
            BuildHelp();
            BuildCenter();
            BuildSettings();
            _layout = new HudLayoutV21();
        }

        // --- V3.26.1 : l'interface qui s'efface ---------------------------------------------------------------------------------------

        /// <summary>V3.26.1 : opacité de chaque élément selon la situation (avancée par <see cref="EdsGame"/> au début de l'image).</summary>
        public HudPresence Presence { get; } = new HudPresence();

        private CanvasGroup _vitalsFade, _signalFade, _chargesFade, _effectsFade, _skillsFade, _companionFade, _waitingFade, _compassFade, _mapFade,
            _plateFade, _questFade;
        private RectTransform _skills, _chargesNode, _stars, _questBody;
        private Image _compassStrip, _hourVeil, _worldVeil;   // V3.27.1 : l'heure et l'état du monde ont leur voile
        private float _stripShown = -1f, _questOpen = -1f, _placeSubShown = -1f;
        private string _newsQuest, _newsStep, _newsProgress, _awaited;
        private int _newsNight = -1, _newsMarket = -1, _newsOrder = int.MinValue;
        private string _newsWaiting;

        /// <summary>V3.25.7 : le PNJ qui parle au héros, ou null : pendant un dialogue, seul son nom reste au-dessus des têtes.</summary>
        public string Speaker { get; set; }

        /// <summary>L'étape de la quête suivie passe par <paramref name="id"/>.</summary>
        public bool Awaited(string id) => id != null && id == _awaited;

        /// <summary>
        /// Autre partie, ou retour à l'écran titre : tout se montre et rien de la partie d'avant ne compte comme déjà lu. Pas à chaque
        /// <see cref="Hide"/> : le mode photo rend l'interface telle qu'il l'a trouvée.
        /// </summary>
        public void NewGame()
        {
            Presence.ShowAll();
            _newsQuest = _newsStep = _newsProgress = _newsWaiting = _awaited = null;
            _newsNight = _newsMarket = -1;
            _newsOrder = int.MinValue;
            _placeText = "";
            _subZone = _subTime = _subFestival = _subMarket = null;
            _shownResonance = _shownCharges = -1;
        }

        /// <summary>Applique les opacités de l'image ; n'écrit que ce qui change.</summary>
        private void ApplyPresence()
        {
            UiKit.Fade(_vitalsFade, Presence[HudElement.Vitals]);
            UiKit.Fade(_signalFade, Presence[HudElement.Resonance]);
            UiKit.Fade(_chargesFade, Presence[HudElement.Resonance]);
            UiKit.Fade(_effectsFade, Presence[HudElement.Guard]);
            UiKit.Fade(_skillsFade, Presence[HudElement.Skills]);
            UiKit.Fade(_companionFade, Presence[HudElement.Companion]);
            UiKit.Fade(_waitingFade, Presence[HudElement.Companion]);
            UiKit.Fade(_mapFade, Presence[HudElement.MiniMap]);
            UiKit.Fade(_plateFade, Presence[HudElement.Place]);
            UiKit.Fade(_compassFade, Presence[HudElement.Compass]);
            float place = Presence[HudElement.Place];
            if (place != _placeSubShown)
            {
                _placeSubShown = place;
                _placeSub.Color = UiKit.Alpha(UiKit.Muted, place);
            }
            // Au repos, la boussole perd ses directions intermédiaires : restent N, E, S, O et l'heure, sur leur voile (V3.27.1 : sans lui, elles se perdaient dans le ciel).
            float strip = Presence.Strength(HudElement.Compass);
            if (strip != _stripShown)
            {
                _stripShown = strip;
                for (int i = 1; i < _marks.Length; i += 2) _marks[i].Color = UiKit.Alpha(UiV21Art.Parchment, strip);
            }
            // Quête : le panneau se replie sur son titre, l'étape s'efface avec lui.
            float open = Presence[HudElement.QuestText];
            if (open == _questOpen) return;
            _questOpen = open;
            // L'étape s'efface d'abord, puis le cuir se replie : jamais de texte hors de son fond.
            UiKit.Fade(_questFade, Mathf.Clamp01(open * 2f - 1f));
            UiBox q = _layout[HudPart.Quests];
            _quest.sizeDelta = new Vector2(q.W, Mathf.Lerp(Mathf.Min(q.H, _questTitle.Rect.sizeDelta.y + FoldedMargin * _layout.Unit), q.H, Mathf.Clamp01(open * 2f)));
        }

        /// <summary>Marge (unités) sous le titre de la quête, panneau replié.</summary>
        private const float FoldedMargin = 8f;

        /// <summary>
        /// Du nouveau à lire : autre quête suivie, autre étape, avancée (« 2/3 ») ; tombée de la nuit ou lever du jour.
        /// </summary>
        private void News(AdventureSession a, JournalEntry followed)
        {
            int night = a.IsNight ? 1 : 0;
            if (night != _newsNight)
            {
                _newsNight = night;
                Presence.News(HudElement.Compass);
                Presence.News(HudElement.Place);
            }
            if (followed == null || followed.Id == _newsQuest && followed.Step == _newsStep && followed.Progress == _newsProgress) return;
            _newsQuest = followed.Id;
            _newsStep = followed.Step;
            _newsProgress = followed.Progress;
            Presence.News(HudElement.QuestText);
        }

        /// <summary>L'interface en jeu (un canevas pour toute la partie).</summary>
        public static HudView Create() => new HudView();

        /// <summary>Groupe ancré à un bord ou un coin de l'écran (point d'ancrage : 0 à 1, origine en bas à gauche, comme uGUI).</summary>
        private static RectTransform Anchored(Transform parent, string name, Vector2 anchor, Vector2 size)
        {
            RectTransform rect = UiKit.Node(parent, name);
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.sizeDelta = size;
            rect.anchoredPosition = Vector2.zero;
            return rect;
        }

        private static RectTransform At(Component c, float x, float y, float w, float h, float px = 0f, float py = 0f) =>
            UiKit.Place(c is RectTransform r ? r : (RectTransform)c.transform, new Vector2(x, y), new Vector2(w, h), new Vector2(px, py));

        private static RectTransform At(Component c, UiBox b) => At(c, b.X, b.Y, b.W, b.H);

        private static Image Panel(Transform parent, string name) => UiKit.Image(parent, name, UiV21Art.Panel, Color.white, Image.Type.Sliced);

        /// <summary>V3.16 : teinte vers laquelle luit la barre de vie au repos (rouge clair, chaud).</summary>
        private static readonly Color RestGlowColor = new Color(0.86f, 0.45f, 0.38f, 1f);

        private static Image Filled(Transform parent, string name, Color color, Image.FillMethod method)
        {
            Image bar = UiKit.Image(parent, name, UiV21Art.Plain, color, Image.Type.Filled);
            bar.fillMethod = method;
            if (method == Image.FillMethod.Horizontal) bar.fillOrigin = (int)Image.OriginHorizontal.Left;
            else bar.fillOrigin = (int)Image.OriginVertical.Bottom;
            return bar;
        }

        private static UiText Text(Transform parent, string name, UiFace face, Color color, TextAnchor anchor)
        {
            UiText t = UiText.Create(parent, name, face, 20f, color, anchor);
            t.Outline(new Color(0.02f, 0.03f, 0.04f, 0.95f), 0.18f);
            return t;
        }

        // --- Construction ----------------------------------------------------------------------------------------------------------

        private void BuildVitals()
        {
            _vitals = UiKit.Node(_screen, "Vie et endurance");
            UiKit.Fill(Panel(_vitals, "Cuir").rectTransform);
            _healthTrack = UiKit.Image(_vitals, "Rail de la vie", UiV21Art.Track, Color.white, Image.Type.Sliced);
            _healthFill = Filled(_healthTrack.rectTransform, "Vie", UiV21Art.Blood, Image.FillMethod.Horizontal);
            UiKit.Fill(_healthFill.rectTransform, 2f);
            _healthText = Text(_healthTrack.rectTransform, "Valeur", UiFace.Bold, UiV21Art.Parchment, TextAnchor.MiddleCenter);
            UiKit.Fill(_healthText.Rect);
            _enduranceTrack = UiKit.Image(_vitals, "Rail de l'endurance", UiV21Art.Track, Color.white, Image.Type.Sliced);
            _enduranceFill = Filled(_enduranceTrack.rectTransform, "Endurance", UiV21Art.Stamina, Image.FillMethod.Horizontal);
            UiKit.Fill(_enduranceFill.rectTransform, 2f);
            _enduranceText = Text(_enduranceTrack.rectTransform, "Valeur", UiFace.Bold, UiV21Art.Parchment, TextAnchor.MiddleCenter);
            UiKit.Fill(_enduranceText.Rect);

            // Résonance : la case de l'Éclat (« éclat au poignet / signal »), remplie de bas en haut d'une lueur du Seuil discrète.
            _vitalsFade = UiKit.Group(_vitals);   // V3.26.1
            _signal = UiKit.Node(_screen, "Résonance");
            _signalFade = UiKit.Group(_signal);
            UiKit.Fill(Panel(_signal, "Cuir").rectTransform);
            _resonanceFill = Filled(_signal, "Lueur", UiKit.Alpha(UiV21Art.Seuil, 0.55f), Image.FillMethod.Vertical);
            _resonanceText = Text(_signal, "Valeur", UiFace.Number, UiV21Art.Parchment, TextAnchor.MiddleCenter);
            UiKit.Fill(_resonanceText.Rect);
            // V2.78 (essai joué du 30 novembre 2026, point 19 : « petit cadre 0, sans explication ») : la case se nomme, au-dessus d'elle.
            UiText signalLabel = UiText.Create(_signal, "Légende", UiFace.Bold, 12f, UiKit.Muted, TextAnchor.LowerCenter, 6f);
            _signalLabel = signalLabel;   // texte posé à la mise en page (HudTextsV21.Resonance), pas en dur
            RectTransform labelRect = signalLabel.Rect;
            labelRect.anchorMin = new Vector2(0.5f, 1f);   // au-dessus de la case : dessous se trouvent les charges de rempart
            labelRect.anchorMax = new Vector2(0.5f, 1f);
            labelRect.pivot = new Vector2(0.5f, 0f);
            labelRect.anchoredPosition = new Vector2(0f, 2f);
            labelRect.sizeDelta = new Vector2(96f, 16f);

            _effects = Text(_screen, "Garde et altérations", UiFace.Bold, UiV21Art.Parchment, TextAnchor.MiddleLeft);
            _effectsFade = UiKit.Group(_effects.Rect);
        }

        private void BuildTarget()
        {
            _target = UiKit.Node(_screen, "Cible");
            UiKit.Fill(Panel(_target, "Cuir").rectTransform);
            _targetName = Text(_target, "Nom", UiFace.Bold, UiV21Art.Parchment, TextAnchor.MiddleCenter);
            _targetTrack = UiKit.Image(_target, "Rail", UiV21Art.Track, Color.white, Image.Type.Sliced);
            _targetChunk = Filled(_targetTrack.rectTransform, "Part perdue", UiKit.Alpha(new Color(1f, 0.95f, 0.85f), 0.9f), Image.FillMethod.Horizontal);
            UiKit.Fill(_targetChunk.rectTransform, 2f);
            _targetFill = Filled(_targetTrack.rectTransform, "Vie", UiV21Art.Blood, Image.FillMethod.Horizontal);
            UiKit.Fill(_targetFill.rectTransform, 2f);
            _targetFlash = Filled(_targetTrack.rectTransform, "Coup reçu", UiKit.Alpha(Color.white, 0f), Image.FillMethod.Horizontal);
            UiKit.Fill(_targetFlash.rectTransform, 2f);
            _targetFlash.fillAmount = 1f;
            _targetHealth = Text(_targetTrack.rectTransform, "Points de vie", UiFace.Bold, UiV21Art.Parchment, TextAnchor.MiddleCenter);
            UiKit.Fill(_targetHealth.Rect);
            // Revue Codex de la PR #161 : le coup annoncé a sa ligne sous la cible (HudPart.Announce), plus dans le bas du panneau.
            _chip = UiKit.Image(_screen, "Annonce", UiV21Art.ButtonSprite, Color.white, Image.Type.Sliced);
            _chipText = Text(_chip.rectTransform, "Annonce", UiFace.Bold, UiV21Art.BrightGold, TextAnchor.MiddleCenter);
            UiKit.Fill(_chipText.Rect, 4f);
            _targetStates = Text(_target, "Altérations", UiFace.Body, UiKit.Dawn, TextAnchor.MiddleLeft);
            UiKit.Show(_target, false);
        }

        private void BuildCompass()
        {
            _compass = UiKit.Node(_screen, "Boussole");
            _compassFade = UiKit.Group(_compass);   // V3.26.1 ; les repères de l'objectif, eux, ne s'effacent pas
            // V3.27.1 (essai joué du 29 décembre 2026) : un voile sombre aux bouts fondus, assez dense pour se lire sur un ciel clair ou la neige.
            _compassStrip = UiKit.Image(_compass, "Bande", UiV21Art.Veil, UiKit.Alpha(Color.white, HudPlates.VeilAlpha), Image.Type.Sliced);
            _hourVeil = UiKit.Image(_compass, "Fond de l'heure", UiV21Art.Veil, UiKit.Alpha(Color.white, HudPlates.VeilAlpha), Image.Type.Sliced);
            for (int i = 0; i < _marks.Length; i++)
            {
                _marks[i] = Text(_compass, "Direction", i % 2 == 0 ? UiFace.Bold : UiFace.Body, i % 2 == 0 ? UiV21Art.BrightGold : UiV21Art.Parchment,
                    TextAnchor.MiddleCenter);
            }
            _compassSub = Text(_compass, "Heure", UiFace.Body, UiV21Art.Parchment, TextAnchor.MiddleCenter);
            // V2.99 (défauts 7 et 22) : repères de l'objectif et du lieu à trouver, au-dessus de la bande.
            // Essai sur le PC du 3 décembre 2026 : l'objectif se dessine par-dessus le lieu à trouver (créé après lui).
            _destinationPin = UiKit.Image(_compass, "Repère du lieu à trouver", UiKit.Sprite("repere_objectif"), UiV21Art.BrightGold);
            _objectivePin = UiKit.Image(_compass, "Repère de l'objectif", UiKit.Sprite("repere_objectif"), Color.white);
            _destinationText = Text(_compass, "Lieu à trouver", UiFace.Bold, UiV21Art.BrightGold, TextAnchor.MiddleCenter);
            UiKit.Group(_destinationPin, true);
            UiKit.Group(_objectivePin, true);
            UiKit.Group(_destinationText.Rect, true);
            UiKit.Show(_objectivePin, false);
            UiKit.Show(_destinationPin, false);
            _destinationText.Show(false);
            _worldVeil = UiKit.Image(_screen, "Fond de l'état du monde", UiV21Art.Veil, UiKit.Alpha(Color.white, HudPlates.VeilAlpha), Image.Type.Sliced);
            UiKit.Show(_worldVeil, false);
            _clock = Text(_screen, "État du monde ou minuteur", UiFace.Bold, UiV21Art.BrightGold, TextAnchor.MiddleCenter);
            UiKit.Show(_compass, false);
        }

        private void BuildMap()
        {
            _map = UiKit.Node(_screen, "Carte");
            _mapFade = UiKit.Group(_map);   // V3.26.1
            RectTransform mask = UiKit.Fill(UiKit.Mask(_map, "Forme", UiKit.Sprite("carte_masque")));
            _mapImage = UiKit.Raw(mask, "Carte peinte", null, Color.white);
            UiKit.Fill(_mapImage.rectTransform);
            UiKit.Fill(UiKit.Image(mask, "Vignette", UiKit.Sprite("carte_vignette"), Color.white).rectTransform);
            _markers = UiKit.Fill(UiKit.Node(mask, "Repères"));
            _stars = UiKit.Fill(UiKit.Node(mask, "Repères de l'objectif"));   // V3.26.1 : l'étoile garde toute sa force
            UiKit.Group(_stars, true);
            _you = UiKit.Image(mask, "Toi", UiKit.Sprite("repere_joueur"), Color.white);
            At(_you, MapSize / 2f, MapSize / 2f, 20f, 24f, 0.5f, 0.5f);
            At(UiKit.Image(_map, "Cadre", UiKit.Sprite("carte_cadre"), Color.white), -30f, -30f, MapSize + 60f, MapSize + 60f);
            _placePlate = UiKit.Image(_screen, "Fond du lieu", UiV21Art.Panel, Color.white, Image.Type.Sliced);
            _plateFade = UiKit.Group(_placePlate);
            _place = Text(_placePlate.rectTransform, "Lieu", UiFace.Bold, UiV21Art.Parchment, TextAnchor.MiddleCenter);
            UiKit.Fill(_place.Rect, 2f);
            _placeSub = Text(_screen, "Zone et heure", UiFace.Body, UiKit.Muted, TextAnchor.MiddleCenter);

            _quest = UiKit.Node(_screen, "Quête");
            UiKit.Fill(Panel(_quest, "Cuir").rectTransform);
            _questTitle = Text(_quest, "Titre", UiFace.Bold, UiV21Art.BrightGold, TextAnchor.MiddleLeft);
            _questBody = UiKit.Fill(UiKit.Node(_quest, "Détail"));   // V3.26.1 : ce qui se replie sous le titre
            _questFade = UiKit.Group(_questBody);
            _questStep = Text(_questBody, "Étape", UiFace.Body, UiV21Art.Parchment, TextAnchor.UpperLeft);
            _questStep.Wrap();
            // V2.98 (essai automatique du 3 décembre 2026 : les deux dernières lignes de l'étape passaient sous le cadre de la quête, sur
            // toutes les captures) : une étape longue rétrécit pour tenir dans son cadre, retour à la ligne compris (fin du défaut 10).
            _questStep.ShrinksToFit = true;
            _questProgress = Text(_questBody, "Avancée", UiFace.Bold, UiKit.Dawn, TextAnchor.MiddleRight);
            _questBar = Filled(_questBody, "Barre", UiV21Art.Gold, Image.FillMethod.Horizontal);

            // Essai du 21 décembre 2026 : la course héroïque, sous la quête : chrono, palier visé, règles.
            _heroic = UiKit.Node(_screen, "Course héroïque");
            UiKit.Fill(Panel(_heroic, "Cuir").rectTransform);
            _heroicTitle = Text(_heroic, "Chrono", UiFace.Bold, UiV21Art.BrightGold, TextAnchor.MiddleLeft);
            _heroicGoal = Text(_heroic, "Palier visé", UiFace.Bold, UiV21Art.Parchment, TextAnchor.MiddleLeft);
            _heroicRules = Text(_heroic, "Règles", UiFace.Body, UiV21Art.Parchment, TextAnchor.MiddleLeft);
            _heroicRules.ShrinksToFit = true;
            UiKit.Show(_heroic, false);

            _messages = UiKit.Node(_screen, "Annonces");
            for (int i = 0; i < MaxToasts; i++)
            {
                // Essai du 21 décembre 2026 (blanc illisible sur la neige) : un fond sombre à la largeur du texte, derrière chaque annonce.
                _toastBacks[i] = UiKit.Image(_messages, "Fond de l'annonce", UiV21Art.Plain, ToastBack, Image.Type.Simple);
                UiKit.Show(_toastBacks[i], false);
                _toasts[i] = Text(_messages, "Annonce", UiFace.Body, new Color(1f, 0.95f, 0.8f), TextAnchor.MiddleCenter);
                _toasts[i].ShrinksToFit = true;   // V2.95 (défaut 10) : une annonce longue rétrécit dans sa ligne au lieu de traverser l'écran
                _toasts[i].Show(false);
            }
        }

        private void BuildHelp()
        {
            _help = At(UiKit.Node(_screen, "Aide"), 24f, 24f, HelpKeys.PanelWidth, 318f);
            UiKit.Fill(Panel(_help, "Cuir").rectTransform);
            _helpTitle = UiText.Create(_help, "Titre", UiFace.Title, 18f, Color.white, TextAnchor.MiddleLeft, 2f);
            At(_helpTitle.Rect, 22f, 30f, 360f, 24f, 0f, 0.5f);
            _helpTitle.Gold();
            _helpContext = UiText.Create(_help, "Contexte", UiFace.Body, 16f, UiKit.Muted, TextAnchor.MiddleLeft, 2f);
            At(_helpContext.Rect, 22f, 56f, 360f, 22f, 0f, 0.5f);
        }

        private void HelpRow(int i)
        {
            Image plate = UiKit.Image(_help, "Touche", UiV21Art.ButtonSprite, Color.white, Image.Type.Sliced);
            UiText key = UiText.Create(plate.rectTransform, "Lettre", UiFace.Bold, 14f, UiKit.Dawn, TextAnchor.MiddleCenter);
            UiKit.Fill(key.Rect);
            UiText label = UiText.Create(_help, "Action", UiFace.Body, 17f, UiKit.Ink, TextAnchor.MiddleLeft);
            float x = 22f + (i % 2) * HelpKeys.ColumnStride, y = 76f + (i / 2) * 30f;
            At(plate, x, y, 66f, 24f);
            At(label.Rect, x + 74f, y + 12f, HelpKeys.LabelWidth, 30f, 0f, 0.5f);   // V2.66 : place pour deux lignes à 13
            _helpPlates.Add(plate);
            _helpKeys.Add(key);
            _helpLabels.Add(label);
        }

        /// <summary>Case carrée d'une compétence (charte : icône, recharge en voile, coût en haut à droite, touche en haut à gauche).</summary>
        private Shard BuildShard(int index)
        {
            var shard = new Shard();
            if (_skills == null)
            {
                _skills = UiKit.Fill(UiKit.Node(_screen, "Compétences"));   // V3.26.1 : la barre s'efface d'un bloc
                _skillsFade = UiKit.Group(_skills);
            }
            shard.Node = UiKit.Node(_skills, index == 6 ? "Ultime" : "Compétence " + (index + 1));
            Image leather = UiKit.Image(shard.Node, "Cuir", UiV21Art.ButtonSprite, Color.white, Image.Type.Sliced);
            UiKit.Fill(leather.rectTransform);
            // V2.88 (revue Codex de la PR #302) : le fond de l'éclat est une cible de l'interface : un clic dessus lance la compétence sans
            // faire tourner la caméra (réglage « clic maintenu » : CameraRig ne tire pas la vue au-dessus de l'interface).
            leather.raycastTarget = true;
            RectTransform inside = UiKit.Fill(UiKit.Mask(shard.Node, "Intérieur", null), 4f);
            shard.Icon = UiKit.Image(inside, "Icône", null, Color.white);
            UiKit.Fill(shard.Icon.rectTransform);
            shard.Dim = UiKit.Image(inside, "Indisponible", null, new Color(0.02f, 0.03f, 0.05f, 0f));
            UiKit.Fill(shard.Dim.rectTransform);
            shard.Cooldown = Filled(inside, "Recharge", new Color(0.02f, 0.03f, 0.05f, 0.78f), Image.FillMethod.Radial360);
            UiKit.Fill(shard.Cooldown.rectTransform);
            shard.Cooldown.fillOrigin = (int)Image.Origin360.Top;
            shard.Cooldown.fillClockwise = false;
            shard.Ready = UiKit.Image(inside, "Prête", UiV21Art.Plain, UiKit.Alpha(UiKit.Dawn, 0f));
            UiKit.Fill(shard.Ready.rectTransform);
            shard.Flash = UiKit.Image(inside, "Éclair", null, UiKit.Alpha(Color.white, 0f));
            UiKit.Fill(shard.Flash.rectTransform);
            shard.Timer = Text(shard.Node, "Recharge", UiFace.Number, Color.white, TextAnchor.MiddleCenter);
            UiKit.Fill(shard.Timer.Rect);
            shard.Cost = Text(shard.Node, "Coût", UiFace.Bold, UiKit.Dawn, TextAnchor.UpperRight);
            shard.Key = Text(shard.Node, "Touche", UiFace.Bold, UiV21Art.Parchment, TextAnchor.UpperLeft);
            return shard;
        }

        // --- Réglages (essai réaliste 9) -----------------------------------------------------------------------------------------

        private RectTransform _settings;
        private UiButton _mouseMode, _invertY, _textures, _interface, _impacts;
        private UiText _sensitivity, _brightness;
        private float _shownSensitivity = float.NaN;
        private UiText _settingsTitle;
        private UiButton _slower, _faster, _darker, _brighter, _creatorButton, _quitButton;
        private UiButton _quieter, _volume, _louder;   // V2.54 : volumes du mixage
        private UiText _volumeHint;   // V2.99 (défaut 3) : ce que fait un clic sur le nom du canal
        private System.Action _toggleClickLook, _toggleInvert;
        private System.Action<float> _stepSensitivity;
        private System.Action _openCreator;

        /// <summary>Sous-lot V2.16 : cadre du centre de l'écran, où le créateur de personnage pose sa fenêtre.</summary>
        public RectTransform CenterFrame => _center;

        /// <summary>Sous-lot V2.16 : action du bouton « Mon personnage » des réglages (ouvre le créateur de personnage).</summary>
        public void OnCreator(System.Action openCreator) => _openCreator = openCreator;

        /// <summary>V2.53.3 (décision de Damien du 20 novembre 2026) : « Quitter l'aventure », dans le menu de la pause (N n'y sert plus).</summary>
        public void OnQuitAdventure(System.Action quit) => _quitAdventure = quit;

        private System.Action _quitAdventure;

        /// <summary>Actions des boutons des réglages : souris libre ou clic maintenu, haut-bas inversé, sensibilité (pas de ±0,25).</summary>
        public void OnSettings(System.Action toggleClickLook, System.Action toggleInvert, System.Action<float> stepSensitivity)
        {
            _toggleClickLook = toggleClickLook;
            _toggleInvert = toggleInvert;
            _stepSensitivity = stepSensitivity;
        }

        /// <summary>
        /// Essai réaliste 9 (Damien, 29 octobre 2026 : « sans clic comme maintenant mais on peut le changer dans les réglages ») : les
        /// réglages de la caméra, montrés pendant la pause (le curseur y est rendu).
        /// </summary>
        public void Settings(bool shown, bool clickLook, bool invertY, float sensitivity, bool quit = false)
        {
            UiKit.Show(_settings, shown);
            if (!shown) return;
            UiKit.Show(_quitButton.Rect, quit);   // V2.53.3 : seulement dans l'aventure
            _quitButton.Text.Value = UiTexts.Get(HudTextsV21.QuitAdventure);
            // Libellés lus dans les données à l'affichage (le HUD est construit avant le chargement des textes).
            _settingsTitle.Value = UiTexts.Get(HudTextsV21.SettingsTitle);
            _slower.Text.Value = _darker.Text.Value = UiTexts.Get(HudTextsV21.Minus);
            _faster.Text.Value = _brighter.Text.Value = UiTexts.Get(HudTextsV21.Plus);
            _creatorButton.Text.Value = UiTexts.Get(HudTextsV21.Creator);
            _mouseMode.Text.Value = UiTexts.Get(clickLook ? HudTextsV21.CameraClick : HudTextsV21.CameraFree);
            _invertY.Text.Value = UiTexts.Get(invertY ? HudTextsV21.InvertOn : HudTextsV21.InvertOff);
            if (sensitivity != _shownSensitivity)
            {
                _shownSensitivity = sensitivity;
                _sensitivity.Value = string.Format(UiTexts.Get(HudTextsV21.Sensitivity),
                    sensitivity.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ','));
            }
            _interface.Text.Value = UiTexts.Get(HudVisibilitySetting.Always ? HudTextsV21.InterfaceAlways : HudTextsV21.InterfaceDiscreet);   // V3.26.1
            ImpactStrength impacts = ImpactSetting.Strength;   // V3.27.0
            _impacts.Text.Value = UiTexts.Get(impacts == ImpactStrength.Full ? HudTextsV21.ImpactsFull : impacts == ImpactStrength.Soft ? HudTextsV21.ImpactsSoft : HudTextsV21.ImpactsNone);
            _textures.Text.Value = DeviceQuality.PauseLabel;   // sous-lot V2.12.4 ; réglage « Qualité » du 21 novembre 2026 ; V2.99 : texte court
            _brightness.Value = BrightnessSetting.Label;   // sous-lot V2.13
            _volume.Text.Value = SoundMixer.Label;   // V2.54 : « Musique : 70 % »
            _quieter.Text.Value = UiTexts.Get(HudTextsV21.Minus);
            _louder.Text.Value = UiTexts.Get(HudTextsV21.Plus);
        }

        private void BuildSettings()
        {
            // Relecture : entre le bandeau « Pause » et l'indication du bas ; montré seulement sans annonce (fin de combat, défaite).
            _settings = At(UiKit.Node(_center, "Réglages"), PausePanelLayout.CenterX, PausePanelLayout.CenterY, PausePanelLayout.Width, PausePanelLayout.Height, 0.5f, 0.5f);   // V3.26.1 : et l'interface discrète   // V2.99 : et l'aide du volume   // V2.54 : et les volumes   // V2.53.3 : et Quitter l'aventure   // V2.13 : luminosité ; V2.16 : Mon personnage
            UiKit.Fill(UiKit.Image(_settings, "Dalle", UiKit.WindowSprite(), Color.white, Image.Type.Sliced).rectTransform);
            _settingsTitle = UiText.Create(_settings, "Titre", UiFace.Title, 26f, Color.white, TextAnchor.MiddleCenter, 4f);
            At(_settingsTitle.Rect, 280f, PausePanelLayout.Title, 500f, PausePanelLayout.TitleHeight, 0.5f, 0.5f);
            _settingsTitle.Gold();
            _mouseMode = UiKit.Button(_settings, "Souris", "bouton_sobre", "", UiFace.Bold, 18f, UiKit.Ink, () => _toggleClickLook?.Invoke());
            At(_mouseMode.Rect, 280f, PausePanelLayout.Mouse, 440f, PausePanelLayout.RowHeight, 0.5f, 0.5f);
            _invertY = UiKit.Button(_settings, "Haut-bas", "bouton_sobre", "", UiFace.Bold, 18f, UiKit.Ink, () => _toggleInvert?.Invoke());
            At(_invertY.Rect, 280f, PausePanelLayout.Invert, 440f, PausePanelLayout.RowHeight, 0.5f, 0.5f);
            _slower = UiKit.Button(_settings, "Moins sensible", "bouton_sobre", "", UiFace.Title, 24f, UiKit.Ink, () => _stepSensitivity?.Invoke(-0.25f));
            At(_slower.Rect, 120f, PausePanelLayout.Sensitivity, 52f, PausePanelLayout.RowHeight, 0.5f, 0.5f);
            _sensitivity = UiText.Create(_settings, "Sensibilité", UiFace.Bold, 18f, UiKit.Dawn, TextAnchor.MiddleCenter, 6f, true);
            At(_sensitivity.Rect, 280f, PausePanelLayout.Sensitivity, 240f, PausePanelLayout.RowHeight, 0.5f, 0.5f);
            _faster = UiKit.Button(_settings, "Plus sensible", "bouton", "", UiFace.Title, 24f, new Color(0.1f, 0.05f, 0.02f), () => _stepSensitivity?.Invoke(0.25f));
            At(_faster.Rect, 440f, PausePanelLayout.Sensitivity, 52f, PausePanelLayout.RowHeight, 0.5f, 0.5f);
            // Demande de Damien du 21 novembre 2026 : qualité forcée (automatique, basse, moyenne, haute), sauvegardée ; textures tout de suite,
            // le reste en relançant le jeu (le bouton le dit), avertissement en moyenne et haute sur une petite machine. Texte plus petit : il peut être long.
            // V2.99 (défauts 1 et 2 de l'essai du 3 décembre 2026) : le réglage compte au prochain lancement (plus de gel), texte court qui rétrécit s'il le faut.
            _textures = UiKit.Button(_settings, "Qualité", "bouton_sobre", "", UiFace.Bold, 15f, UiKit.Ink, DeviceQuality.Cycle);
            _textures.Text.ShrinksToFit = true;
            At(_textures.Rect, 280f, PausePanelLayout.Quality, 440f, PausePanelLayout.RowHeight, 0.5f, 0.5f);
            // Sous-lot V2.13 (« le jeu est trop sombre ») : luminosité de 50 % à 200 %, par pas de 10, sauvegardée et appliquée en direct.
            _darker = UiKit.Button(_settings, "Moins lumineux", "bouton_sobre", "", UiFace.Title, 24f, UiKit.Ink, () => BrightnessSetting.Step(-1));
            At(_darker.Rect, 120f, PausePanelLayout.Brightness, 52f, PausePanelLayout.RowHeight, 0.5f, 0.5f);
            _brightness = UiText.Create(_settings, "Luminosité", UiFace.Bold, 18f, UiKit.Dawn, TextAnchor.MiddleCenter, 6f, true);
            At(_brightness.Rect, 280f, PausePanelLayout.Brightness, 240f, PausePanelLayout.RowHeight, 0.5f, 0.5f);
            _brighter = UiKit.Button(_settings, "Plus lumineux", "bouton", "", UiFace.Title, 24f, new Color(0.1f, 0.05f, 0.02f), () => BrightnessSetting.Step(1));
            At(_brighter.Rect, 440f, PausePanelLayout.Brightness, 52f, PausePanelLayout.RowHeight, 0.5f, 0.5f);
            // V2.54 (passe son) : volumes de la musique, de l'ambiance, des effets et de l'interface, par pas de 10 %, sauvegardés et entendus
            // tout de suite ; un clic sur le nom passe au canal suivant.
            _quieter = UiKit.Button(_settings, "Moins fort", "bouton_sobre", "", UiFace.Title, 24f, UiKit.Ink, () => SoundMixer.Step(-1));
            At(_quieter.Rect, 120f, PausePanelLayout.Volume, 52f, PausePanelLayout.RowHeight, 0.5f, 0.5f);
            _volume = UiKit.Button(_settings, "Volume", "bouton_sobre", "", UiFace.Bold, 18f, UiKit.Ink, SoundMixer.NextBus);
            At(_volume.Rect, 280f, PausePanelLayout.Volume, 240f, PausePanelLayout.RowHeight, 0.5f, 0.5f);
            _louder = UiKit.Button(_settings, "Plus fort", "bouton", "", UiFace.Title, 24f, new Color(0.1f, 0.05f, 0.02f), () => SoundMixer.Step(1));
            At(_louder.Rect, 440f, PausePanelLayout.Volume, 52f, PausePanelLayout.RowHeight, 0.5f, 0.5f);
            // V2.99 (défaut 3 de l'essai du 3 décembre 2026) : un clic sur le nom passait au canal suivant sans que rien le dise.
            _volumeHint = UiText.Create(_settings, "Aide du volume", UiFace.Body, 13f, UiKit.Dawn, TextAnchor.MiddleCenter);
            _volumeHint.Value = SoundRules.ChannelHint;
            At(_volumeHint.Rect, 280f, PausePanelLayout.VolumeHint, 440f, PausePanelLayout.HintHeight, 0.5f, 0.5f);
            // Sous-lot V2.16 : le créateur de personnage (corps, coiffure, couleurs).
            _creatorButton = UiKit.Button(_settings, "Mon personnage", "bouton_sobre", "", UiFace.Bold, 18f, UiKit.Ink, () => _openCreator?.Invoke());
            At(_creatorButton.Rect, 280f, PausePanelLayout.Creator, 440f, PausePanelLayout.RowHeight, 0.5f, 0.5f);
            // V3.26.1 (décision de Damien du 29 décembre 2026) : l'interface qui s'efface en promenade, ou toujours visible comme avant.
            _interface = UiKit.Button(_settings, "Interface", "bouton_sobre", "", UiFace.Bold, 18f, UiKit.Ink, HudVisibilitySetting.Toggle);
            At(_interface.Rect, 280f, PausePanelLayout.Interface, 440f, PausePanelLayout.RowHeight, 0.5f, 0.5f);
            // V3.27.0 : pauses, reculs, éclairs et secousses des coups : pleine force, douce, ou aucune.
            _impacts = UiKit.Button(_settings, "Force des impacts", "bouton_sobre", "", UiFace.Bold, 18f, UiKit.Ink, ImpactSetting.Next);
            At(_impacts.Rect, 280f, PausePanelLayout.Impacts, 440f, PausePanelLayout.RowHeight, 0.5f, 0.5f);
            _quitButton = UiKit.Button(_settings, "Quitter l'aventure", "bouton_sobre", "", UiFace.Bold, 18f, UiKit.Ink, () => _quitAdventure?.Invoke());
            At(_quitButton.Rect, 280f, PausePanelLayout.Quit, 440f, PausePanelLayout.RowHeight, 0.5f, 0.5f);
            UiKit.Show(_settings, false);
        }

        private void BuildCenter()
        {
            _banner = UiText.Create(_center, "Bandeau", UiFace.Title, 44f, Color.white, TextAnchor.MiddleCenter, 12f);
            At(_banner.Rect, 450f, 330f, 900f, 60f, 0.5f, 0.5f);
            _banner.Gold();
            _notice = At(UiKit.Node(_center, "Annonce"), 450f, 470f, 840f, 150f, 0.5f, 0.5f);
            _noticeSlab = UiKit.Image(_notice, "Cuir", UiV21Art.Panel, Color.white, Image.Type.Sliced);
            UiKit.Fill(_noticeSlab.rectTransform);
            _noticeText = UiText.Create(_notice, "Texte", UiFace.Title, 26f, UiV21Art.Parchment, TextAnchor.MiddleCenter, 2f);
            UiKit.Fill(_noticeText.Rect, HudPlates.NoticePadding);
            _hintPlate = UiKit.Image(_screen, "Fond de l'indication", UiV21Art.Panel, Color.white, Image.Type.Sliced);
            _hint = Text(_hintPlate.rectTransform, "Indication", UiFace.Bold, UiV21Art.BrightGold, TextAnchor.MiddleCenter);
            UiKit.Fill(_hint.Rect, 6f);

            // Étape 3 : niveau gagné (titre doré, rayons de lumière), puis bords rouges quand la vie est basse.
            _levelUp = At(UiKit.Node(_center, "Niveau gagné"), 450f, 250f, 900f, 200f, 0.5f, 0.5f);
            for (int i = 0; i < 10; i++)
            {
                Image ray = UiKit.Image(_levelUp, "Rayon", UiKit.Sprite("reflet"), UiKit.Alpha(i % 2 == 0 ? UiKit.Dawn : UiKit.Rose, 0f));
                At(ray, 450f, 100f, 40f, 260f, 0.5f, 0f);
                ray.rectTransform.localRotation = Quaternion.Euler(0f, 0f, i * 36f);
                _levelUpRays.Add(ray);
            }
            _levelUpTitle = UiText.Create(_levelUp, "Titre", UiFace.Title, 64f, Color.white, TextAnchor.MiddleCenter, 8f);
            At(_levelUpTitle.Rect, 450f, 90f, 900f, 80f, 0.5f, 0.5f);
            _levelUpTitle.Gold();
            _levelUpSub = UiText.Create(_levelUp, "Sous-titre", UiFace.Bold, 22f, UiKit.Teal, TextAnchor.MiddleCenter, 14f, true);
            At(_levelUpSub.Rect, 450f, 148f, 900f, 30f, 0.5f, 0.5f);
            UiKit.Show(_levelUp, false);
            // Relecture : voiles blancs (transparence seule) teintés de rouge.
            _dangerTop = UiKit.Image(_canvas.transform, "Vie basse (haut)", UiKit.Sprite("bord_haut"), UiKit.Alpha(UiKit.Health, 0f));
            _dangerTop.rectTransform.anchorMin = new Vector2(0f, 1f);
            _dangerTop.rectTransform.anchorMax = new Vector2(1f, 1f);
            _dangerTop.rectTransform.pivot = new Vector2(0.5f, 1f);
            _dangerTop.rectTransform.sizeDelta = new Vector2(0f, 220f);
            _dangerTop.rectTransform.anchoredPosition = new Vector2(0f, 60f);
            _dangerBottom = UiKit.Image(_canvas.transform, "Vie basse (bas)", UiKit.Sprite("bord_bas"), UiKit.Alpha(UiKit.Health, 0f));
            _dangerBottom.rectTransform.anchorMin = new Vector2(0f, 0f);
            _dangerBottom.rectTransform.anchorMax = new Vector2(1f, 0f);
            _dangerBottom.rectTransform.pivot = new Vector2(0.5f, 0f);
            _dangerBottom.rectTransform.sizeDelta = new Vector2(0f, 300f);
            _dangerBottom.rectTransform.SetAsFirstSibling();
            _dangerTop.rectTransform.SetAsFirstSibling();
            // V3.27.0 : le même voile, tourné vers chaque bord ; éteint, il n'est pas dessiné.
            for (int i = 0; i < _hurt.Length; i++)
            {
                bool flat = i % 2 == 0;
                Image edge = UiKit.Image(_canvas.transform, "Coup reçu (" + (i == 0 ? "devant" : i == 1 ? "droite" : i == 2 ? "derrière" : "gauche") + ")", UiKit.Sprite("bord_haut"), UiKit.Alpha(UiKit.Health, 0f));
                RectTransform r = edge.rectTransform;
                Vector2 side = i == 0 ? new Vector2(0.5f, 1f) : i == 1 ? new Vector2(1f, 0.5f) : i == 2 ? new Vector2(0.5f, 0f) : new Vector2(0f, 0.5f);
                r.anchorMin = r.anchorMax = side;
                r.pivot = new Vector2(0.5f, 1f);
                r.anchoredPosition = Vector2.zero;
                r.sizeDelta = new Vector2(flat ? UiKit.Width : UiKit.ReferenceHeight, HurtDepth);
                r.localRotation = Quaternion.Euler(0f, 0f, -90f * i);
                r.SetAsFirstSibling();
                edge.enabled = false;
                _hurt[i] = edge;
            }
        }

        private const float HurtDepth = 190f;

        /// <summary>V3.27.0 : le bord de l'écran d'où vient un coup reçu : rouge, ou acier s'il a été gardé.</summary>
        public void Hurt(HurtEdges edges, bool guarded)
        {
            Color tint = guarded ? UiKit.Teal : UiKit.Health;
            for (int i = 0; i < _hurt.Length; i++)
            {
                float alpha = edges != null ? (float)edges[i] : 0f;
                bool shown = alpha > 0.004f;
                if (_hurt[i].enabled != shown) _hurt[i].enabled = shown;
                if (!shown) continue;
                if (i % 2 == 0) _hurt[i].rectTransform.sizeDelta = new Vector2(UiKit.Width, HurtDepth);
                _hurt[i].color = UiKit.Alpha(tint, alpha);
            }
        }

        // --- Disposition (interface V2.1) ------------------------------------------------------------------------------------------

        /// <summary>
        /// Disposition de l'image (format, zone sûre, téléphone ou PC, mode), tenue par le jeu et partagée avec les commandes au doigt ;
        /// les éléments ne sont replacés que quand elle change.
        /// </summary>
        public void Layout(HudLayoutV21 layout)
        {
            if (layout == null) return;
            _layout = layout;
            // V3.23.20 : ce qui est affiché en haut (état de l'image précédente : la cible et l'état du monde sont posés après les étiquettes).
            layout.Shown(_targetShown, _announceShown, _clockShown && _compassShown);
            layout.ShownNotes(_promptBox, _toastBox, _heroicShown);   // essai du 21 décembre 2026 : l'indication, les annonces, la course héroïque
            if (_placedVersion == layout.Version) return;
            _placedVersion = layout.Version;
            Place();
        }

        private void Place()
        {
            HudLayoutV21 l = _layout;
            float u = l.Unit, essential = l.Font(HudFont.Essential), meta = l.Font(HudFont.Meta), body = l.Font(HudFont.Body);
            // Téléphone : les textes de la scène (étiquettes des ennemis, chiffres de combat) et les fenêtres du centre grossissent avec
            // l'unité (correction « textes trop petits ») ; PC : tailles d'origine.
            _worldScale = l.Phone ? 1.6f * u / 2.5f : 1f;
            float centerScale = l.Phone ? 1.4f * u / 2.5f : 1f;
            Vector3 cs = new Vector3(centerScale, centerScale, 1f);
            _notice.localScale = cs;
            _settings.localScale = cs;
            _banner.Rect.localScale = cs;

            // Vie et endurance : deux barres chiffrées dans le panneau.
            UiBox v = l[HudPart.Vitals];
            At(_vitals, v);
            float pad = 6f * u * (l.Phone ? 1f : 1.2f), rowH = (v.H - 3f * pad) / 2f;
            At(_healthTrack, pad, pad, v.W - 2f * pad, rowH);
            At(_enduranceTrack, pad, 2f * pad + rowH, v.W - 2f * pad, rowH);
            _healthText.Size = essential;
            _enduranceText.Size = essential;
            _shownHealth = _shownEndurance = -1;
            At(_signal, l[HudPart.Signal]);
            UiKit.Fill(_resonanceFill.rectTransform, 3f * u);
            _resonanceText.Size = essential;
            UiBox e = l[HudPart.Effects];
            At(_effects.Rect, e);
            _effects.Size = meta;
            _shownCharges = -1;

            // Cible : nom, barre chiffrée, puis altérations à gauche et coup annoncé à droite.
            UiBox t = l[HudPart.Target];
            At(_target, t);
            float tp = 6f * u * (l.Phone ? 1f : 1.2f), nameH = t.H * 0.32f, barH = t.H * 0.3f, lowH = t.H - nameH - barH - 2f * tp;
            At(_targetName.Rect, tp, tp * 0.5f, t.W - 2f * tp, nameH);
            _targetName.Size = essential;
            At(_targetTrack, tp, tp * 0.5f + nameH, t.W - 2f * tp, barH);
            _targetHealth.Size = meta;
            At(_targetStates.Rect, tp, tp + nameH + barH, t.W - 2f * tp, lowH);
            _targetStates.Size = meta;
            _chipText.Size = meta;
            _chipKey = int.MinValue;   // la plaque se replace à la largeur de son texte

            // Boussole : directions sur la bande, heure dessous ; l'état du monde (ou le minuteur) sous la boussole.
            UiBox c = l[HudPart.Compass];
            At(_compass, c);
            for (int i = 0; i < _marks.Length; i++)
            {
                At(_marks[i].Rect, 0f, 0f, 3f * essential, c.H * 0.58f, 0.5f, 0f);
                _marks[i].Size = i % 2 == 0 ? essential : meta;
                _marks[i].Value = UiTexts.Get(HudTextsV21.Compass[i]);
            }
            if (_signalLabel != null) _signalLabel.Value = UiTexts.Get(HudTextsV21.Resonance);
            At(_compassStrip, 0f, 0f, c.W, c.H * 0.56f);
            At(_compassSub.Rect, 0f, c.H * 0.56f, c.W, c.H * 0.44f);
            _compassSub.Size = meta;
            HourVeil();
            // V2.99 : les repères au-dessus de la bande, le nom du lieu à trouver au-dessus du sien.
            float pin = essential * 1.2f;
            At(_objectivePin.rectTransform, 0f, -pin * 0.95f, pin, pin, 0.5f, 0f);
            At(_destinationPin.rectTransform, 0f, -pin * 0.95f, pin * 0.85f, pin * 0.85f, 0.5f, 0f);
            At(_destinationText.Rect, 0f, -pin * 0.95f - meta * 1.4f, 10f * meta, meta * 1.4f, 0.5f, 0f);
            _destinationText.Size = meta;
            _clock.Size = essential;
            _clockSize = essential;
            PlaceClock();
            FitClock();

            // Mini-carte : la carte peinte au plus grand carré du cadre, le lieu sur sa bande basse ; sur PC, zone et heure dessous.
            UiBox m = l[HudPart.MiniMap];
            float side = Mathf.Min(m.W, m.H), k = side / (MapSize + 60f);
            At(_map, m.CenterX, m.CenterY, MapSize, MapSize, 0.5f, 0.5f);
            _map.localScale = new Vector3(k, k, 1f);
            FitPlace();
            // Revue Codex de la PR #279 : une seule ligne (le panneau de quête suit juste en dessous) ; le texte long rétrécit, puis se coupe avec « … ».
            At(_placeSub.Rect, m.X - m.W * 0.25f, m.Bottom + 4f * u, m.W * 1.5f, meta * 1.3f);
            _placeSubSize = meta;
            _placeSubWidth = m.W * 1.5f;
            FitPlaceSub();

            // Quête suivie : titre en or, étape, avancée et sa barre.
            UiBox q = l[HudPart.Quests];
            At(_quest, q);
            _questOpen = -1f;   // V3.26.1 : le pli se refait à la nouvelle taille
            float qp = 8f * u * (l.Phone ? 1f : 1.5f);
            At(_questTitle.Rect, qp, qp * 0.5f, q.W - 2f * qp, essential * 1.4f);
            _questTitle.Size = essential;
            At(_questStep.Rect, qp, qp * 0.5f + essential * 1.4f, q.W * 0.75f - qp, q.H - essential * 1.4f - 2f * qp);
            _questStep.Size = meta;
            At(_questProgress.Rect, q.W * 0.7f, qp * 0.5f + essential * 1.4f, q.W * 0.3f - qp, meta * 1.4f);
            _questProgress.Size = meta;
            At(_questBar, qp, q.H - qp - 3f * u, q.W - 2f * qp, 3f * u);

            // Annonces : trois lignes au plus, la plus récente en bas.
            UiBox a = l[HudPart.Toasts];
            At(_messages, a);
            _messagesHome = _messages.localPosition;
            _messagesPushed = false;   // la mise en page a remis les annonces à leur place
            float lineH = a.H / MaxToasts;
            _toastSize = Mathf.Min(l.Phone ? meta : body * 0.8f, lineH * 0.8f);
            for (int i = 0; i < MaxToasts; i++)
            {
                At(_toasts[i].Rect, HudLayoutV21.PlatePadding * 0.5f * u, i * lineH, a.W - HudLayoutV21.PlatePadding * u, lineH);
                _toasts[i].Size = _toastSize;
                _toastBackText[i] = null;   // le fond se replace à la prochaine annonce
            }

            // Course héroïque (PC) : le chrono en or, le palier visé, puis les règles.
            UiBox r = l[HudPart.Heroic];
            if (!r.IsEmpty)
            {
                At(_heroic, r);
                float rp = 12f * u, titleH = essential * 1.4f, rowH2 = (r.H - titleH - rp) / 2f;
                At(_heroicTitle.Rect, rp, rp * 0.5f, r.W - 2f * rp, titleH);
                _heroicTitle.Size = essential;
                At(_heroicGoal.Rect, rp, rp * 0.5f + titleH, r.W - 2f * rp, rowH2);
                _heroicGoal.Size = meta;
                At(_heroicRules.Rect, rp, rp * 0.5f + titleH + rowH2, r.W - 2f * rp, rowH2);
                _heroicRules.Size = meta;
            }

            // Aide : sous la vie, à la place du groupe ; agrandie sur téléphone (fenêtre à la demande, au-dessus du jeu).
            UiBox g = l[HudPart.Group];
            float helpScale = l.Phone ? 0.88f * u : 1f;
            _help.localScale = new Vector3(helpScale, helpScale, 1f);
            At(_help, g.X, Mathf.Min(g.Y, Mathf.Max(l.Safe.Y, l.Safe.Bottom - 318f * helpScale)), HelpKeys.PanelWidth, _help.sizeDelta.y);

            // Compétences : cases carrées aux places de la disposition.
            while (_shards.Count < 7) _shards.Add(BuildShard(_shards.Count));
            for (int i = 0; i < _shards.Count; i++)
            {
                Shard s = _shards[i];
                UiBox b = l.Skill(i);
                At(s.Node, b);
                float corner = Mathf.Max(meta, b.W * 0.24f);
                s.Timer.Size = b.W * 0.36f;
                s.Cost.Size = corner * 0.85f;
                At(s.Cost.Rect, b.W - 4f * u - b.W, 2f * u, b.W, corner);
                s.Key.Size = corner * 0.85f;
                At(s.Key.Rect, 4f * u, 2f * u, b.W, corner);
                s.ShownCost = -1;
                s.ShownTenths = -1;
            }
            _hintShown = null;   // l'indication se replace à son prochain affichage
        }

        // --- Mise à jour ------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Étape 3 : annonce d'un niveau gagné (« Niveau 5 », « Effet à ta prochaine halte ») : rayons de lumière qui tournent, titre doré
        /// qui grossit puis s'efface en trois secondes.
        /// </summary>
        public void LevelUp(int level, string detail)
        {
            _levelUpAge = 0f;
            _levelUpTitle.Value = string.Format(UiTexts.Get(HudTextsV21.Level), level);
            _levelUpSub.Value = detail ?? "";
            UiKit.Show(_levelUp, true);
            UiSounds.Play(UiCue.LevelUp);   // essai réaliste 7 : fanfare
        }

        /// <summary>Début d'une image : les étiquettes, textes flottants, repères et annonces se reposent depuis zéro.</summary>
        public void Begin(float deltaTime)
        {
            UiKit.Show(_canvas, true);
            _time += deltaTime;
            _plateCount = 0;
            _floatCount = 0;
            _markerCount = 0;
            _starCount = 0;
            _toastCount = 0;
            _labelCount = 0;
            _names.Begin();   // V3.25.7, V3.26.4
            _tags.Clear();
        }

        /// <summary>Cache toute l'interface en jeu (menus, salle d'attente, écran des talents, erreurs).</summary>
        public void Hide() => UiKit.Show(_canvas, false);

        /// <summary>
        /// V3.23.24 (essai en jeu du 19 décembre 2026 : « Entrer dans la Fosse » et « Engager », en haut de la colonne de droite du livre, sans
        /// effet) : quand <paramref name="clickable"/> est faux (livre ou arbre des Éclats ouvert), la toile du HUD ne reçoit plus aucun clic,
        /// quoi qu'elle montre (quête suivie, petite carte, ligne de l'état du monde, cadre de cible) : rien du HUD ne peut prendre un clic
        /// destiné à un écran posé dessus, même si l'ordre des toiles changeait un jour. Le HUD reste dessiné ; ses réglages (pause) restent
        /// cliquables hors du livre.
        /// </summary>
        public void Clickable(bool clickable)
        {
            if (_raycaster == null) _raycaster = _canvas.GetComponent<GraphicRaycaster>();
            if (_raycaster != null && _raycaster.enabled != clickable) _raycaster.enabled = clickable;
        }

        private GraphicRaycaster _raycaster;

        /// <summary>
        /// V2.99 (défaut 5 de l'essai du 3 décembre 2026 : sous le créateur, la vie, la quête et la petite carte restaient affichées) : cache
        /// l'interface du jeu (vie, compétences, cible, carte, quête, étiquettes, textes flottants) ; seul le centre (créateur, annonces) reste.
        /// </summary>
        public void Backdrop(bool hidden)
        {
            UiKit.Show(_screen, !hidden);
            UiKit.Show(_plates, !hidden);
            UiKit.Show(_floats, !hidden);
        }

        // --- Compagnons ------------------------------------------------------------------------------------------------------------

        private RectTransform _companion;
        private const int WaitingLines = 2;   // V3.23.1 : lignes du repli au plus (la session n'en donne pas davantage)
        private UiText _companionName, _companionOrder, _companionWaiting;   // V3.23.1 : la ligne grisée de ceux qui attendent
        private Image _bondTrack, _bondBar;
        private readonly Image[] _companionCases = new Image[6];
        private readonly UiText[] _companionLabels = new UiText[6];
        private int _companionPlaced = -1;

        /// <summary>
        /// Compagnons : panneau du compagnon choisi (nom, ordre en cours en toutes lettres, jauge de lien) et, menu ouvert, les six cases (cinq
        /// ordres et l'attaque à deux, chacune avec son mot ; « À deux » s'allume quand la jauge est pleine). Rien sans compagnon.
        /// </summary>
        public void Companions(IReadOnlyList<CompanionState> companions, int selected, bool menuOpen, string waiting = null,
            System.Func<string, string> names = null, string note = null)
        {
            // Revue de la PR #373 : le panneau est là dès qu'un compagnon combat OU qu'un autre attend au repli (une entrée retentée peut
            // faire attendre le corps du combattant : la ligne du repli se lit quand même).
            bool fighting = companions != null && companions.Count > 0, waits = !string.IsNullOrEmpty(waiting);
            // V3.23.3 (revue Codex de la PR #376) : un compagnon qui ne trouve pas de place (note) montre aussi le panneau, même seul.
            bool noted = !string.IsNullOrEmpty(note);
            bool shown = _layout != null && _layout.CompanionShown && (fighting || waits || noted);
            if (_companion == null)
            {
                if (!shown) return;
                _companion = UiKit.Node(_screen, "Compagnon");
                _companionFade = UiKit.Group(_companion);   // V3.26.1
                UiKit.Fill(Panel(_companion, "Cuir").rectTransform);
                _companionName = Text(_companion, "Nom", UiFace.Bold, UiV21Art.BrightGold, TextAnchor.MiddleLeft);
                _companionOrder = Text(_companion, "Ordre", UiFace.Body, UiV21Art.Parchment, TextAnchor.MiddleRight);
                _bondTrack = UiKit.Image(_companion, "Rail du lien", UiV21Art.Track, Color.white, Image.Type.Sliced);
                _bondBar = Filled(_bondTrack.transform, "Lien", UiV21Art.Gold, Image.FillMethod.Horizontal);
                UiKit.Fill(_bondBar.rectTransform, 2f);
                // V3.23.1 : sous l'en-tête, une ligne grisée par compagnon qui attend au point de repli (jamais une case : sans ordre).
                _companionWaiting = Text(_screen, "Compagnon au repli", UiFace.Body, UiKit.Alpha(UiV21Art.Parchment, 0.55f), TextAnchor.UpperLeft);
                _companionWaiting.Wraps = true;
                _waitingFade = UiKit.Group(_companionWaiting.Rect);
                for (int i = 0; i < 6; i++)
                {
                    _companionCases[i] = UiKit.Image(_screen, "Ordre " + (i + 1), UiV21Art.ButtonSprite, Color.white, Image.Type.Sliced);
                    _companionLabels[i] = Text(_companionCases[i].rectTransform, "Mot", UiFace.Bold, UiV21Art.Parchment, TextAnchor.MiddleCenter);
                    _companionLabels[i].Value = UiTexts.Get(HudTextsV21.CompanionActions[i]);
                    UiKit.Fill(_companionLabels[i].Rect, 2f);
                }
            }
            UiKit.Show(_companion, shown);
            for (int i = 0; i < 6; i++) UiKit.Show(_companionCases[i], shown && fighting && menuOpen);
            // V3.23.1 : la place sous l'en-tête est celle des cases ; elles ne sont là que menu ouvert, la ligne seulement menu fermé.
            UiKit.Show(_companionWaiting.Rect, shown && !menuOpen && waits);
            if (!shown) return;
            if (_companionPlaced != _layout.Version)
            {
                _companionPlaced = _layout.Version;
                HudLayoutV21 l = _layout;
                UiBox panel = l[HudPart.Companion], first = l.CompanionAction(0);
                float header = Mathf.Max(1f, first.Y - panel.Y - HudLayoutV21.Spacing * l.Unit * 0.5f), pad = 6f * l.Unit;
                At(_companion, panel.X, panel.Y, panel.W, header);
                float text = l.Font(HudFont.Meta);
                _companionName.Size = text;
                _companionOrder.Size = text;
                At(_companionName.Rect, pad, 0f, panel.W * 0.55f, header * 0.6f);
                At(_companionOrder.Rect, panel.W * 0.45f, 0f, panel.W * 0.55f - pad, header * 0.6f);
                At(_bondTrack, pad, header * 0.65f, panel.W - 2f * pad, Mathf.Max(3f, header * 0.25f));
                // Hauteur bornée : la place sous l'en-tête porte au plus WaitingLines lignes (la police rétrécit au besoin, jamais de débordement).
                float room = Mathf.Max(1f, panel.H - header);
                _companionWaiting.Size = Mathf.Min(text, room / (WaitingLines * 1.25f));
                At(_companionWaiting.Rect, panel.X + pad, panel.Y + header, panel.W - 2f * pad, room);
                for (int i = 0; i < 6; i++)
                {
                    At(_companionCases[i], l.CompanionAction(i));
                    _companionLabels[i].Size = l.LabelFont(l.CompanionAction(i)) * 0.8f;
                }
            }
            if (!fighting)
            {
                // Personne au combat (entrée retentée) : l'en-tête dit la note du compagnon qui ne trouve pas de place (V3.23.3, revue
                // Codex de la PR #376), sinon il est vide ; la ligne du repli parle dessous.
                _companionName.Value = noted ? note : "";
                _companionOrder.Value = "";
                _bondBar.fillAmount = 0f;
                _companionWaiting.Value = waiting ?? "";
                return;
            }
            CompanionState c = companions[Mathf.Clamp(selected, 0, companions.Count - 1)];
            // V3.26.1 : un ordre, un autre compagnon choisi ou un départ au repli remontre le panneau.
            int order = (((int)c.Order * 2 + (c.Down ? 1 : 0)) * 31 + selected) * 31 + companions.Count;
            if (order != _newsOrder || waiting != _newsWaiting)
            {
                _newsOrder = order;
                _newsWaiting = waiting;
                Presence.News(HudElement.Companion);
            }
            // Deux compagnons : le nom dit lequel est choisi (« 1/2 ») ; au doigt, le toucher passe au suivant (revue Codex de la PR #176).
            // V3.23.3 : le nom du compagnon (« Cendre »), jamais son identifiant de combattant (« cendre_v38 »).
            _companionName.Value = CompanionControls.Title(companions, selected, names, note);   // V3.23.3 : « · Cendre cherche une place près de toi »
            _companionOrder.Value = UiTexts.Get(c.Down ? HudTextsV21.CompanionDown : HudTextsV21.CompanionActions[(int)c.Order]);
            _bondBar.fillAmount = (float)c.Bond;
            if (!menuOpen && !string.IsNullOrEmpty(waiting)) _companionWaiting.Value = waiting;   // texte déjà fait par la session (gardé), sans allocation
            // La jauge pleine se lit aussi par le mot de la case « À deux », jamais par la couleur seule.
            _companionLabels[5].Value = UiTexts.Get(c.DuoReady ? HudTextsV21.CompanionDuoReady : HudTextsV21.CompanionActions[5]);
            _companionCases[5].color = c.DuoReady ? UiKit.Dawn : Color.white;
        }

        /// <summary>Clé de comparaison d'une liste d'altérations (sans allocation) : nombre et empreinte des identifiants.</summary>
        private static int StatesKey(IReadOnlyList<string> states)
        {
            int key = states.Count;
            for (int i = 0; i < states.Count; i++) key = key * 31 + (states[i]?.GetHashCode() ?? 0);
            return key;
        }

        private static string JoinStates(IReadOnlyList<string> states, string separator)
        {
            if (states.Count == 0) return "";
            var b = new System.Text.StringBuilder();
            for (int i = 0; i < states.Count; i++)
            {
                if (i > 0) b.Append(separator);
                b.Append(Labels.State(states[i]));
            }
            return b.ToString();
        }

        /// <summary>La vie, l'endurance, la Résonance, les Charges, les compétences, la garde et les altérations du joueur.</summary>
        public void Player(PlayerState state, float deltaTime)
        {
            CombatantView me = state.View;
            long health = me.Health ?? 0, maxHealth = System.Math.Max(1, me.MaxHealth ?? 1);
            float healthFraction = Mathf.Clamp01(health / (float)maxHealth);
            _healthFill.fillAmount = healthFraction;
            _enduranceFill.fillAmount = Mathf.Clamp01(me.Endurance / (float)System.Math.Max(1, me.MaxEndurance));
            _danger = me.IsDead || me.Health == null ? 0f : Mathf.Clamp01((0.3f - healthFraction) / 0.3f);
            bool resting = me.Rested && !me.IsDead && health < maxHealth;   // V3.16 : repos hors combat
            if (health != _shownHealth || maxHealth != _shownMaxHealth || resting != _shownResting)
            {
                _shownHealth = health;
                _shownMaxHealth = maxHealth;
                _shownResting = resting;
                _healthText.Value = UiTexts.Get(HudTextsV21.Health) + "  " + health + " / " + maxHealth
                    + (resting ? "  · " + UiTexts.Get(HudTextsV21.Resting) : "");
            }
            // V3.16 : au repos, la barre luit doucement (un battement de 2 s vers un rouge plus clair) ; sinon sa couleur d'origine.
            _restGlow = resting ? (_restGlow + deltaTime) % 2f : 0f;
            _healthFill.color = resting ? Color.Lerp(UiV21Art.Blood, RestGlowColor, 0.5f - 0.5f * Mathf.Cos(_restGlow * Mathf.PI)) : UiV21Art.Blood;
            if (me.Endurance != _shownEndurance || me.MaxEndurance != _shownMaxEndurance)
            {
                _shownEndurance = me.Endurance;
                _shownMaxEndurance = me.MaxEndurance;
                string label = UiTexts.Get(_layout.Phone ? HudTextsV21.EnduranceShort : HudTextsV21.Endurance);
                _enduranceText.Value = label + "  " + me.Endurance + " / " + me.MaxEndurance;
            }
            _resonanceFill.fillAmount = Mathf.Clamp01(me.Resonance / (float)System.Math.Max(1, state.ResonanceMax));
            if (me.Resonance != _shownResonance)
            {
                _shownResonance = me.Resonance;
                _resonanceText.Value = me.Resonance.ToString();
                Presence.News(HudElement.Resonance);   // V3.26.1
            }

            // Charges de Rempart : losanges sous la case de la Résonance (essai réaliste 7 : seulement avec au moins une Charge).
            int total = state.RampartChargesMax;
            ChargesShown = total > 0 && me.RampartCharges > 0;
            if (_chargesNode == null)
            {
                _chargesNode = UiKit.Fill(UiKit.Node(_screen, "Charges"));
                _chargesFade = UiKit.Group(_chargesNode);
            }
            while (_charges.Count < total) _charges.Add(UiKit.Image(_chargesNode, "Charge " + (_charges.Count + 1), UiKit.Sprite("losange_off"), Color.white));
            if (me.RampartCharges != _shownCharges || !ChargesShown)
            {
                UiBox sig = _layout[HudPart.Signal];
                float u = _layout.Unit, w = 10f * u, step = 12f * u;
                for (int i = 0; i < _charges.Count; i++)
                {
                    bool used = ChargesShown && i < total;
                    UiKit.Show(_charges[i], used);
                    if (!used) continue;
                    At(_charges[i], sig.X + i * step, sig.Bottom + 3f * u, w, w * 1.5f);
                    bool lit = i < me.RampartCharges;
                    _charges[i].sprite = UiKit.Sprite(lit ? "losange_on" : "losange_off");
                    _charges[i].color = lit ? Color.white : UiKit.Alpha(Color.white, 0.45f);
                }
                if (me.RampartCharges != _shownCharges) Presence.News(HudElement.Resonance);   // V3.26.1 : gagnée ou dépensée
                if (_shownCharges >= 0 && me.RampartCharges > _shownCharges) UiSounds.Play(UiCue.ChargeGained);
                _shownCharges = me.RampartCharges;
            }

            // Compétences : les six places actives (touches 1 à 6) puis l'ultime (R), chacune à sa place fixe (une place vide laisse un trou).
            while (_shards.Count < 7) _shards.Add(BuildShard(_shards.Count));
            for (int i = 0; i < _shards.Count; i++) UpdateShard(_shards[i], i == 6, i, state, me, deltaTime);

            // Garde : levée, parade, brisée ; récupération de parade en dixièmes de seconde ; puis les altérations.
            int guard = Contains(me.States, "guardBreak") ? 1 : me.ParryOpen ? 2 : me.Guarding ? 3 : state.ParryRecoverySeconds > 0 ? 4 : 5;
            int tenths = guard == 4 ? (int)System.Math.Ceiling(state.ParryRecoverySeconds * 10) : 0;
            int key = (guard * 1000 + tenths) * 7919 + StatesKey(me.States);
            if (key != _effectsKey)
            {
                _effectsKey = key;
                string g;
                switch (guard)
                {
                    case 1: g = UiTexts.Get(HudTextsV21.GuardBroken); _effects.Color = UiKit.Danger; break;
                    case 2: g = UiTexts.Get(HudTextsV21.ParryOpen); _effects.Color = UiV21Art.BrightGold; break;
                    case 3: g = UiTexts.Get(HudTextsV21.GuardUp); _effects.Color = UiKit.Teal; break;
                    case 4: g = string.Format(UiTexts.Get(HudTextsV21.ParryIn), (tenths / 10f).ToString("0.0")); _effects.Color = UiV21Art.Stamina; break;
                    default: g = UiTexts.Get(HudTextsV21.GuardIdle); _effects.Color = UiKit.Alpha(UiV21Art.Parchment, 0.7f); break;
                }
                _effects.Value = me.States.Count > 0 ? g + "  ·  " + JoinStates(me.States, " · ") : g;
            }
        }

        private static bool Contains(IReadOnlyList<string> list, string value)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] == value) return true;
            return false;
        }

        /// <summary>
        /// V2.88 (essai joué du 1er décembre 2026, défaut 15 : « clic sans effet ») : l'éclat de compétence affiché sous le point d'écran
        /// <paramref name="screen"/> (souris) : 0 à 5 pour les places, 6 pour l'ultime, -1 ailleurs ou sur un éclat caché (place vide).
        /// </summary>
        public int ShardAt(Vector2 screen)
        {
            for (int i = 0; i < _shards.Count; i++)
            {
                RectTransform node = _shards[i].Node;
                if (node == null || !node.gameObject.activeInHierarchy) continue;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(node, screen, null, out Vector2 local) && node.rect.Contains(local)) return i;
            }
            return -1;
        }

        private void UpdateShard(Shard shard, bool ultimatePlace, int index, PlayerState state, CombatantView me, float deltaTime)
        {
            SkillSlot slot = null;
            for (int i = 0; i < state.Slots.Count && slot == null; i++)
            {
                SkillSlot s = state.Slots[i];
                if (ultimatePlace ? s.IsUltimate : !s.IsUltimate && s.Slot == index) slot = s;
            }
            UiKit.Show(shard.Node, slot != null);
            if (slot == null) return;
            if (shard.SkillId != slot.SkillId)
            {
                shard.SkillId = slot.SkillId;
                shard.Icon.sprite = UiKit.Icon(IconName(slot.SkillId));
                shard.Icon.color = shard.Icon.sprite != null ? Color.white : new Color(0.25f, 0.3f, 0.4f);
                shard.LastRemaining = slot.RemainingSeconds;
                shard.Key.Value = slot.IsUltimate ? UiTexts.Get(HudTextsV21.UltimateKey) : (slot.Slot + 1).ToString();
            }
            if (slot.EnduranceCost != shard.ShownCost)
            {
                shard.ShownCost = slot.EnduranceCost;
                shard.Cost.Value = slot.EnduranceCost > 0 ? slot.EnduranceCost.ToString() : "";
            }
            bool cooling = slot.RemainingSeconds > 0.05 && slot.CooldownSeconds > 0;
            shard.Cooldown.fillAmount = cooling ? Mathf.Clamp01((float)(slot.RemainingSeconds / slot.CooldownSeconds)) : 0f;
            // Recharge : dixièmes sous 10 s, secondes au-dessus ; le texte n'est refait que quand ce qu'il montre change.
            int shown = !cooling ? -1 : slot.RemainingSeconds < 10 ? (int)System.Math.Ceiling(slot.RemainingSeconds * 10) : 1000 + (int)System.Math.Ceiling(slot.RemainingSeconds);
            if (shown != shard.ShownTenths)
            {
                shard.ShownTenths = shown;
                shard.Timer.Value = shown < 0 ? "" : shown < 1000 ? (shown / 10f).ToString("0.0") : (shown - 1000).ToString();
            }
            bool affordable = me.Endurance >= slot.EnduranceCost;
            bool ready = slot.Unavailable == null;
            shard.Dim.color = !ready && !cooling ? new Color(0.02f, 0.03f, 0.05f, 0.55f) : !affordable ? new Color(0.35f, 0f, 0.05f, 0.45f) : new Color(0f, 0f, 0f, 0f);
            shard.Cost.Color = affordable ? UiKit.Dawn : UiKit.Danger;
            // Lancée : la recharge repart (éclair bref) ; revenue : un liseré d'or passe (sans halo permanent, charte page 1).
            if (slot.RemainingSeconds > shard.LastRemaining + 0.2) shard.FlashAlpha = 0.9f;
            if (shard.LastRemaining > 0.05 && slot.RemainingSeconds <= 0.05)
            {
                shard.ReadyAlpha = 0.6f;
                UiSounds.Play(UiCue.SkillReady);
            }
            shard.LastRemaining = slot.RemainingSeconds;
            shard.FlashAlpha = Mathf.Max(0f, shard.FlashAlpha - deltaTime * 2.6f);
            shard.ReadyAlpha = Mathf.Max(0f, shard.ReadyAlpha - deltaTime * 2f);
            shard.Flash.color = UiKit.Alpha(Color.white, shard.FlashAlpha);
            shard.Ready.color = UiKit.Alpha(UiKit.Dawn, shard.ReadyAlpha);
        }

        /// <summary>Icône peinte d'une compétence d'après la fin de son identifiant (« skill.bastion.frappe_du_rempart »).</summary>
        public static string IconName(string skillId)
        {
            if (string.IsNullOrEmpty(skillId)) return null;
            int dot = skillId.LastIndexOf('.');
            return dot >= 0 ? skillId.Substring(dot + 1) : skillId;
        }

        /// <summary>La cible en haut de l'écran (null : rien).</summary>
        public void Target(OtherState target, float deltaTime)
        {
            UiKit.Show(_target, target != null);
            _targetShown = target != null;
            _announceShown = false;
            if (target == null)
            {
                UiKit.Show(_chip, false);
                _targetId = null;
                return;
            }
            CombatantView v = target.View;
            float fraction = 1f;
            long h = -1, max = -1;
            if (v.Health is long hh && v.MaxHealth is long mm && mm > 0)
            {
                h = hh;
                max = mm;
                fraction = Mathf.Clamp01(h / (float)max);
            }
            if (_targetId != target.Id)
            {
                _targetId = target.Id;
                _targetName.Value = DisplayNames.Of(target.Id);
                _chunk = fraction;
                _lastTargetFraction = -1f;
                _shownTargetHealth = _shownTargetMax = -2;
                _chipKey = _targetStatesKey = int.MinValue;
            }
            if (h != _shownTargetHealth || max != _shownTargetMax)
            {
                _shownTargetHealth = h;
                _shownTargetMax = max;
                _targetHealth.Value = max > 0 ? h + " / " + max : UiTexts.Get(HudTextsV21.Infinite);
            }
            // La part perdue reste claire un instant, puis rejoint la barre.
            if (fraction < _chunk - 0.001f)
            {
                _chunkHold += deltaTime;
                if (_chunkHold > 0.4f) _chunk = Mathf.MoveTowards(_chunk, fraction, deltaTime * 0.8f);
            }
            else
            {
                _chunk = fraction;
                _chunkHold = 0f;
            }
            _targetFill.fillAmount = fraction;
            _targetChunk.fillAmount = _chunk;
            if (_lastTargetFraction >= 0f && fraction < _lastTargetFraction - 0.0005f) _targetFlashAlpha = 0.65f;
            _lastTargetFraction = fraction;
            bool announced = v.NextAttack != null && target.NextAttackSeconds is double && !v.IsDead;
            UiKit.Show(_chip, announced);
            _announceShown = announced;
            if (announced)
            {
                double next = target.NextAttackSeconds ?? 0;
                bool unblockable = v.NextAttack.Unblockable;
                int key = (int)System.Math.Ceiling(next * 10) * 2 + (unblockable ? 1 : 0) + (v.NextAttack.Id?.GetHashCode() ?? 0) * 4099;
                if (key != _chipKey)
                {
                    _chipKey = key;
                    string seconds = string.Format(UiTexts.Get(HudTextsV21.Seconds), (System.Math.Ceiling(next * 10) / 10).ToString("0.0"));
                    _chipText.Value = DisplayNames.Attack(v.NextAttack.Id) + " · " + seconds + (unblockable ? " · " + UiTexts.Get(HudTextsV21.Unblockable) : "");
                    _chipText.Color = unblockable ? new Color(1f, 0.55f, 0.5f) : UiV21Art.BrightGold;
                    // Plaque à la largeur du texte (compte à rebours et « imparable » compris), dans sa ligne réservée.
                    UiBox an = _layout[HudPart.Announce];
                    float w = Mathf.Min(an.W, HudTextsV21.EstimateWidth(_chipText.Value, _layout.Font(HudFont.Meta)) + 16f * _layout.Unit);
                    At(_chip, an.CenterX - w / 2f, an.Y, w, an.H);
                }
                float urgency = Mathf.Clamp01(1f - (float)next / 2f);
                float pulse = 1f + 0.05f * urgency * Mathf.Sin(_time * 12f);
                _chip.rectTransform.localScale = new Vector3(pulse, pulse, 1f);
            }
            int statesKey = StatesKey(v.States);
            if (statesKey != _targetStatesKey)
            {
                _targetStatesKey = statesKey;
                _targetStates.Value = JoinStates(v.States, ", ");
            }
        }

        /// <summary>Étiquette au-dessus d'un combattant (position à l'écran en pixels réels, z négatif : derrière la caméra).</summary>
        /// <remarks>V3.26.4 : <paramref name="distance"/> du héros (m) ; ce qui se montre, et où, est choisi à la fin de l'image (<see cref="NameBoard"/>).</remarks>
        public void Overhead(Vector3 screen, OtherState other, bool isTarget, float distance = 0f)
        {
            // V3.23.20 (essai en jeu du 18 décembre 2026) : derrière la caméra, tout contre elle ou hors de l'écran, aucune étiquette (rien de
            // collé au bord) ; sur la ligne de l'état du monde ou du coup annoncé affichée, aucune non plus, sauf la plaque de la cible.
            if (!WorldLabels.OnScreen(screen.x, screen.y, screen.z, Screen.width, Screen.height)) return;
            WorldLabelRole role = isTarget ? WorldLabelRole.Target : WorldLabelRole.Name;
            float k = UiKit.ReferenceHeight / Mathf.Max(1, Screen.height);
            float px = screen.x * k, py = (Screen.height - screen.y) * k;
            if (PlateCovered(px, py, role, other.IsEnemy)) return;
            string shownName = DisplayNames.Of(other.Id);
            _names.Add(other.Id, shownName, px, py - (60f - PlateInk / 2f) * _worldScale, Mathf.Max(124f, (float)LabelLayout.TextWidth(shownName, 18f)) * _worldScale + NameGapX,
                PlateInk * _worldScale + NameGapY, distance, NameBoard.RoleOf(isTarget, other.IsEnemy, other.View.Health, other.View.MaxHealth), OffCentre(screen));
            _tags.Add(new NameTag { X = px, Y = py, Other = other, Role = role });
        }

        /// <summary>Écart d'un point au milieu de l'écran, en part de sa hauteur.</summary>
        private static float OffCentre(Vector3 screen) => (screen.x - Screen.width * 0.5f) / Mathf.Max(1, Screen.height);

        /// <summary>
        /// V2.95 (défaut 32) : une étiquette qui passerait sur la vie, la cible, la boussole, la carte ou les quêtes n'est pas montrée. Essai du 21 décembre 2026 :
        /// rien derrière la barre de compétences ni l'indication ; un compagnon s'efface sous une annonce.
        /// </summary>
        private bool PlateCovered(float px, float py, WorldLabelRole role, bool enemy)
        {
            if (CoversPanels(px, py) || TopLines(px, py, role)) return true;
            if (_layout == null) return false;
            float left = px - 90f * _worldScale, top = py - 60f * _worldScale, wide = 180f * _worldScale, high = 60f * _worldScale;
            return _layout.CoversBottom(left, top, wide, high) || !enemy && _layout.CoversToasts(left, top, wide, high);
        }

        private void DrawPlate(float px, float py, OtherState other, bool isTarget, float opacity)
        {
            if (_plateCount == _platePool.Count) _platePool.Add(BuildPlate());
            Plate plate = _platePool[_plateCount++];
            UiKit.Show(plate.Node, true);
            UiKit.Fade(plate.Fade, opacity);
            At(plate.Node, px, py, 180f, 60f, 0.5f, 1f);
            plate.Node.localScale = new Vector3(_worldScale, _worldScale, 1f);
            // Nom refait seulement quand l'étiquette change de combattant ou de rôle (cible ou non) : rien n'est alloué à chaque image.
            if (plate.Id != other.Id || plate.IsTarget != isTarget)
            {
                plate.Id = other.Id;
                plate.IsTarget = isTarget;
                string name = DisplayNames.Of(other.Id);
                plate.Name.Value = isTarget ? "» " + name : name;
                plate.Name.Color = isTarget ? UiKit.Dawn : UiKit.Ink;
            }
            CombatantView v = other.View;
            plate.Fill.fillAmount = v.Health is long h && v.MaxHealth is long max && max > 0 ? Mathf.Clamp01(h / (float)max) : 1f;
            bool telegraph = v.NextAttack != null && other.NextAttackSeconds is double && !v.IsDead;
            UiKit.Show(plate.Telegraph, telegraph);
            if (telegraph)
            {
                plate.Telegraph.fillAmount = 1f - Mathf.Clamp01((float)(other.NextAttackSeconds ?? 0) / 2f);
                plate.Telegraph.color = v.NextAttack.Unblockable ? UiKit.Danger : UiKit.Endurance;
            }
        }

        /// <summary>V2.95 (défaut 32) : une étiquette posée en (<paramref name="x"/>, <paramref name="y"/>) passerait-elle sur la vie, la cible, la boussole, la carte ou les quêtes ?</summary>
        private bool CoversPanels(float x, float y) =>
            _layout != null && _layout.CoversPanels(x - 90f * _worldScale, y - 60f * _worldScale, 180f * _worldScale, 120f * _worldScale);   // marge au-dessus et au-dessous

        /// <summary>
        /// V3.23.20 : la plaque posée en (<paramref name="x"/>, <paramref name="y"/>) (180 × 60, bas en y) passerait-elle sur la ligne de
        /// l'état du monde ou du coup annoncé affichée, ou au-dessus du haut de l'écran ? Sa taille exacte, sans marge.
        /// </summary>
        private bool TopLines(float x, float y, WorldLabelRole role) =>
            _layout != null && _layout.CoversTopLines(x - 90f * _worldScale, y - 60f * _worldScale, 180f * _worldScale, 60f * _worldScale, role);

        private Plate BuildPlate()
        {
            var plate = new Plate { Node = UiKit.Node(_plates, "Étiquette") };
            plate.Fade = UiKit.Group(plate.Node);
            plate.Name = UiText.Create(plate.Node, "Nom", UiFace.Bold, 18f, UiKit.Ink, TextAnchor.MiddleCenter, 8f, true);
            At(plate.Name.Rect, 90f, 0f, 220f, 22f, 0.5f, 0f);
            At(UiKit.Image(plate.Node, "Rail", UiV21Art.Track, Color.white, Image.Type.Sliced), 90f, 24f, 124f, 12f, 0.5f, 0f);
            plate.Fill = Filled(plate.Node, "Vie", UiV21Art.Blood, Image.FillMethod.Horizontal);
            At(plate.Fill, 90f, 26f, 120f, 8f, 0.5f, 0f);
            plate.Telegraph = Filled(plate.Node, "Coup annoncé", UiKit.Endurance, Image.FillMethod.Horizontal);
            At(plate.Telegraph, 90f, 40f, 120f, 5f, 0.5f, 0f);
            return plate;
        }

        /// <summary>Texte flottant (retour de combat : dégâts, critiques, soins) : position à l'écran, couleur, âge de 0 (naissance) à 1 (effacé).</summary>
        /// <remarks><paramref name="news"/> : un grand écrit (haut fait, avis) reste sous la boussole et les annonces (HudLayoutV21.NewsHeight).</remarks>
        public void Floating(Vector3 screen, string text, Color color, float age, bool news = false, float size = 1f)
        {
            if (screen.z < WorldLabels.MinDepth) return;   // V3.23.20 : tout contre la caméra, projection sans valeur
            if (_floatCount == _floatPool.Count)
            {
                UiText t = UiText.Create(_floats, "Retour", UiFace.Title, 30f, Color.white, TextAnchor.MiddleCenter, 2f);
                t.Outline(new Color(0.02f, 0.03f, 0.04f), 0.15f);
                _floatPool.Add(t);
            }
            UiText f = _floatPool[_floatCount++];
            f.Show(true);
            float k = UiKit.ReferenceHeight / Mathf.Max(1, Screen.height);
            float y = (Screen.height - screen.y) * k;
            if (news && _layout != null) y = _layout.NewsHeight(y, 40f * _worldScale);
            At(f.Rect, screen.x * k, y, 360f, 40f, 0.5f, 0.5f);
            f.Value = text;
            f.Color = UiKit.Alpha(color, Mathf.Clamp01(1f - age));
            float pop = (age < 0.12f ? 1f + 1.6f * (0.12f - age) : 1f) * _worldScale * size;   // V3.27.0 : un coup lourd s'écrit plus gros
            f.Rect.localScale = new Vector3(pop, pop, 1f);
        }

        /// <summary>Sous-lot V2.12.6 : taille de police et hauteur (unités de l'interface) d'une étiquette de repère.</summary>
        public const float LabelFont = 19f, LabelHeight = 26f;

        /// <summary>Sous-lot V2.12.6 : unités de l'interface par pixel de l'écran.</summary>
        public static float LabelScale => UiKit.ReferenceHeight / Mathf.Max(1, Screen.height);

        /// <summary>Nom d'un PNJ, d'un point sûr ou d'un nœud de récolte au-dessus de lui (position à l'écran en pixels réels).</summary>
        /// <remarks>
        /// V3.26.4 : <paramref name="role"/> : de quoi est ce nom ; <paramref name="key"/> : de qui (une seule fois à l'écran) ; <paramref name="distance"/> du
        /// héros (m) ; <paramref name="place"/> : où il est, dans le monde. Ce qui se montre, et où, est choisi à la fin de l'image (<see cref="NameBoard"/>).
        /// </remarks>
        public void Label(Vector3 screen, string text, Color color, NameRole role, string key = null, float distance = 0f, Vector3? place = null)
        {
            // V3.23.20 (essai en jeu du 18 décembre 2026 : le titre « Lame de la Guilde » du héros sur la ligne de l'état du monde, collé en
            // haut au milieu caméra rapprochée) : derrière la caméra, tout contre elle ou hors de l'écran, aucune étiquette ; et rien sur la
            // ligne de l'état du monde ni du coup annoncé quand elles sont affichées, ni coupé par le haut (HudLayoutV21.CoversTopLines), sauf
            // une bulle de paroles (<see cref="NameRole.Speech"/>).
            if (!WorldLabels.OnScreen(screen.x, screen.y, screen.z, Screen.width, Screen.height)) return;
            // V2.99 (défaut 15 de l'essai du 3 décembre 2026 : « Maëlle, la forgeronne · à la forge », « Forge de Maëlle » à moitié sous le cadre
            // de la vie et sous la boussole) : comme les étiquettes des combattants, une étiquette de la scène qui passerait sur un panneau (vie,
            // cible, boussole, carte, quête) n'est pas montrée, plutôt que coupée à moitié.
            float lk = UiKit.ReferenceHeight / Mathf.Max(1, Screen.height);
            float lx = screen.x * lk, ly = (Screen.height - screen.y) * lk - 16f;
            float lw = Mathf.Min(400f, (float)LabelLayout.TextWidth(text, LabelFont));
            // V3.07 (défaut 8 de l'essai joué du 8 décembre 2026 : « …NTIE DE MAËLLE ») : l'étiquette d'un PNJ près du bord reste entière
            // dans l'écran (décalée vers l'intérieur ; largeur comptée un peu large, les capitales grasses dépassent l'estimation). Les noms
            // des PNJ sont déjà décalés de même avant leur mise en place (WorldMarkers.Labels) : ici, rien ne bouge plus pour eux.
            double kept = LabelLayout.KeepInside(lx, lw * LabelLayout.EdgeWidthFactor, Screen.width * lk, LabelLayout.EdgeMargin);
            if (double.IsNaN(kept)) return;
            lx = (float)kept;
            WorldLabelRole kind = role == NameRole.Speech ? WorldLabelRole.Speech : WorldLabelRole.Name;
            float lh = LabelHeight;
            if (role == NameRole.Speech && text != null && text.IndexOf('\n') >= 0)   // V3.30.1 : une bulle de deux lignes monte d'une ligne
            {
                lh *= 2f;
                ly -= LabelHeight / 2f;
            }
            if (LabelCovered(lx, ly, lw, kind)) return;
            _names.Add(key, text, lx, ly, LabelLayout.TextWidth(text, LabelFont) + NameGapX, lh + NameGapY, distance, role, OffCentre(screen),
                place.HasValue ? place.Value.x : double.NaN, place.HasValue ? place.Value.z : double.NaN);
            _tags.Add(new NameTag { X = lx, Y = ly, Text = text, Color = color, Role = kind });
        }

        /// <summary>
        /// Le nom de largeur <paramref name="lw"/> passerait-il sur un panneau ou une ligne du haut ? Essai du 21 décembre 2026 : ni nom ni bulle derrière la barre
        /// de compétences ou l'indication ; un nom s'efface sous une annonce.
        /// </summary>
        private bool LabelCovered(float lx, float ly, float lw, WorldLabelRole kind)
        {
            if (_layout == null) return false;
            float left = lx - lw / 2f, top = ly - LabelHeight / 2f;
            return _layout.CoversPanels(left, top, lw, LabelHeight) || _layout.CoversTopLines(left, top, lw, LabelHeight, kind) || _layout.CoversBottom(left, top, lw, LabelHeight)
                || kind != WorldLabelRole.Speech && _layout.CoversToasts(left, top, lw, LabelHeight);
        }

        private void DrawLabel(float lx, float ly, string text, Color color)
        {
            if (_labelCount == _labelPool.Count)
            {
                UiText t = UiText.Create(_plates, "Nom", UiFace.Bold, LabelFont, Color.white, TextAnchor.MiddleCenter, 8f, true);
                t.Outline(new Color(0.02f, 0.03f, 0.04f, 0.9f), 0.18f);
                _labelPool.Add(t);
            }
            UiText label = _labelPool[_labelCount++];
            label.Show(true);
            At(label.Rect, lx, ly, 400f, LabelHeight, 0.5f, 0.5f);
            label.Value = text;
            label.Color = color;
        }

        /// <summary>
        /// État du monde (aventure : événement en cours, cicatrice du Seuil) sous la boussole, ou minuteur de l'entraînement à la place de la
        /// boussole ; null : caché.
        /// </summary>
        public void Clock(string text)
        {
            _clock.Show(!string.IsNullOrEmpty(text));
            _clockShown = !string.IsNullOrEmpty(text);
            if ((text ?? "") == _clock.Value) return;
            _clock.Value = text;
            FitClock();
        }

        private string _placeSubText = "", _placeText = "";

        /// <summary>
        /// Essai du 21 décembre 2026 (« Forêt des Loups profonde · niveau 15+ » sortait de son cadre des deux côtés) : la plaque du lieu suit son
        /// texte (<see cref="HudLayoutV21.PlaceFor"/>) ; refaite quand le texte ou la disposition change.
        /// </summary>
        private void FitPlace()
        {
            UiBox box = _layout.PlaceFor(_placeText, out PlateFit fit);
            At(_placePlate, box);
            _place.Size = fit.Size;
            _place.Wraps = fit.Lines > 1;
            _place.Value = fit.Text;
        }

        /// <summary>
        /// Essai du 21 décembre 2026 : le panneau de la course héroïque (chrono, palier visé, règles), sous la quête suivie ; null : caché. Rend
        /// faux si la disposition n'a pas de place pour lui (téléphone) : sa ligne courte passe alors par <see cref="Clock"/>.
        /// </summary>
        public bool Heroic(HeroicRunView run)
        {
            bool room = _layout != null && !_layout[HudPart.Heroic].IsEmpty;
            _heroicShown = room && run != null;
            UiKit.Show(_heroic, _heroicShown);
            if (_heroicShown)
            {
                _heroicTitle.Value = run.Title;
                _heroicGoal.Value = run.Goal;
                _heroicRules.Value = run.Rules;
            }
            return room;
        }

        /// <summary>
        /// Revue Codex de la PR #279 : la ligne sous la carte (« Égouts du Bourg : grand collecteur · Grand marché… ») tient dans sa place :
        /// plus petite, puis coupée avec « … », sur une seule ligne (<see cref="TextFit"/>).
        /// </summary>
        private void FitPlaceSub()
        {
            if (_placeSubWidth <= 0f) { _placeSub.Value = _placeSubText; return; }
            // Une seule ligne : rétrécit jusqu'à la plus petite taille lisible (jamais de retour à la ligne : le panneau de quête est dessous).
            float size = TextFit.OneLine(_placeSubText, _placeSubWidth, _placeSubSize);
            _placeSub.Size = size;
            _placeSub.Wraps = false;
            _placeSub.Value = TextFit.Clip(_placeSubText, _placeSubWidth, size, 1);
        }

        /// <summary>
        /// V2.66 (essai automatique du 29 novembre 2026 : « Grand marché sur la place… » coupé au bord de l'écran) : l'état du monde tient
        /// dans sa ligne (plus petit, ou sur deux lignes) ; refait quand le texte ou la disposition change.
        /// </summary>
        private void FitClock()
        {
            UiBox box = _compassShown ? _layout[HudPart.WorldState] : _layout[HudPart.Compass];
            if (box.W <= 0f) return;
            // Relecture : sur téléphone la ligne ne fait que 22 de haut, deux lignes en sortiraient ; le texte y rétrécit sur une seule ligne.
            bool twoLines = box.H >= 1.6f * _clockSize;
            (float size, bool wrap) = TextFit.Fit(_clock.Value, box.W, _clockSize, twoLines ? _clockSize * 0.75f : TextFit.Smallest, _clockSize * 0.75f);
            _clock.Size = size;
            _clock.Wraps = wrap;
            WorldVeil();   // V3.27.1
        }

        /// <summary>V3.27.1 : le voile de l'heure, à la largeur de son texte.</summary>
        private void HourVeil()
        {
            UiBox c = _layout[HudPart.Compass];
            float width = HudPlates.VeilWidth(_compassSub.Value, _layout.Font(HudFont.Meta), c.W);
            UiKit.Show(_hourVeil, width > 0f);
            if (width > 0f) At(_hourVeil, (c.W - width) / 2f, c.H * 0.56f, width, c.H * 0.46f);
        }

        /// <summary>V3.27.1 : le voile de l'état du monde (ou du minuteur), à la largeur de son texte ; rien sans texte.</summary>
        private void WorldVeil()
        {
            UiBox box = _compassShown ? _layout[HudPart.WorldState] : _layout[HudPart.Compass];
            float width = _clockShown ? HudPlates.VeilWidth(_clock.Value, _clockSize, box.W) : 0f;
            UiKit.Show(_worldVeil, width > 0f);
            if (width > 0f) At(_worldVeil, box.CenterX - width / 2f, box.Y, width, Mathf.Min(box.H, _layout[HudPart.WorldState].H));
        }

        private void PlaceClock()
        {
            // Revue Codex de la PR #161 : l'état du monde a sa ligne réservée (HudPart.WorldState), qui ne touche ni la boussole ni les annonces ;
            // sans boussole (entraînement), le minuteur prend la place de celle-ci.
            UiBox box = _compassShown ? _layout[HudPart.WorldState] : _layout[HudPart.Compass];
            At(_clock.Rect, box.X, box.Y, box.W, Mathf.Min(box.H, _layout[HudPart.WorldState].H));
        }

        /// <summary>Annonce (butin, quête, refus…) sous la boussole ; trois au plus, les plus récentes, la dernière en bas.</summary>
        public void Message(string text)
        {
            if (_toastCount < MaxToasts) _toastValues[_toastCount++] = text;
            else
            {
                for (int i = 1; i < MaxToasts; i++) _toastValues[i - 1] = _toastValues[i];
                _toastValues[MaxToasts - 1] = text;
            }
        }

        /// <summary>
        /// Aventure : la carte peinte centrée sur le joueur (nord en haut), ses repères, le lieu, la zone et l'heure, la boussole, la quête
        /// suivie. <paramref name="shown"/> faux : un écran de l'aventure ou un dialogue est ouvert (carte, boussole et quête se cachent).
        /// <paramref name="drawerOpen"/> : le tiroir « Plus » des commandes au doigt couvre la quête. V3.00 (essai sur le PC du 3 décembre 2026 :
        /// au combat, le héros se tournait vers sa cible et la boussole tournait alors que la vue ne bougeait pas) : la boussole et ses repères
        /// suivent la vue (<paramref name="viewYaw"/>, l'orientation de la caméra) ; la flèche de la petite carte garde celle du héros.
        /// </summary>
        public void Adventure(AdventureSession a, IReadOnlyList<MapEnemy> enemies, double facingYaw, bool shown, bool drawerOpen = false, double? viewYaw = null)
        {
            bool on = a != null && shown;
            double view = viewYaw ?? facingYaw;
            UiKit.Show(_map, on);
            UiKit.Show(_placePlate, on);
            _placeSub.Show(on && !_layout.Phone);
            Compass(on, view);
            bool quest = on && !drawerOpen;
            if (!quest) UiKit.Show(_quest, false);
            if (!on) return;
            AdventureMap map = a.Map;
            // Sous-lot V2.28c : pendant qu'une nouvelle fenêtre se peint, l'image précédente reste montrée (placée d'après sa propre carte).
            Texture2D painted = PaintedMap.Shown(map, out AdventureMap paintedMap);
            // Centre de la carte à chaque image sans liste ; les repères (liste construite par la session) sont relus 4 fois par seconde.
            if (!a.TryPlayerPosition(out double cx, out double cz))
            {
                cx = (map.MinX + map.MaxX) / 2;
                cz = (map.MinZ + map.MaxZ) / 2;
            }
            if (_mapMarkers == null || !ReferenceEquals(_markersSession, a) || _time >= _markersAt)
            {
                _mapMarkers = a.MapMarkers();
                _awaited = a.AwaitedNpc;   // V3.26.1 : le PNJ utile à la quête, au même rythme
                _markersSession = a;
                _markersAt = _time + MarkersPeriod;
            }
            _mapImage.texture = painted;
            _mapImage.color = painted != null ? Color.white : UiKit.Night;
            _mapImage.uvRect = PaintedMap.Window(paintedMap, cx, cz, MapRadius);
            _you.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -(float)facingYaw);
            for (int i = 0; i < enemies.Count; i++)
            {
                MapEnemy e = enemies[i];
                Marker("repere_ennemi", e.X - cx, e.Z - cz, e.Boss ? 16f : 11f, e.Boss ? new Color(0.78f, 0.45f, 1f) : Color.white, false);
            }
            for (int i = 0; i < _mapMarkers.Count; i++)
            {
                MapMarker m = _mapMarkers[i];
                switch (m.Kind)
                {
                    case MapMarkerKind.Npc: Marker("repere_rond", m.X - cx, m.Z - cz, 11f, Color.white, false); break;
                    case MapMarkerKind.SafePoint: Marker("repere_rond", m.X - cx, m.Z - cz, 13f, UiKit.Teal, false); break;
                    case MapMarkerKind.Workshop: Marker("repere_rond", m.X - cx, m.Z - cz, 12f, UiKit.Dawn, false); break;
                    case MapMarkerKind.Node: Marker("repere_rond", m.X - cx, m.Z - cz, 7f, new Color(0.65f, 0.95f, 0.55f), false); break;
                    case MapMarkerKind.Door: Marker("repere_rond", m.X - cx, m.Z - cz, 10f, new Color(0.95f, 0.66f, 0.28f), false); break;   // intérieurs
                    case MapMarkerKind.Objective: Marker("repere_objectif", m.X - cx, m.Z - cz, 22f, Color.white, true); break;
                    case MapMarkerKind.Destination: Marker("repere_objectif", m.X - cx, m.Z - cz, 18f, UiV21Art.BrightGold, true); break;   // V2.99 (défaut 22)
                    // V3.23.12 (essai du 15 décembre 2026) : le Grand Solitaire présent, au bord de la mini-carte s'il est loin.
                    case MapMarkerKind.WorldBoss: Marker("repere_ennemi", m.X - cx, m.Z - cz, 20f, WorldBossColor, true); break;
                }
            }
            for (int i = _markerCount; i < _markerPool.Count; i++) UiKit.Show(_markerPool[i], false);
            for (int i = _starCount; i < _starPool.Count; i++) UiKit.Show(_starPool[i], false);
            _you.rectTransform.SetAsLastSibling();
            CompassPins(view, cx, cz);
            string label = a.PlaceLabel;   // sous-lot V1.8 : niveau des créatures du lieu (zones en mélange)
            if (label != _placeText)
            {
                _placeText = label;
                Presence.News(HudElement.Place);   // V3.26.1 : on lit le nom du lieu en y entrant
                FitPlace();
            }
            // Zone, heure, fête (V2.10) et grand jour de marché (V2.14) : texte refait seulement quand l'un d'eux change.
            string zone = a.ZoneName, time = a.TimeOfDay, festival = a.FestivalText, market = a.MarketLine;
            // Sous-lot F6 : le réconfort d'un plat de fête, à la suite de la fête.
            string comfort = a.ComfortText;
            if (comfort != null) festival = festival != null ? festival + " · " + comfort : comfort;
            // V3.24.7 : la Nuit Rouge annoncée (« Nuit Rouge demain soir, 19 h ») ou en cours, à la suite.
            string moon = a.MoonLine;
            if (moon != null) festival = festival != null ? festival + " · " + moon : moon;
            // V3.26.1 : du nouveau à lire si la zone, la fête (réconfort, Nuit Rouge) ou l'état du marché change ; ni l'heure seule, ni les criées
            // de la place, qui se suivent sans arrêt.
            int stalls = (int)a.MarketPhaseNow;
            if (zone != _subZone || festival != _subFestival || stalls != _newsMarket)
            {
                _newsMarket = stalls;
                Presence.News(HudElement.Place);
            }
            if (zone != _subZone || time != _subTime || festival != _subFestival || market != _subMarket)
            {
                _subZone = zone;
                _subTime = time;
                _subFestival = festival;
                _subMarket = market;
                _placeSubText = zone + (festival != null ? " · " + festival : "") + (market != null ? " · " + market : "");
                FitPlaceSub();
                _compassSub.Value = time;
                HourVeil();
            }

            // Sous-lot V1.6 : la quête suivie (choisie dans le journal), sinon la première principale en cours.
            JournalEntry followed = quest ? a.Followed : null;
            // V2.86 : la bulle d'étape de l'ouverture dit déjà l'étape du réveil ; la quête suivie ne la répète pas.
            if (followed != null && followed.Id == EdS.World.StoryConversions.Opening && a.OpeningStepShown) followed = null;
            News(a, followed);   // V3.26.1
            UiKit.Show(_quest, followed != null);
            if (followed != null)
            {
                _questTitle.Value = followed.Name;
                _questStep.Value = followed.Step ?? "";
                if (followed.Progress != _shownProgress || _shownProgress == null)
                {
                    // Avancée « 1 / 3 » relue seulement quand elle change (Progress découpe le texte).
                    _shownProgress = followed.Progress;
                    _questProgress.Value = followed.Progress ?? "";
                    _questBar.fillAmount = Progress(followed.Progress);
                    UiKit.Show(_questBar, followed.Progress != null);
                }
            }
        }

        /// <summary>
        /// V2.99 (défauts 7 et 22 de l'essai du 3 décembre 2026) : sur la boussole, au-dessus de la bande, le repère de l'objectif de la quête
        /// suivie et celui du lieu à trouver (le Bourg d'Aube tant qu'il n'est pas découvert, décision de Damien du 3 décembre), dans leur direction ;
        /// hors des 80° de devant, au bord de la bande, du côté où se tourner.
        /// </summary>
        private void CompassPins(double facingYaw, double x, double z)
        {
            MapMarker objective = null, destination = null;
            for (int i = 0; i < _mapMarkers.Count; i++)
            {
                MapMarker m = _mapMarkers[i];
                if (m.Kind == MapMarkerKind.Objective && objective == null) objective = m;
                else if (m.Kind == MapMarkerKind.Destination && destination == null) destination = m;
            }
            UiBox c = _layout[HudPart.Compass];
            float half = c.W / 2f, reach = half - 2f * _layout.Font(HudFont.Essential);
            float toObjective = Pin(_objectivePin.rectTransform, objective, facingYaw, x, z, half, reach);
            float toDestination = Pin(_destinationPin.rectTransform, destination, facingYaw, x, z, half, reach);
            // Essai sur le PC du 3 décembre 2026 : deux repères au même bord (tous deux hors des 80° de devant, du même côté) ne se recouvrent
            // plus ; celui du lieu à trouver se met à côté, vers le milieu.
            if (Mathf.Abs(toObjective) >= PinEdge && Mathf.Abs(toDestination) >= PinEdge && Mathf.Sign(toObjective) == Mathf.Sign(toDestination))
            {
                RectTransform pin = _destinationPin.rectTransform;
                pin.anchoredPosition = new Vector2(pin.anchoredPosition.x - Mathf.Sign(toDestination) * pin.sizeDelta.x * 1.2f, pin.anchoredPosition.y);
            }
            if (destination != null && destination.Name != _destinationShown)
            {
                _destinationShown = destination.Name;
                _destinationText.Value = destination.Name;
            }
            // Le nom du lieu à trouver se tait pendant que le cadre de la cible ou le coup annoncé occupent le dessus de la boussole.
            bool busy = _target.gameObject.activeSelf || _chip.gameObject.activeSelf;
            _destinationText.Show(destination != null && !busy);
            if (destination != null)
                _destinationText.Rect.anchoredPosition = new Vector2(_destinationPin.rectTransform.anchoredPosition.x, _destinationText.Rect.anchoredPosition.y);
        }

        /// <summary>V3.23.12 : couleur du repère d'un boss du monde (le violet des chefs, plus vif).</summary>
        public static readonly Color WorldBossColor = new Color(0.85f, 0.4f, 1f);

        /// <summary>Écart (degrés) de la direction de devant au-delà duquel un repère de la boussole reste au bord de la bande.</summary>
        private const float PinEdge = 80f;

        /// <summary>Place un repère sur la boussole ; rend l'écart (degrés, borné à ± <see cref="PinEdge"/>), ou NaN s'il n'est pas montré.</summary>
        private static float Pin(RectTransform pin, MapMarker m, double facingYaw, double x, double z, float half, float reach)
        {
            bool shown = m != null && ((m.X - x) * (m.X - x) + (m.Z - z) * (m.Z - z)) > 4.0;   // pas sur soi
            UiKit.Show(pin, shown);
            if (!shown) return float.NaN;
            float bearing = (float)(System.Math.Atan2(m.X - x, m.Z - z) * 180.0 / System.Math.PI);
            float delta = Mathf.Clamp(Angle(bearing - (float)facingYaw), -PinEdge, PinEdge);
            pin.anchoredPosition = new Vector2(half + delta / PinEdge * reach, pin.anchoredPosition.y);
            return delta;
        }

        /// <summary>Boussole (aventure) : les huit directions glissent sur la bande selon l'orientation du personnage (0° : nord, sens horaire).</summary>
        private void Compass(bool shown, double facingYaw)
        {
            UiKit.Show(_compass, shown);
            if (shown != _compassShown)
            {
                _compassShown = shown;
                PlaceClock();
                FitClock();
            }
            if (!shown) return;
            UiBox c = _layout[HudPart.Compass];
            float half = c.W / 2f, reach = half - 2f * _layout.Font(HudFont.Essential);
            for (int i = 0; i < _marks.Length; i++)
            {
                float delta = Angle(i * 45f - (float)facingYaw);
                bool visible = Mathf.Abs(delta) <= 80f;
                _marks[i].Show(visible);
                if (visible) _marks[i].Rect.anchoredPosition = new Vector2(half + delta / 80f * reach, 0f);
            }
        }

        /// <summary>Angle ramené entre -180 et 180 degrés.</summary>
        private static float Angle(float degrees)
        {
            float a = degrees % 360f;
            if (a > 180f) a -= 360f;
            else if (a < -180f) a += 360f;
            return a;
        }

        /// <summary>Avancée « 1/3 » ou « 1 / 3 » en fraction (0 si illisible).</summary>
        public static float Progress(string progress)
        {
            if (string.IsNullOrEmpty(progress)) return 0f;
            string[] parts = progress.Replace(" ", "").Split('/');
            if (parts.Length != 2 || !int.TryParse(parts[0], out int done) || !int.TryParse(parts[1], out int total) || total <= 0) return 0f;
            return Mathf.Clamp01(done / (float)total);
        }

        private void Marker(string sprite, double dx, double dz, float size, Color color, bool clampToEdge)
        {
            float px = (float)(dx / MapRadius) * (MapSize / 2f), py = (float)(dz / MapRadius) * (MapSize / 2f);
            float r = Mathf.Sqrt(px * px + py * py), limit = MapSize / 2f - 18f;
            if (r > limit)
            {
                if (!clampToEdge) return;
                px *= limit / r;
                py *= limit / r;
            }
            // V3.26.1 : ce qui reste au bord de la carte (objectif, lieu à trouver, boss du monde) garde toute sa force quand la carte s'efface.
            List<Image> pool = clampToEdge ? _starPool : _markerPool;
            int used = clampToEdge ? _starCount++ : _markerCount++;
            if (used == pool.Count) pool.Add(UiKit.Image(clampToEdge ? _stars : _markers, "Repère", null, Color.white));
            Image marker = pool[used];
            UiKit.Show(marker, true);
            marker.sprite = UiKit.Sprite(sprite);
            marker.color = color;
            At(marker, MapSize / 2f + px, MapSize / 2f - py, size, size, 0.5f, 0.5f);
        }

        /// <summary>
        /// L'aide des touches (H) : titre (mode et lieu ou scénario), contexte (build, caméra) et une ligne par touche (<see cref="HelpKeys"/>).
        /// </summary>
        public void Help(bool shown, string title, string context, IReadOnlyList<HelpKey> rows)
        {
            UiKit.Show(_help, shown);
            if (!shown) return;
            _helpTitle.Value = title;
            _helpContext.Value = context;
            if (ReferenceEquals(rows, _helpRows)) return;
            _helpRows = rows;
            while (_helpPlates.Count < rows.Count) HelpRow(_helpPlates.Count);
            for (int i = 0; i < _helpPlates.Count; i++)
            {
                bool used = i < rows.Count;
                UiKit.Show(_helpPlates[i], used);
                _helpLabels[i].Show(used);
                if (!used) continue;
                _helpKeys[i].Value = rows[i].Key;
                _helpLabels[i].Value = rows[i].Action;
                (float size, bool wrap) = HelpKeys.LabelFit(rows[i].Action);
                _helpLabels[i].Size = size;
                _helpLabels[i].Wraps = wrap;
                _helpKeys[i].Size = rows[i].Key.Length > 7 ? 12f : 14f;
            }
            _help.sizeDelta = new Vector2(HelpKeys.PanelWidth, 92f + 30f * ((rows.Count + 1) / 2));
        }

        /// <summary>
        /// Textes du centre : bandeau (« Pause »), annonce dans un panneau (défaite, fin de la session), indication d'action en bas
        /// (« F : parler à Maëlle »), à sa place de la maquette. Null : rien.
        /// </summary>
        public void Center(string banner, string notice, string hint)
        {
            _banner.Show(!string.IsNullOrEmpty(banner));
            _banner.Value = banner;
            UiKit.Show(_notice, !string.IsNullOrEmpty(notice));
            if (notice != _noticeShown)
            {
                // Essai du 22 décembre 2026 : le cadre a une vraie marge, le texte passe sur deux lignes (HudPlates.Notice).
                _noticeShown = notice;
                PlateFit plate = HudPlates.Notice(notice);
                At(_notice, 450f, 470f, plate.Width, 170f, 0.5f, 0.5f);
                _noticeText.Size = plate.Size;
                _noticeText.Wraps = plate.Lines > 1;
                _noticeText.Value = plate.Text;
            }
            UiKit.Show(_hintPlate, !string.IsNullOrEmpty(hint));
            if (string.IsNullOrEmpty(hint))
            {
                _promptBox = default;
                _hintShown = null;
                return;
            }
            if (hint == _hintShown) return;
            // Essai du 21 décembre 2026 : le cadre suit le texte, sur deux lignes au-delà de sa largeur maximale (HudLayoutV21.PromptFor).
            _hintShown = hint;
            _promptBox = _layout.PromptFor(hint, out PlateFit fit);
            At(_hintPlate, _promptBox);
            _hint.Size = fit.Size;
            _hint.Wraps = fit.Lines > 1;
            _hint.Value = fit.Text;
        }

        /// <summary>Fin d'une image : ce qui n'a pas servi se cache, les annonces s'écrivent, les effets avancent.</summary>
        public void End(float deltaTime)
        {
            Names(deltaTime);   // V3.25.7, V3.26.4
            for (int i = _plateCount; i < _platePool.Count; i++) UiKit.Show(_platePool[i].Node, false);
            for (int i = _floatCount; i < _floatPool.Count; i++) _floatPool[i].Show(false);
            for (int i = _labelCount; i < _labelPool.Count; i++) _labelPool[i].Show(false);
            for (int i = 0; i < MaxToasts; i++)
            {
                // Les lignes du bas d'abord : la plus récente reste toujours sur la dernière ligne.
                int source = i - (MaxToasts - _toastCount);
                bool used = source >= 0;
                _toasts[i].Show(used);
                UiKit.Show(_toastBacks[i], used);
                if (!used) continue;
                string text = _toastValues[source];
                _toasts[i].Value = text;
                if (text == _toastBackText[i]) continue;
                _toastBackText[i] = text;
                UiBox back = _layout.ToastFor(text, _toastSize, i);
                At(_toastBacks[i], back.X - _layout[HudPart.Toasts].X, back.Y - _layout[HudPart.Toasts].Y, back.W, back.H);
            }
            // Les noms qui passeraient sous les annonces affichées s'effacent (HudLayoutV21.CoversToasts) ; pas pendant la bannière d'un niveau,
            // qui les fait descendre.
            UiBox notes = _layout[HudPart.Toasts];
            float line = notes.H / MaxToasts;
            _toastBox = _toastCount == 0 || _messagesPushed ? default : new UiBox(notes.X, notes.Bottom - _toastCount * line, notes.W, _toastCount * line);
            ApplyPresence();   // V3.26.1
            Animate(deltaTime);
        }

        /// <summary>Effets : coup reçu par la cible, niveau gagné, vie basse.</summary>
        private void Animate(float deltaTime)
        {
            _targetFlashAlpha = Mathf.Max(0f, _targetFlashAlpha - deltaTime * 3f);
            _targetFlash.color = UiKit.Alpha(Color.white, _targetFlashAlpha);
            float beat = 0.5f + 0.5f * Mathf.Sin(_time * (4f + 4f * _danger));
            float alpha = _danger * (0.35f + 0.45f * beat);
            _dangerTop.color = UiKit.Alpha(UiKit.Health, alpha * 0.7f);
            _dangerBottom.color = UiKit.Alpha(UiKit.Health, alpha);
            if (_levelUpAge < 3.2f)
            {
                _levelUpAge += deltaTime;
                float t = _levelUpAge;
                float appear = Mathf.Clamp01(t / 0.35f), fade = t > 2.4f ? Mathf.Clamp01(1f - (t - 2.4f) / 0.8f) : 1f;
                float pop = 0.6f + 0.4f * appear + (t < 0.5f ? 0.15f * Mathf.Sin(t / 0.5f * Mathf.PI) : 0f);
                _levelUp.localScale = new Vector3(pop, pop, 1f);
                _levelUpTitle.Color = UiKit.Alpha(Color.white, appear * fade);
                _levelUpSub.Color = UiKit.Alpha(UiKit.Teal, appear * fade);
                for (int i = 0; i < _levelUpRays.Count; i++)
                {
                    _levelUpRays[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, i * 36f + t * 25f);
                    _levelUpRays[i].color = UiKit.Alpha(i % 2 == 0 ? UiKit.Dawn : UiKit.Rose, 0.35f * appear * fade);
                }
                if (_levelUpAge >= 3.2f) UiKit.Show(_levelUp, false);
            }
            // V3.14.5 (essai complet du 10 décembre 2026, défaut 14 : « Niveau 2 » écrit par-dessus quatre annonces) : tant que la bannière
            // se voit, les annonces descendent sous elle, puis reviennent à leur place.
            // Hauteur de la bannière au repos (sans son « pop »), dans les unités du parent des annonces.
            bool banner = _levelUpAge < 3.2f;
            if (banner != _messagesPushed)
            {
                _messagesPushed = banner;
                float rest = _levelUp.rect.height * _levelUp.parent.lossyScale.y / Mathf.Max(0.0001f, _messages.parent.lossyScale.y);
                _messages.localPosition = banner ? _messagesHome + new Vector3(0f, -(rest + 20f), 0f) : _messagesHome;
            }
        }
    }
}
